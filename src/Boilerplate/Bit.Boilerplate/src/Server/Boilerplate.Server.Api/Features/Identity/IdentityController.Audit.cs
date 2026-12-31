//+:cnd:noEmit
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif

namespace Boilerplate.Server.Api.Features.Identity;

/// <summary>The activity log's sign-in rows and the New sign-in message (See specs/audit-log.md).</summary>
public partial class IdentityController
{
    private const int MaxNewSignInTextsPerDay = 3;

    [AutoInject] private IStringLocalizer<ApiStrings> emailLocalizer = default!;

    /// <summary>Added before the sign-in's SaveChanges, so the session and its row are saved together.</summary>
    private async Task<AuditEntry> RecordSignIn(User user,
        //#if (multitenant == true)
        Guid? tenantId,
        //#endif
        string? method, string? secondFactor, CancellationToken cancellationToken)
    {
        List<AuditChangeDto> changes = [new("Method", null, method)];

        if (secondFactor is not null)
        {
            changes.Add(new("SecondFactor", null, secondFactor));
        }

        var row = DbContext.Audit(AuditAction.SignedIn, AuditItemType.Account, user.Id.ToString(), user.DisplayName, aboutUserId: user.Id, changes);
        row.UserId = user.Id;
        //#if (multitenant == true)
        row.TenantId = tenantId;
        //#endif

        // Each distinct answer of "was it this IP?" among the user's earlier sign-ins: none means a first sign-in, which alerts nobody.
        var fromThisIp = await DbContext.AuditEntries
            .Where(e => e.UserId == user.Id && e.Action == AuditAction.SignedIn)
            .Select(e => e.Ip == row.Ip)
            .Distinct()
            .ToListAsync(cancellationToken);

        row.Alerted = fromThisIp is [false];

        return row;
    }

    /// <summary>
    /// Only on a confirmed account: a sign-in with a code to an unknown email or phone creates an unconfirmed one, and a bot
    /// trying those would otherwise fill the table.
    /// </summary>
    private async Task RecordFailedSignIn(User user, string reason, CancellationToken cancellationToken)
    {
        if (await userConfirmation.IsConfirmedAsync(userManager, user) is false)
            return;

        List<AuditChangeDto> changes = [new("Reason", null, reason)];

        if (await userManager.IsLockedOutAsync(user))
        {
            changes.Add(new("LockedOut", null, "true"));
        }

        var row = DbContext.Audit(AuditAction.SignInFailed, AuditItemType.Account, user.Id.ToString(), user.DisplayName, aboutUserId: user.Id, changes);
        //#if (multitenant == true)
        row.TenantId = await GetTenantId(user.Id, cancellationToken);
        //#endif

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// To every confirmed email and phone of the user, and to every session of theirs that allows notifications, since the
    /// message holds no secret. The phone gets a text: WhatsApp and Telegram carry only sign-in codes.
    /// </summary>
    private async Task SendNewSignInAlert(User user, AuditEntry row, CancellationToken cancellationToken)
    {
        var sessionsPage = $"{PageUrls.Settings}/{PageUrls.SettingsSections.Sessions}";
        var sessionsLink = new Uri(HttpContext.Request.GetWebAppUrl(), sessionsPage);
        var device = Request.GetKnownDevice() ?? "?";
        var ip = row.Ip ?? "?";
        var message = emailLocalizer[nameof(ApiStrings.NewSignInShortText), device, ip, sessionsLink.ToString()].ToString();

        List<Task> sendMessagesTasks = [];

        if (await userManager.IsEmailConfirmedAsync(user))
        {
            // The browser may have another account in use. The text goes without it, since a longer one costs more.
            var accountsLink = new Uri(sessionsLink, $"?{DeviceUserSessionDto.QueryParameter}={user.Id}");
            sendMessagesTasks.Add(emailService.SendNewSignIn(user, device, ip, row.At, accountsLink, cancellationToken));
        }

        if (await userManager.IsPhoneNumberConfirmedAsync(user) && await HasTextsLeftToday(user, row, cancellationToken))
        {
            sendMessagesTasks.Add(phoneService.SendSms(message, user.PhoneNumber!));
        }

        //#if (notification == true)
        sendMessagesTasks.Add(pushNotificationService.RequestPush(new()
        {
            Message = message,
            PageUrl = sessionsPage,
            UserRelatedPush = true
        }, customSubscriptionFilter: s => s.UserSession!.UserId == user.Id, cancellationToken: cancellationToken));
        //#endif

        await Task.WhenAll(sendMessagesTasks);
    }

    /// <summary>Each text costs money, and anyone can sign in to an account of their own from one new address after another.</summary>
    private async Task<bool> HasTextsLeftToday(User user, AuditEntry row, CancellationToken cancellationToken)
    {
        var dayAgo = row.At.AddDays(-1);

        return await DbContext.AuditEntries.CountAsync(e => e.UserId == user.Id && e.At > dayAgo && e.Alerted, cancellationToken) <= MaxNewSignInTextsPerDay;
    }
}
