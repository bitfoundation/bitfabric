using PhoneNumbers;
using Medallion.Threading;
using Microsoft.AspNetCore.DataProtection;

namespace Boilerplate.Server.Api.Infrastructure.Services;

/// <summary>
/// Carries a code the app texted over WhatsApp or Telegram too, when the page waiting for it asks (See PhoneCodeChannels.razor).
/// <see cref="PhoneService.SendCode"/> remembers the code for its own lifetime, under its step and its number, and
/// <see cref="Send"/> sends that same code, once per channel, so whatever accepts the SMS's code accepts it and nothing
/// about the code's own resend delay changes.
/// </summary>
public partial class PhoneCodeChannelsService
{
    [AutoInject] private IFusionCache cache = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ServerApiSettings appSettings = default!;
    [AutoInject] private PhoneNumberUtil phoneNumberUtil = default!;
    [AutoInject] private IServiceProvider serviceProvider = default!;
    [AutoInject] private DistributedLockFactory distributedLockFactory = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] private IBackgroundJobClient backgroundJobClient = default!;
    [AutoInject] private IDataProtectionProvider dataProtectionProvider = default!;

    private IDataProtector Protector => dataProtectionProvider.CreateProtector("Boilerplate.PhoneCodeChannels");

    public PhoneCodeChannel[] ConfiguredChannels
    {
        get
        {
            List<PhoneCodeChannel> channels = [];

            if (appSettings.WhatsApp?.Configured is true)
                channels.Add(PhoneCodeChannel.WhatsApp);

            if (appSettings.Telegram?.Configured is true)
                channels.Add(PhoneCodeChannel.Telegram);

            return [.. channels];
        }
    }

    /// <summary>
    /// The configured channels that deliver to <paramref name="phoneNumber"/>'s country: the WhatsApp Business Platform
    /// doesn't deliver to Cuba, Iran, North Korea or Syria
    /// (https://developers.facebook.com/documentation/business-messaging/whatsapp/support/).
    /// </summary>
    public PhoneCodeChannel[] ChannelsFor(string phoneNumber)
    {
        var region = phoneNumberUtil.GetRegionCodeForNumber(phoneNumberUtil.Parse(phoneNumber, null));

        return [.. ConfiguredChannels.Where(channel => channel is not PhoneCodeChannel.WhatsApp || region is not ("CU" or "IR" or "KP" or "SY"))];
    }

    /// <summary>
    /// Remembers a texted code for its step's lifetime. A <paramref name="code"/> of null stands for a step that texted
    /// nothing because the number has no account, so a tap on it is answered exactly as a texted one is (See <see cref="Send"/>).
    /// </summary>
    public async Task Remember(PhoneCodePurpose purpose, string phoneNumber, string? code, Guid? userId, CancellationToken cancellationToken = default)
    {
        if (ConfiguredChannels is []) return;

        var cacheKey = CacheKey(purpose, phoneNumber, userId);

        // A real code isn't texted again before it expires, so neither is a stand-in.
        if (code is null && await Find(cacheKey, cancellationToken) is not null) return;

        var lifetime = LifetimeOf(purpose);

        await cache.SetAsync(cacheKey, new RememberedPhoneCode
        {
            ProtectedCode = code is null ? null : Protector.Protect(code),
            ExpiresOn = timeProvider.GetUtcNow() + lifetime
        }, options => options.SetDuration(lifetime), token: cancellationToken);
    }

    /// <summary>
    /// <paramref name="callerId"/> is the signed-in user, if any: a code of a signed-in step goes only to that user's request.
    /// No answer tells whether the number has an account: a number with no code gets a sent one's answers, and nothing goes.
    /// </summary>
    public async Task Send(PhoneCodeChannel channel, PhoneCodePurpose purpose, string phoneNumber, Guid? callerId, CancellationToken cancellationToken)
    {
        if (ChannelsFor(phoneNumber).Contains(channel) is false)
            throw new BadRequestException(ChannelUnavailable(channel)).WithData("Channel", channel);

        var cacheKey = CacheKey(purpose, phoneNumber, callerId);

        var remembered = await MarkSent(cacheKey, channel, cancellationToken);

        if (remembered?.ProtectedCode is null) return;

        // Anyone can start these two for any number, so the code goes in the background as their SMS does: the answer then
        // reads the same, and takes as long, whether the number has an account, Telegram, or a channel that works today.
        if (purpose is PhoneCodePurpose.ResetPassword or PhoneCodePurpose.ConfirmPhoneNumber)
        {
            backgroundJobClient.Enqueue<PhoneCodeChannelsService>(x => x.SendInBackground(channel, phoneNumber, remembered.ProtectedCode, remembered.ExpiresOn, default));
            return;
        }

        var result = await SendNow(channel, phoneNumber, remembered.ProtectedCode, remembered.ExpiresOn, cancellationToken);

        if (result is PhoneCodeSendResult.Unavailable)
        {
            await Unmark(cacheKey, channel);
            throw new BadRequestException(ChannelUnavailable(channel)).WithData("Channel", channel);
        }

        if (result is PhoneCodeSendResult.NoAccount)
            throw new BadRequestException(localizer[nameof(AppStrings.PhoneNumberHasNoTelegram)]).WithData("Channel", channel);
    }

    /// <summary>The channels besides SMS that a step's code went to, such as for the sign-in's row in the activity log.</summary>
    public async Task<PhoneCodeChannel[]> SentTo(PhoneCodePurpose purpose, string phoneNumber, Guid? userId, CancellationToken cancellationToken)
    {
        if (ConfiguredChannels is []) return [];

        return [.. (await Find(CacheKey(purpose, phoneNumber, userId), cancellationToken))?.SentTo ?? []];
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task SendInBackground(PhoneCodeChannel channel, string phoneNumber, string protectedCode, DateTimeOffset expiresOn, CancellationToken cancellationToken)
    {
        await SendNow(channel, phoneNumber, protectedCode, expiresOn, cancellationToken);
    }

    private async Task<PhoneCodeSendResult> SendNow(PhoneCodeChannel channel, string phoneNumber, string protectedCode, DateTimeOffset expiresOn, CancellationToken cancellationToken)
    {
        var code = Protector.Unprotect(protectedCode);

        return channel switch
        {
            PhoneCodeChannel.WhatsApp => await serviceProvider.GetRequiredService<WhatsAppCodeSender>().Send(phoneNumber, code, cancellationToken),
            PhoneCodeChannel.Telegram => await serviceProvider.GetRequiredService<TelegramCodeSender>().Send(phoneNumber, code, expiresOn - timeProvider.GetUtcNow(), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }

    /// <summary>
    /// Records the channel before anything is sent, so two taps at once, or a page closed mid-send, never send twice.
    /// Null when no code is remembered: nothing to send, and nothing recorded.
    /// </summary>
    private async Task<RememberedPhoneCode?> MarkSent(string cacheKey, PhoneCodeChannel channel, CancellationToken cancellationToken)
    {
        await using var _ = await Lock(cacheKey).AcquireAsync(TimeSpan.FromSeconds(10), cancellationToken);

        var remembered = await Find(cacheKey, cancellationToken);

        if (remembered is null) return null;

        if (remembered.SentTo.Contains(channel))
            throw new BadRequestException(localizer[channel is PhoneCodeChannel.WhatsApp ? nameof(AppStrings.PhoneCodeAlreadySentToWhatsApp) : nameof(AppStrings.PhoneCodeAlreadySentToTelegram)]).WithData("Channel", channel);

        remembered.SentTo.Add(channel);
        await Save(cacheKey, remembered);

        return remembered;
    }

    /// <summary>The channel failed on the app's side, so a later tap may try it again.</summary>
    private async Task Unmark(string cacheKey, PhoneCodeChannel channel)
    {
        await using var _ = await Lock(cacheKey).AcquireAsync(TimeSpan.FromSeconds(10), CancellationToken.None);

        var remembered = await Find(cacheKey, CancellationToken.None);

        if (remembered is null || remembered.SentTo.Remove(channel) is false) return;

        await Save(cacheKey, remembered);
    }

    private IDistributedLock Lock(string cacheKey) => distributedLockFactory($"Boilerplate-Locks-PhoneCode-{cacheKey}");

    private async Task<RememberedPhoneCode?> Find(string cacheKey, CancellationToken cancellationToken)
    {
        var remembered = (await cache.TryGetAsync<RememberedPhoneCode>(cacheKey, token: cancellationToken)).GetValueOrDefault();

        return remembered is not null && remembered.ExpiresOn > timeProvider.GetUtcNow() ? remembered : null;
    }

    private async Task Save(string cacheKey, RememberedPhoneCode remembered)
    {
        await cache.SetAsync(cacheKey, remembered, options => options.SetDuration(remembered.ExpiresOn - timeProvider.GetUtcNow()), token: CancellationToken.None);
    }

    private TimeSpan LifetimeOf(PhoneCodePurpose purpose) => purpose switch
    {
        PhoneCodePurpose.SignIn => appSettings.Identity.OtpTokenLifetime,
        PhoneCodePurpose.TwoFactor => appSettings.Identity.TwoFactorTokenLifetime,
        PhoneCodePurpose.ResetPassword => appSettings.Identity.ResetPasswordTokenLifetime,
        PhoneCodePurpose.ElevatedAccess => appSettings.Identity.BearerTokenExpiration,
        PhoneCodePurpose.ConfirmPhoneNumber or PhoneCodePurpose.ChangePhoneNumber => appSettings.Identity.PhoneNumberTokenLifetime,
        _ => throw new ArgumentOutOfRangeException(nameof(purpose))
    };

    private LocalizedString ChannelUnavailable(PhoneCodeChannel channel)
    {
        return localizer[channel is PhoneCodeChannel.WhatsApp ? nameof(AppStrings.PhoneCodeWhatsAppUnavailable) : nameof(AppStrings.PhoneCodeTelegramUnavailable)];
    }

    /// <summary>
    /// A signed-in step's code is kept under its user too, so another user's request for the same number finds nothing.
    /// </summary>
    private static string CacheKey(PhoneCodePurpose purpose, string phoneNumber, Guid? userId)
    {
        var signedInStep = purpose is PhoneCodePurpose.ChangePhoneNumber or PhoneCodePurpose.ElevatedAccess;

        return signedInStep ? $"PhoneCode_{purpose}_{phoneNumber}_{userId}" : $"PhoneCode_{purpose}_{phoneNumber}";
    }

    public class RememberedPhoneCode
    {
        /// <summary>Null when the step texted nothing (See <see cref="Remember"/>).</summary>
        public string? ProtectedCode { get; set; }

        public DateTimeOffset ExpiresOn { get; set; }

        public List<PhoneCodeChannel> SentTo { get; set; } = [];
    }
}

public enum PhoneCodeSendResult
{
    Sent,

    /// <summary>The number has no account on that channel, or can't get codes there.</summary>
    NoAccount,

    /// <summary>The channel failed on the app's side, such as its token or its balance; logged for the operator.</summary>
    Unavailable
}
