//+:cnd:noEmit
using Hangfire;
using Boilerplate.Server.Api;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Components.Web;
using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Server.Api.Resources;

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>
/// Replaces <see cref="IdentityEmailService"/> in tests. Every e-mail method is overridden to capture what a test needs
/// (recipient, token, link) synchronously into a per-server <see cref="EmailCaptureStore"/>, instead of rendering the
/// e-mail and enqueuing a Hangfire delivery job. This is both simpler - the token and link are direct method arguments,
/// so there is no e-mail body to parse - and reliable under parallel test load, where the in-memory Hangfire storage can
/// starve and never run the delivery job. Not calling <c>base</c> also means no e-mail ever reaches SMTP.
/// </summary>
public partial class TestIdentityEmailService : IdentityEmailService
{
    private readonly EmailCaptureStore captureStore;

    // IdentityEmailService's dependencies come from its AutoInject-generated constructor and there is no parameterless
    // one, so forward them to base and take the capture store on top. This is written out explicitly because the
    // AutoInject generator does not chain a base constructor that lives in another assembly. If the base's injected
    // dependencies change, this constructor is where the compiler will point.
    public TestIdentityEmailService(
        EmailCaptureStore captureStore,
        ServerApiSettings appSettings,
        IBackgroundJobClient backgroundJobClient,
        AppDbContext dbContext,
        IStringLocalizer<ApiStrings> emailLocalizer,
        IHostEnvironment hostEnvironment,
        HtmlRenderer htmlRenderer,
        IHttpContextAccessor httpContextAccessor,
        ILogger<IdentityEmailService> logger)
        : base(appSettings, backgroundJobClient, dbContext, emailLocalizer, hostEnvironment, htmlRenderer, httpContextAccessor, logger)
    {
        this.captureStore = captureStore;
    }

    public override Task SendResetPasswordToken(User user, string token, Uri link, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.ResetPassword, ToEmailAddress = user.Email!, Token = token, Link = link });
        return Task.CompletedTask;
    }

    public override Task SendOtp(User user, string token, Uri link, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.Otp, ToEmailAddress = user.Email!, Token = token, Link = link });
        return Task.CompletedTask;
    }

    public override Task SendTwoFactorToken(User user, string token, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.TwoFactor, ToEmailAddress = user.Email!, Token = token });
        return Task.CompletedTask;
    }

    public override Task SendEmailToken(User user, string toEmailAddress, string token, Uri link, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.EmailToken, ToEmailAddress = toEmailAddress, Token = token, Link = link });
        return Task.CompletedTask;
    }

    public override Task SendElevatedAccessToken(User user, string token, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.ElevatedAccess, ToEmailAddress = user.Email!, Token = token });
        return Task.CompletedTask;
    }

    public override Task SendAccountAlreadyExists(User user, Uri signInLink, Uri forgotPasswordLink, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.AccountAlreadyExists, ToEmailAddress = user.Email!, Link = signInLink });
        return Task.CompletedTask;
    }

    public override Task SendNewSignIn(User user, string device, string ip, DateTimeOffset at, Uri sessionsLink, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.NewSignIn, ToEmailAddress = user.Email!, Link = sessionsLink, Device = device, Ip = ip });
        return Task.CompletedTask;
    }

    //#if (signalR == true)
    public override Task SendSupportRequestAnswered(string toEmailAddress, string? toName, string code, string? cultureName, Uri webAppUrl, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.SupportRequestAnswered, ToEmailAddress = toEmailAddress, Token = code, Link = webAppUrl });
        return Task.CompletedTask;
    }
    //#endif

    //#if (multitenant == true)
    public override Task SendTenantInvitation(User user, string inviterDisplayName, string tenantTitle, Uri link, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.TenantInvitation, ToEmailAddress = user.Email!, Link = link });
        return Task.CompletedTask;
    }

    public override Task SendTenantDomainRecordMissing(User user, string tenantTitle, string domain, DateTimeOffset servesUntil, Uri webAppUrl, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = CapturedEmailKind.TenantDomainRecordMissing, ToEmailAddress = user.Email! });
        return Task.CompletedTask;
    }

    public override Task SendTenantClosed(User user, string tenantTitle, DateTimeOffset deletionOn, bool isReminder, Uri webAppUrl, CancellationToken cancellationToken)
    {
        captureStore.Add(new() { Kind = isReminder ? CapturedEmailKind.TenantDeletionReminder : CapturedEmailKind.TenantClosed, ToEmailAddress = user.Email! });
        return Task.CompletedTask;
    }
    //#endif
}
