//+:cnd:noEmit
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Server.Api.Features.Identity.Services;

public partial class IdentityEmailService
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private HtmlRenderer htmlRenderer = default!;
    [AutoInject] private ILogger<IdentityEmailService> logger = default!;
    [AutoInject] private IHostEnvironment hostEnvironment = default!;
    [AutoInject] private IHttpContextAccessor httpContextAccessor = default!;
    [AutoInject] private IBackgroundJobClient backgroundJobClient = default!;
    [AutoInject] private IStringLocalizer<ApiStrings> emailLocalizer = default!;
    [AutoInject] private ServerApiSettings appSettings = default!;

    public virtual async Task SendResetPasswordToken(User user, string token, Uri link, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.ResetPasswordCodeSubject), token];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "ResetPassword", link.ToString());
        }

        var body = await BuildBody<ResetPasswordTokenTemplate>(new Dictionary<string, object?>()
        {
            [nameof(ResetPasswordTokenTemplate.Model)] = new ResetPasswordTokenTemplateModel
            {
                Token = token,
                Link = link,
                DisplayName = user.DisplayName!,
                ValidFor = appSettings.Identity.ResetPasswordTokenLifetime
            },
            [nameof(ResetPasswordTokenTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    public virtual async Task SendOtp(User user, string token, Uri link, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.OtpCodeSubject), token];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "Otp", link.ToString());
        }

        var body = await BuildBody<OtpTemplate>(new Dictionary<string, object?>()
        {
            [nameof(OtpTemplate.Model)] = new OtpTemplateModel
            {
                Token = token,
                Link = link,
                DisplayName = user.DisplayName!,
                ValidFor = appSettings.Identity.OtpTokenLifetime
            },
            [nameof(OtpTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    public virtual async Task SendTwoFactorToken(User user, string token, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.TwoFactorCodeSubject), token];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "TwoFactor");
        }

        var body = await BuildBody<TwoFactorTokenTemplate>(new Dictionary<string, object?>()
        {
            [nameof(TwoFactorTokenTemplate.Model)] = new TwoFactorTokenTemplateModel { DisplayName = user.DisplayName!, Token = token, ValidFor = appSettings.Identity.TwoFactorTokenLifetime },
            [nameof(TwoFactorTokenTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    public virtual async Task SendEmailToken(User user, string toEmailAddress, string token, Uri link, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.ConfirmEmailSubject), token];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "EmailToken", link.ToString());
        }

        var body = await BuildBody<EmailTokenTemplate>(new Dictionary<string, object?>()
        {
            [nameof(EmailTokenTemplate.Model)] = new EmailTokenTemplateModel { Email = toEmailAddress, Token = token, Link = link, ValidFor = appSettings.Identity.EmailTokenLifetime },
            [nameof(EmailTokenTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, toEmailAddress!, user.DisplayName!, subject);
    }

    public virtual async Task SendElevatedAccessToken(User user, string token, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.ElevatedAccessCodeSubject), token];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "ElevatedAccess");
        }

        var body = await BuildBody<ElevatedAccessTokenTemplate>(new Dictionary<string, object?>()
        {
            [nameof(ElevatedAccessTokenTemplate.Model)] = new ElevatedAccessTokenTemplateModel { DisplayName = user.DisplayName!, Token = token, ValidFor = appSettings.Identity.BearerTokenExpiration },
            [nameof(ElevatedAccessTokenTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    public virtual async Task SendNewSignIn(User user, string device, string ip, DateTimeOffset at, Uri sessionsLink, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.NewSignInSubject)];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "NewSignIn", sessionsLink.ToString());
        }

        var body = await BuildBody<NewSignInTemplate>(new Dictionary<string, object?>()
        {
            [nameof(NewSignInTemplate.Model)] = new NewSignInTemplateModel
            {
                DisplayName = user.DisplayName!,
                Device = device,
                Ip = ip,
                At = $"{at.UtcDateTime.ToString("g", CultureInfo.CurrentUICulture)} UTC",
                SessionsLink = sessionsLink
            },
            [nameof(NewSignInTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    public virtual async Task SendAccountAlreadyExists(User user, Uri signInLink, Uri forgotPasswordLink, CancellationToken cancellationToken)
    {
        var subject = emailLocalizer[nameof(ApiStrings.AccountExistsSubject)];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "AccountAlreadyExists", signInLink.ToString());
        }

        var body = await BuildBody<AccountAlreadyExistsTemplate>(new Dictionary<string, object?>()
        {
            [nameof(AccountAlreadyExistsTemplate.Model)] = new AccountAlreadyExistsTemplateModel
            {
                DisplayName = user.DisplayName!,
                SignInLink = signInLink,
                ForgotPasswordLink = forgotPasswordLink
            },
            [nameof(AccountAlreadyExistsTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    //#if (signalR == true)
    /// <summary>The team has answered the request <paramref name="code"/> names, which the person reads in the AI chat: the answer itself isn't in the email.</summary>
    public virtual Task SendSupportRequestAnswered(string toEmailAddress, string? toName, string code, string? cultureName, Uri webAppUrl, CancellationToken cancellationToken)
    {
        return InCulture(CultureInfoManager.GetCultureInfo(cultureName), async () =>
        {
            var subject = emailLocalizer[nameof(ApiStrings.SupportRequestAnsweredSubject), code];

            if (hostEnvironment.IsDevelopment())
            {
                LogSendEmail(logger, subject, toEmailAddress, "SupportRequestAnswered", webAppUrl.ToString());
            }

            var body = await BuildBody<SupportRequestAnsweredTemplate>(new Dictionary<string, object?>()
            {
                [nameof(SupportRequestAnsweredTemplate.Model)] = new SupportRequestAnsweredTemplateModel { DisplayName = toName, Code = code, WebAppUrl = webAppUrl }
            });

            await SendEmail(body, toEmailAddress, toName ?? toEmailAddress, subject);
        });
    }
    //#endif

    /// <summary>Sends a message the recipient didn't ask for in their own language.</summary>
    public async Task InRecipientCulture(User user, Func<Task> send, CancellationToken cancellationToken)
    {
        // The recipient is NOT the caller: CurrentUICulture belongs to the INVITER's request, to whoever just signed in, or to
        // the server in a background job, so prefer the culture the recipient's most recent session reported (See UserController.UpdateSession;
        // sessions that never reported one are skipped). No session culture -> the current one stays the best guess.
        var recipientCulture = CultureInfoManager.GetCultureInfo(await dbContext.UserSessions
            .Where(session => session.UserId == user.Id && session.CultureName != null)
            .OrderByDescending(session => session.RenewedOn ?? session.StartedOn)
            .Select(session => session.CultureName)
            .FirstOrDefaultAsync(cancellationToken));

        await InCulture(recipientCulture, send);
    }

    private static async Task InCulture(CultureInfo? recipientCulture, Func<Task> send)
    {
        // Flow-scoped and restored below, so the rest of the caller's request stays in their own culture.
        var (originalCulture, originalUICulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);

        if (recipientCulture is not null)
        {
            CultureInfo.CurrentCulture = recipientCulture;
            CultureInfo.CurrentUICulture = recipientCulture;
        }

        try
        {
            await send();
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUICulture;
        }
    }

    //#if (multitenant == true)
    public virtual Task SendTenantInvitation(User user, string inviterDisplayName, string tenantTitle, Uri link, CancellationToken cancellationToken)
    {
        return InRecipientCulture(user, () => SendTenantInvitationCore(user, inviterDisplayName, tenantTitle, link), cancellationToken);
    }

    /// <summary>The tenant's domain has lost its TXT record, and stops serving the tenant at <paramref name="servesUntil"/>.</summary>
    public virtual Task SendTenantDomainRecordMissing(User user, string tenantTitle, string domain, DateTimeOffset servesUntil, Uri webAppUrl, CancellationToken cancellationToken)
    {
        return InRecipientCulture(user, () => SendTenantDomainRecordMissingCore(user, tenantTitle, domain, servesUntil, webAppUrl), cancellationToken);
    }

    public virtual Task SendTenantClosed(User user, string tenantTitle, DateTimeOffset deletionOn, bool isReminder, Uri webAppUrl, CancellationToken cancellationToken)
    {
        return InRecipientCulture(user, () => SendTenantClosedCore(user, tenantTitle, deletionOn, isReminder, webAppUrl), cancellationToken);
    }

    private async Task SendTenantInvitationCore(User user, string inviterDisplayName, string tenantTitle, Uri link)
    {
        var subject = emailLocalizer[nameof(ApiStrings.TenantInvitationSubject), inviterDisplayName, tenantTitle];

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "TenantInvitation", link.ToString());
        }

        var body = await BuildBody<TenantInvitationTemplate>(new Dictionary<string, object?>()
        {
            [nameof(TenantInvitationTemplate.Model)] = new TenantInvitationTemplateModel
            {
                DisplayName = user.DisplayName!,
                InviterDisplayName = inviterDisplayName,
                TenantTitle = tenantTitle,
                Link = link
            },
            [nameof(TenantInvitationTemplate.HttpContext)] = httpContextAccessor.HttpContext
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    private async Task SendTenantDomainRecordMissingCore(User user, string tenantTitle, string domain, DateTimeOffset servesUntil, Uri webAppUrl)
    {
        var subject = emailLocalizer[nameof(ApiStrings.TenantDomainRecordMissingSubject), domain, tenantTitle];
        var link = new Uri(webAppUrl, PageUrls.ManageMyTenants);

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "TenantDomainRecordMissing", link.ToString());
        }

        var body = await BuildBody<TenantDomainRecordMissingTemplate>(new Dictionary<string, object?>()
        {
            [nameof(TenantDomainRecordMissingTemplate.Model)] = new TenantDomainRecordMissingTemplateModel
            {
                DisplayName = user.DisplayName!,
                TenantTitle = tenantTitle,
                Domain = domain,
                ServesUntil = servesUntil.UtcDateTime.ToString("D", CultureInfo.CurrentUICulture),
                WebAppUrl = webAppUrl,
                Link = link
            }
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }

    private async Task SendTenantClosedCore(User user, string tenantTitle, DateTimeOffset deletionOn, bool isReminder, Uri webAppUrl)
    {
        var deletionDate = deletionOn.UtcDateTime.ToString("D", CultureInfo.CurrentUICulture);
        var subject = isReminder
            ? emailLocalizer[nameof(ApiStrings.TenantDeletionReminderSubject), tenantTitle, deletionDate]
            : emailLocalizer[nameof(ApiStrings.TenantClosedSubject), tenantTitle];
        var link = new Uri(webAppUrl, PageUrls.ManageMyTenants);

        if (hostEnvironment.IsDevelopment())
        {
            LogSendEmail(logger, subject, user.Email!, "TenantClosed", link.ToString());
        }

        var body = await BuildBody<TenantClosedTemplate>(new Dictionary<string, object?>()
        {
            [nameof(TenantClosedTemplate.Model)] = new TenantClosedTemplateModel
            {
                DisplayName = user.DisplayName!,
                Subject = subject,
                TenantTitle = tenantTitle,
                DeletionOn = deletionDate,
                WebAppUrl = webAppUrl,
                Link = link
            }
        });

        await SendEmail(body, user.Email!, user.DisplayName!, subject);
    }
    //#endif

    private async Task<string> BuildBody<TTemplate>(Dictionary<string, object?> parameters)
        where TTemplate : IComponent
    {
        var body = await htmlRenderer.Dispatcher.InvokeAsync(async () =>
        {
            var renderedComponent = await htmlRenderer.RenderComponentAsync<TTemplate>(ParameterView.FromDictionary(parameters));

            return renderedComponent.ToHtmlString();
        });

        return body!;
    }

    private async Task SendEmail(string body, string toEmailAddress, string toName, string subject)
    {
        backgroundJobClient.Enqueue<EmailServiceJobsRunner>(jobRunner => jobRunner.SendEmailJob(toEmailAddress, toName, subject, body));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{type} e-mail with subject '{subject}' to {toEmailAddress}. {link}")]
    private static partial void LogSendEmail(ILogger logger, string subject, string toEmailAddress, string type, string? link = null);
}
