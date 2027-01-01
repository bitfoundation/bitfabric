using AdsPush.Abstraction.Settings;
using Bit.Fabric.Server.Shared;
using SmsBridge.DependencyInjection;

namespace Bit.Fabric.Server.Api;

public partial class ServerApiSettings : ServerSharedSettings
{
    [Required]
    [ValidateObjectMembers]
    public AppIdentityOptions Identity { get; set; } = default!;

    [Required]
    [ValidateObjectMembers]
    public EmailOptions Email { get; set; } = default!;

    /// <summary>
    /// Where the web app is served from when the request does not say. <c>GetWebAppUrl()</c> reads the <c>origin</c>
    /// query parameter or the <c>X-Origin</c> header, then this, and otherwise assumes this server's own address when
    /// <c>TrustedOrigins</c> lists it - only right when the api is hosted alongside the web app. An OAuth client always
    /// arrives with neither, so a standalone deployment has to be told once. Null when they share a host.
    /// </summary>
    public string? WebAppUrl { get; set; }

    /// <summary>
    /// This api's own public address, for work no request asks for, such as a health check. A request says its own
    /// (<c>GetBaseUrl()</c>). A deployment sets it; empty elsewhere.
    /// </summary>
    public string? ServerApiUrl { get; set; }

    /// <summary>
    /// The public site, bitfabric.co, which the landing page serves apart from the web app: the pages the AI evaluation
    /// reads. Null when the web app serves them, as it does in a test.
    /// </summary>
    public string? LandingPageUrl { get; set; }

    /// <summary>Usable as is: most clients identify themselves with a metadata document, which needs no configuration.</summary>
    public OAuthOptions OAuth { get; set; } = new();

    /// <summary>Watching customers' apps. Usable as is.</summary>
    public MonitoringOptions Monitoring { get; set; } = new();

    /// <summary>bit Fabric's public MCP server at /public-mcp. Usable as is.</summary>
    public DocsMcpOptions DocsMcp { get; set; } = new();

    /// <summary>Signing projects' licenses. Its private key is required outside Development.</summary>
    [ValidateObjectMembers]
    public LicensingOptions Licensing { get; set; } = new();

    public AIOptions? AI { get; set; }

    public SmsOptions? Sms { get; set; }

    /// <summary>Optional: sends a texted code over WhatsApp too when the user asks for it (See PhoneCodeChannelsService).</summary>
    public WhatsAppOptions? WhatsApp { get; set; }

    /// <summary>Optional: sends a texted code over Telegram too when the user asks for it (See PhoneCodeChannelsService).</summary>
    public TelegramOptions? Telegram { get; set; }

    [Required]
    public string UserProfileImagesDir { get; set; } = default!;

    /// <summary>How long the activity log keeps a row before <c>AuditEntriesRetentionJobRunner</c> deletes it.</summary>
    [Range(typeof(TimeSpan), "30.00:00:00", "3650.00:00:00")]
    [EditableSetting(nameof(AppStrings.AppSettingAuditRetention), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingAuditRetentionDescription))]
    public TimeSpan AuditRetention { get; set; }

    [Required]
    public string AiChatImagesDir { get; set; } = default!;

    /// <summary>Where the icons of connected apps are stored (See ProjectIcons).</summary>
    [Required]
    public string ProjectIconsDir { get; set; } = default!;

    /// <summary>Where the teams' logos are stored (See AttachmentController.UploadTeamLogo).</summary>
    [Required]
    public string TeamLogosDir { get; set; } = default!;

    /// <summary>
    /// How long an image attached to an AI chat message is kept before <c>AiChatImagesRetentionJobRunner</c> deletes it
    /// and its blob.
    /// </summary>
    [Range(typeof(TimeSpan), "01:00:00", "365.00:00:00")]
    [EditableSetting(nameof(AppStrings.AppSettingAiChatImagesRetention), AppSettingGroup.AI, Description = nameof(AppStrings.AppSettingAiChatImagesRetentionDescription))]
    public TimeSpan AiChatImagesRetention { get; set; }


    public AdsPushVapidSettings? AdsPushVapid { get; set; }

    public AdsPushFirebaseSettings? AdsPushFirebase { get; set; }

    public AdsPushAPNSSettings? AdsPushAPNS { get; set; }

    public CloudflareOptions? Cloudflare { get; set; }


    public HangfireOptions? Hangfire { get; set; }

    public AspireDashboardOptions? AspireDashboard { get; set; }

    public SupportedAppVersionsOptions? SupportedAppVersions { get; set; }

    /// <summary>The build's own version, which the major-version rule of <see cref="GetMinimumSupportedAppVersion"/> compares against.</summary>
    public Version ServerVersion { get; set; } = typeof(ServerApiSettings).Assembly.GetName().Version!;

    /// <summary>
    /// The lowest client version the api serves: the minimum set for the platform, otherwise the start of the server's major version.
    /// </summary>
    public Version GetMinimumSupportedAppVersion(AppPlatformType platformType)
    {
        return SupportedAppVersions?.GetMinimumSupportedAppVersion(platformType) ?? new Version(ServerVersion.Major, 0);
    }

    /// <summary>The minimum to report to an operator, or null when no client can be below it.</summary>
    public string? GetEnforcedMinimumAppVersion(AppPlatformType platformType)
    {
        var minimum = GetMinimumSupportedAppVersion(platformType);

        return minimum > new Version(0, 0) ? minimum.ToString() : null;
    }

    /// <summary>
    /// The root ConnectionStrings section. Bound so <see cref="Validate"/> can reject the shared development
    /// defaults of appsettings.Development.json when they are copied into another environment.
    /// </summary>
    public Dictionary<string, string?>? ConnectionStrings { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var validationResults = base.Validate(validationContext).ToList();

        if (Identity is null)
            throw new InvalidOperationException("Identity configuration is required.");

        if (Email is null)
            throw new InvalidOperationException("Email configuration is required.");

        if (AiChatImagesRetention <= TimeSpan.Zero)
        {
            validationResults.Add(new ValidationResult($"{nameof(AiChatImagesRetention)} must be greater than zero.", [nameof(AiChatImagesRetention)]));
        }

        if (Identity.UnconfirmedUsersRetention <= TimeSpan.Zero)
        {
            validationResults.Add(new ValidationResult($"{nameof(AppIdentityOptions.UnconfirmedUsersRetention)} must be greater than zero.", [nameof(Identity)]));
        }

        // Zero would expire every job the moment it finishes, taking the dashboard's history with it.
        if (Hangfire is null || Hangfire.JobExpiration <= TimeSpan.Zero)
        {
            validationResults.Add(new ValidationResult($"{nameof(HangfireOptions.JobExpiration)} must be greater than zero.", [nameof(Hangfire)]));
        }

        if (AppEnvironment.IsDevelopment() is false)
        {
            // Matched on the host, not on the shipped literal: editing the sample's user name or password still leaves
            // every outgoing mail - confirmation codes and magic links included - in a public shared test mailbox.
            if (ConnectionStrings?.GetValueOrDefault("smtp")?.Contains("ethereal.email", StringComparison.OrdinalIgnoreCase) is true)
            {
                throw new InvalidOperationException("The smtp connection string still points at the shared ethereal.email test mailbox. Please set it in the server's appsettings.json file.");
            }


            if (AdsPushVapid?.PrivateKey is "dMIR1ICj-lDWYZ-ZYCwXKyC2ShYayYYkEL-oOPnpq9c" || AdsPushVapid?.Subject is "mailto:you@example.com")
            {
                throw new InvalidOperationException("The AdsPushVapid's PrivateKey and Subject are not set. Please set them in the server's appsettings.json file.");
            }

            // Outside Development a key made at startup would sign licenses no bit CLI accepts.
            if (string.IsNullOrWhiteSpace(Licensing.PrivateKey))
            {
                validationResults.Add(new ValidationResult($"{nameof(LicensingOptions.PrivateKey)} must be set, from the SERVERAPI__LICENSING__PRIVATEKEY secret.", [nameof(Licensing)]));
            }
        }

        return validationResults;
    }
}

[OptionsValidator]
public partial class ServerApiSettingsValidator : IValidateOptions<ServerApiSettings>
{
}

[EditableSettingsMetadata(nameof(Password), typeof(PasswordSettingsMetadata))]
public partial class AppIdentityOptions : IdentityOptions
{
    /// <summary>
    /// BearerTokenExpiration used as JWT's expiration claim, access token's `expires in` and cookie's `max age`.
    /// </summary>
    public TimeSpan BearerTokenExpiration { get; set; }
    public TimeSpan RefreshTokenExpiration { get; set; }

    /// <summary>
    /// How long a session stays elevated once the user confirmed it's them (See <see cref="AuthPolicies.ELEVATED_ACCESS"/>).
    /// The code that confirms it lives for <see cref="BearerTokenExpiration"/>.
    /// </summary>
    public TimeSpan ElevatedAccessExpiration { get; set; }

    /// <summary>
    /// How long an unconfirmed, never-signed-in account is kept (See <see cref="Features.Identity.UnconfirmedUsersRetentionJobRunner"/>).
    /// </summary>
    [Range(typeof(TimeSpan), "01:00:00", "365.00:00:00")]
    [EditableSetting(nameof(AppStrings.AppSettingUnconfirmedUsersRetention), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingUnconfirmedUsersRetentionDescription))]
    public TimeSpan UnconfirmedUsersRetention { get; set; }

    [Required]
    public string Audience { get; set; } = default!;

    /// <summary>
    /// To either confirm and/or change email
    /// </summary>
    [Range(typeof(TimeSpan), TOKEN_LIFETIME_MINIMUM, TOKEN_LIFETIME_MAXIMUM)]
    [EditableSetting(nameof(AppStrings.AppSettingEmailTokenLifetime), AppSettingGroup.Security)]
    public TimeSpan EmailTokenLifetime { get; set; }
    /// <summary>
    /// To either confirm and/or change phone number
    /// </summary>
    [Range(typeof(TimeSpan), TOKEN_LIFETIME_MINIMUM, TOKEN_LIFETIME_MAXIMUM)]
    [EditableSetting(nameof(AppStrings.AppSettingPhoneNumberTokenLifetime), AppSettingGroup.Security)]
    public TimeSpan PhoneNumberTokenLifetime { get; set; }
    [Range(typeof(TimeSpan), TOKEN_LIFETIME_MINIMUM, TOKEN_LIFETIME_MAXIMUM)]
    [EditableSetting(nameof(AppStrings.AppSettingResetPasswordTokenLifetime), AppSettingGroup.Security)]
    public TimeSpan ResetPasswordTokenLifetime { get; set; }
    [Range(typeof(TimeSpan), TOKEN_LIFETIME_MINIMUM, TOKEN_LIFETIME_MAXIMUM)]
    [EditableSetting(nameof(AppStrings.AppSettingTwoFactorTokenLifetime), AppSettingGroup.Security)]
    public TimeSpan TwoFactorTokenLifetime { get; set; }

    /// <summary>
    /// <see cref="SignInManagerExtensions.OtpSignIn"/>
    /// </summary>
    [Range(typeof(TimeSpan), TOKEN_LIFETIME_MINIMUM, TOKEN_LIFETIME_MAXIMUM)]
    [EditableSetting(nameof(AppStrings.AppSettingOtpTokenLifetime), AppSettingGroup.Security)]
    public TimeSpan OtpTokenLifetime { get; set; }

    /// <summary>A code an email or a text message carries lasts long enough to arrive, and not long enough to be guessed.</summary>
    private const string TOKEN_LIFETIME_MINIMUM = "00:00:30";
    private const string TOKEN_LIFETIME_MAXIMUM = "00:06:00"; // Identity's own six-digit codes work for six to nine minutes.

    /// <summary>
    /// <inheritdoc cref="AuthPolicies.PRIVILEGED_ACCESS"/>
    /// </summary>
    [Range(AppQuotas.UNLIMITED, int.MaxValue)]
    [EditableSetting(nameof(AppStrings.AppSettingMaxPrivilegedSessionsCount), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingMaxPrivilegedSessionsCountDescription))]
    public int MaxPrivilegedSessionsCount { get; set; }

    /// <summary>
    /// <inheritdoc cref="AppQuotas.MaxTenants"/>
    /// </summary>
    [Range(AppQuotas.UNLIMITED, int.MaxValue)]
    [EditableSetting(nameof(AppStrings.AppSettingMaxTenantsCount), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingMaxTenantsCountDescription))]
    public int MaxTenantsCount { get; set; }

    /// <summary>
    /// <inheritdoc cref="AppQuotas.MaxInvitationsPerDay"/>
    /// </summary>
    [Range(AppQuotas.UNLIMITED, int.MaxValue)]
    [EditableSetting(nameof(AppStrings.MaxInvitationsPerDay), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingMaxInvitationsPerDayDescription))]
    public int MaxInvitationsPerDay { get; set; } = 50;

    /// <summary>How long a closed tenant can be opened again before it is deleted (See <see cref="Features.Tenants.TenantClosing"/>).</summary>
    [Range(typeof(TimeSpan), "1.00:00:00", "365.00:00:00")]
    [EditableSetting(nameof(AppStrings.AppSettingTenantClosingPeriod), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingTenantClosingPeriodDescription))]
    public TimeSpan TenantClosingPeriod { get; set; } = TimeSpan.FromDays(30);
}

/// <summary>
/// The password rules of ASP.NET Core Identity's <see cref="PasswordOptions"/> an admin changes on the App settings page.
/// The sign-up and password pages refuse fewer than 8 characters on their own, so the minimum only goes up from there.
/// </summary>
public partial class PasswordSettingsMetadata
{
    [Range(8, 128)]
    [EditableSetting(nameof(AppStrings.AppSettingPasswordRequiredLength), AppSettingGroup.Security)]
    public int RequiredLength { get; set; }

    [EditableSetting(nameof(AppStrings.AppSettingPasswordRequireDigit), AppSettingGroup.Security)]
    public bool RequireDigit { get; set; }

    [EditableSetting(nameof(AppStrings.AppSettingPasswordRequireUppercase), AppSettingGroup.Security)]
    public bool RequireUppercase { get; set; }

    [EditableSetting(nameof(AppStrings.AppSettingPasswordRequireLowercase), AppSettingGroup.Security)]
    public bool RequireLowercase { get; set; }

    [EditableSetting(nameof(AppStrings.AppSettingPasswordRequireNonAlphanumeric), AppSettingGroup.Security)]
    public bool RequireNonAlphanumeric { get; set; }
}

public partial class AIOptions
{
    public OpenAIOptions? OpenAI { get; set; }
    public AnthropicOptions? Anthropic { get; set; }
    public HuggingFaceOptions? HuggingFace { get; set; }

    /// <summary>Whether the chat answers with Claude: AI:Anthropic:ChatApiKey is set, so AI:OpenAI's chat settings aren't used.</summary>
    public bool ChatUsesAnthropic => string.IsNullOrWhiteSpace(Anthropic?.ChatApiKey) is false;

    /// <summary>The chat's model, whichever provider answers.</summary>
    public string? ChatModel => ChatUsesAnthropic ? Anthropic!.ChatModel : OpenAI?.ChatModel;

    /// <summary>The provider <see cref="ChatModel"/> runs on, as OpenTelemetry names it.</summary>
    public string ChatProvider => ChatUsesAnthropic ? "anthropic" : "openai";

    /// <summary>Whether the chat has a model to answer with.</summary>
    public bool ChatConfigured => ChatUsesAnthropic || string.IsNullOrWhiteSpace(OpenAI?.ChatApiKey) is false;
}

/// <summary>The chat on Claude, through Anthropic's own Messages api (See AI:Anthropic's comment in Server.Api's appsettings.json).</summary>
public class AnthropicOptions
{
    public string? ChatModel { get; set; }
    public Uri? ChatEndpoint { get; set; }
    public string? ChatApiKey { get; set; }
}

public class OpenAIOptions
{
    public string? ChatModel { get; set; }
    public Uri? ChatEndpoint { get; set; }
    public string? ChatApiKey { get; set; }

    // See AI:OpenAI:ChatUseResponsesApi comment in Server.Api's appsettings.json
    public bool ChatUseResponsesApi { get; set; } = true;

    public string? EmbeddingModel { get; set; }
    public Uri? EmbeddingEndpoint { get; set; }
    public string? EmbeddingApiKey { get; set; }

    public string? SpeechToTextModel { get; set; }
    public Uri? SpeechToTextEndpoint { get; set; }
    public string? SpeechToTextApiKey { get; set; }

    public string? TextToSpeechModel { get; set; }
    public Uri? TextToSpeechEndpoint { get; set; }
    public string? TextToSpeechApiKey { get; set; }
    public string? TextToSpeechVoice { get; set; }

    public string? RealtimeModel { get; set; }
    public Uri? RealtimeEndpoint { get; set; }
    public string? RealtimeApiKey { get; set; }
    public string? RealtimeVoice { get; set; }

    /// <summary>The call's reasoning effort, such as minimal, low or high; empty keeps the model's default.</summary>
    public string? RealtimeReasoningEffort { get; set; }

    /// <summary>Transcribes the user's side of a call; empty shows only the assistant's.</summary>
    public string? RealtimeTranscriptionModel { get; set; }

    /// <summary>Calls are hung up after this; billed per minute.</summary>
    [Range(typeof(TimeSpan), "00:00:30", "1.00:00:00")]
    [EditableSetting(nameof(AppStrings.AppSettingRealtimeMaxCallDuration), AppSettingGroup.AI, Description = nameof(AppStrings.AppSettingRealtimeMaxCallDurationDescription))]
    public TimeSpan RealtimeMaxCallDuration { get; set; }
}

public class HuggingFaceOptions
{
    public string? EmbeddingApiKey { get; set; }

    public string? EmbeddingEndpoint { get; set; }
}


public partial class EmailOptions
{
    [Required]
    public string DefaultFromEmail { get; set; } = default!;

    /// <summary>
    /// Where a person's request for a human goes, made in the AI chat when it couldn't help (See
    /// <c>ChatbotController.RequestHumanFollowUp</c>).
    /// </summary>
    [Required, EmailAddress]
    public string HumanFollowUpTo { get; set; } = default!;
}

/// <summary>
/// This app as an OAuth 2.1 authorization server, for <c>/dev-mcp</c> and other external apps. Not used by this
/// project's own clients, which sign in through <c>IdentityController</c> as they always have.
/// </summary>
public partial class OAuthOptions
{
    /// <summary>
    /// How long a code stays exchangeable. It travels one redirect into a client already waiting for it, so this
    /// allows for a slow redirect chain, not for a user.
    /// </summary>
    public TimeSpan AuthorizationCodeLifetime { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Separate from <c>Identity:RefreshTokenExpiration</c>: a credential held by somebody else's software need not
    /// last as long as this app's own sessions.
    /// </summary>
    public TimeSpan RefreshTokenExpiration { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Clients declared by an operator rather than self-describing. Most deployments need none.</summary>
    public OAuthClientOptions[] Clients { get; set; } = [];
}

public partial class OAuthClientOptions
{
    [Required]
    public string ClientId { get; set; } = default!;

    public string? ClientName { get; set; }

    /// <summary>
    /// Compared to <c>redirect_uri</c> as an exact string, so list every form a client uses - <c>127.0.0.1</c> and
    /// <c>localhost</c> are two entries, not one.
    /// </summary>
    [Required]
    public string[] RedirectUris { get; set; } = default!;
}

public class CloudflareOptions
{
    public string? ApiToken { get; set; }

    /// <summary>
    /// The zones whose edge cache <see cref="ResponseCacheService"/> purges.
    /// A purge by cache-tag covers every hostname of a zone, so a single entry is enough unless the app is served
    /// from domains that belong to different Cloudflare zones (e.g. myapp.com and myapp.uk).
    /// </summary>
    public string[] ZoneIds { get; set; } = [];

    public bool Configured => string.IsNullOrWhiteSpace(ApiToken) is false &&
        ZoneIds.Length > 0;
}

public partial class SmsOptions
{
    public SmsProvidersOptions Providers { get; set; } = new();

    public bool Configured => Providers.Twilio is { } twilio &&
                              string.IsNullOrWhiteSpace(twilio.AccountSid) is false &&
                              string.IsNullOrWhiteSpace(twilio.AuthToken) is false &&
                              string.IsNullOrWhiteSpace(twilio.From) is false;
}

public partial class SmsProvidersOptions
{
    public TwilioProviderConfig? Twilio { get; set; }
}

/// <summary>
/// The WhatsApp Business Platform's Cloud API: https://developers.facebook.com/documentation/business-messaging/whatsapp/
/// </summary>
public partial class WhatsAppOptions
{
    /// <summary>The business phone number's id in WhatsApp Manager, not the number itself.</summary>
    public string? PhoneNumberId { get; set; }

    /// <summary>A system user's permanent access token with the whatsapp_business_messaging permission.</summary>
    public string? AccessToken { get; set; }

    /// <summary>
    /// An Authentication template with a copy-code button, approved in each language the app ships under Meta's code for
    /// it: ar, da, de, en, es, fa, fr, hi, nl, sv and zh_CN.
    /// </summary>
    public string? TemplateName { get; set; }

    public bool Configured => string.IsNullOrWhiteSpace(PhoneNumberId) is false &&
                              string.IsNullOrWhiteSpace(AccessToken) is false &&
                              string.IsNullOrWhiteSpace(TemplateName) is false;
}

/// <summary>
/// Telegram's Gateway API, which sends a code to a phone number from Telegram's own "Verification Codes" account, with
/// no bot: https://core.telegram.org/gateway
/// </summary>
public partial class TelegramOptions
{
    /// <summary>The Gateway's token, from https://gateway.telegram.org/account/api.</summary>
    public string? AccessToken { get; set; }

    public bool Configured => string.IsNullOrWhiteSpace(AccessToken) is false;
}

public class HangfireOptions
{
    /// <summary>
    /// Useful for testing or in production when managing multiple codebases with a single database.
    /// </summary>
    public bool UseIsolatedStorage { get; set; }

    /// <summary>
    /// How long a succeeded or deleted job is kept before Hangfire's expiration manager removes it, arguments and
    /// all - a mail job's are the recipient's address and the rendered body. A Failed job never expires, which is why
    /// the mail and SMS runners delete on exhausted retries.
    /// </summary>
    public TimeSpan JobExpiration { get; set; }
}

public class AspireDashboardOptions
{
    public Uri? Url { get; set; }

    public string? ApiKey { get; set; }
}

public class SupportedAppVersionsOptions
{
    public Version? MinimumSupportedAndroidAppVersion { get; set; }

    public Version? MinimumSupportedIosAppVersion { get; set; }

    public Version? MinimumSupportedMacOSAppVersion { get; set; }

    public Version? MinimumSupportedWindowsAppVersion { get; set; }

    public Version? MinimumSupportedWebAppVersion { get; set; }

    public Version? GetMinimumSupportedAppVersion(AppPlatformType platformType)
    {
        return platformType switch
        {
            AppPlatformType.Android => MinimumSupportedAndroidAppVersion,
            AppPlatformType.Ios => MinimumSupportedIosAppVersion,
            AppPlatformType.MacOS => MinimumSupportedMacOSAppVersion,
            AppPlatformType.Windows => MinimumSupportedWindowsAppVersion,
            AppPlatformType.Web => MinimumSupportedWebAppVersion,
            AppPlatformType.Linux => null, // No Linux client ships a minimum version.
            _ => throw new ArgumentOutOfRangeException(nameof(platformType), platformType, null)
        };
    }
}
