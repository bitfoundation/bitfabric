namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// Offers to send the code a step just texted over WhatsApp or Telegram too. It shows 3 seconds after the SMS, each channel
/// counting down from 20 before it can be tapped, so the SMS gets its chance first; the server sends the same code, once
/// per channel (See IdentityController.SendPhoneCode). Re-key it when the step texts a new code.
/// </summary>
public partial class PhoneCodeChannels
{
    public static readonly TimeSpan ShowAfter = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan CountDownFrom = TimeSpan.FromSeconds(20);

    /// <summary>The number the code was texted to; null for a signed-in user's own number.</summary>
    [Parameter] public string? PhoneNumber { get; set; }

    [Parameter] public PhoneCodePurpose Purpose { get; set; }


    [AutoInject] private IIdentityController identityController = default!;


    private bool shown;
    private int secondsLeft;
    private PeriodicTimer? timer;
    private PhoneCodeChannel? sending;
    private PhoneCodeChannel[] channels = [];
    private readonly Dictionary<PhoneCodeChannel, Outcome> outcomes = [];


    private IEnumerable<PhoneCodeChannel> ChannelsToOffer => channels.Where(channel => outcomes.GetValueOrDefault(channel) is not { Sent: true });


    protected override async Task OnAfterFirstRenderAsync()
    {
        var shownOn = TimeProvider.GetUtcNow() + ShowAfter;
        var enabledOn = shownOn + CountDownFrom;

        try
        {
            channels = await identityController.GetPhoneCodeChannels(PhoneNumber, CurrentCancellationToken);
        }
        catch (KnownException)
        {
            return; // The SMS still carries the code.
        }

        if (channels is []) return;

        var periodicTimer = timer = new PeriodicTimer(TimeSpan.FromSeconds(1), TimeProvider);

        _ = Tick();

        // Stopped by disposing the timer, never by CurrentCancellationToken: DisposeAsync cancels that before it reaches the
        // override below, so this fire-and-forget loop would end in an exception nobody observes.
        async Task Tick()
        {
            while (await periodicTimer.WaitForNextTickAsync())
            {
                var now = TimeProvider.GetUtcNow();

                shown = now >= shownOn;
                secondsLeft = (int)Math.Ceiling(Math.Max(0, (enabledOn - now).TotalSeconds));

                if (secondsLeft is 0)
                {
                    periodicTimer.Dispose();
                }

                await InvokeAsync(StateHasChanged);
            }
        }
    }

    private async Task Send(PhoneCodeChannel channel)
    {
        sending = channel;
        outcomes.Remove(channel);

        try
        {
            await identityController.SendPhoneCode(new() { Channel = channel, Purpose = Purpose, PhoneNumber = PhoneNumber }, CurrentCancellationToken);

            outcomes[channel] = new(Localizer[channel is PhoneCodeChannel.WhatsApp ? nameof(AppStrings.PhoneCodeSentToWhatsApp) : nameof(AppStrings.PhoneCodeSentToTelegram)], Sent: true, Final: true);
        }
        catch (KnownException exp)
        {
            // Only these stay true for this code; a channel that failed on the app's side, or a rate limit, may pass.
            var final = exp.Key is nameof(AppStrings.PhoneNumberHasNoTelegram) or nameof(AppStrings.PhoneCodeAlreadySentToWhatsApp) or nameof(AppStrings.PhoneCodeAlreadySentToTelegram);

            outcomes[channel] = new(exp.Message, Sent: false, final);
        }
        finally
        {
            sending = null;
        }
    }

    /// <summary>What a screen reader hears; the button itself shows only the channel's name.</summary>
    private string LabelOf(PhoneCodeChannel channel)
    {
        if (channel is PhoneCodeChannel.WhatsApp)
            return secondsLeft > 0 ? Localizer[nameof(AppStrings.SendPhoneCodeByWhatsAppCountdown), secondsLeft] : Localizer[nameof(AppStrings.SendPhoneCodeByWhatsApp)];

        return secondsLeft > 0 ? Localizer[nameof(AppStrings.SendPhoneCodeByTelegramCountdown), secondsLeft] : Localizer[nameof(AppStrings.SendPhoneCodeByTelegram)];
    }

    protected override ValueTask DisposeAsync(bool disposing)
    {
        timer?.Dispose();

        return base.DisposeAsync(disposing);
    }

    /// <summary><paramref name="Final"/>: the link stays disabled for this code.</summary>
    private record Outcome(string Message, bool Sent, bool Final);
}
