using System.Reflection;
using Bit.Fabric.Server.Api.Features.Attachments;
using Bit.Fabric.Server.Api.Features.Identity;
using Bit.Fabric.Shared.Features.AppSettings;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.BackgroundJobs;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Identity.OAuth;
using Bit.Fabric.Shared.Features.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The management pages, and what they read as much as what they change, need the user to have confirmed it's them. The
/// confirmation lasts as long as the setting says, whatever the access tokens' own lifetime.
/// </summary>
[TestClass]
public class ManagementAsksForAVerifiedSessionTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public void EveryManagementPageAndEndpoint_Should_AskForAVerifiedSession()
    {
        string[] managementFeatures = [.. new[] { typeof(AppFeatures.Management), typeof(AppFeatures.System) }
            .SelectMany(group => group.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(feature => (string)feature.GetRawConstantValue()!)];

        string[] PoliciesOf(params MemberInfo[] members) => [.. members
            .SelectMany(member => member.GetCustomAttributes(inherit: true)).OfType<IAuthorizeData>().Select(data => data.Policy).OfType<string>()];

        // The App settings page opens to whoever manages the settings or the tenant (See ISharedServiceCollectionExtensions).
        string[] pagePolicies = [.. managementFeatures, AuthPolicies.APP_SETTINGS_PAGE];

        var managementPages = typeof(Client.Core.Components.Routes).Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(Microsoft.AspNetCore.Components.RouteAttribute), inherit: false) && type.IsAssignableTo(typeof(IComponent)))
            .Select(page => (Name: page.Name, Policies: PoliciesOf(page)))
            .Where(page => page.Policies.Intersect(pagePolicies).Any()).ToArray();

        // What gives a management page its data asks for the page's own feature.
        var pagesFeatures = managementPages.SelectMany(page => page.Policies).Append(AppFeatures.Management.AppSettings_Manage)
            .Append(AppFeatures.Management.Tenant_Manage)
            .Intersect(managementFeatures).ToArray();

        // A team's logo changes without a confirmation, as a profile picture does.
        string[] withoutConfirmation = [$"{nameof(AttachmentController)}.{nameof(AttachmentController.UploadTeamLogo)}", $"{nameof(AttachmentController)}.{nameof(AttachmentController.DeleteTeamLogo)}"];

        var managementEndpoints = typeof(UserManagementController).Assembly.GetTypes()
            .Where(type => type.IsAssignableTo(typeof(ControllerBase)) && type.IsAbstract is false)
            .SelectMany(controller => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(action => action.IsDefined(typeof(HttpMethodAttribute), inherit: true))
                .Select(action => (Name: $"{controller.Name}.{action.Name}", Policies: PoliciesOf(controller, action))))
            .Where(endpoint => endpoint.Policies.Intersect(pagesFeatures).Any()).ToArray();

        Assert.IsNotEmpty(managementPages);
        Assert.IsNotEmpty(managementEndpoints);
        Assert.AreEqual("", string.Join(", ", managementPages.Concat(managementEndpoints)
            .Where(item => item.Policies.Contains(AuthPolicies.ELEVATED_ACCESS) is false && withoutConfirmation.Contains(item.Name) is false).Select(item => item.Name)), "These open, or answer, a session that confirmed nothing.");
        Assert.AreEqual("", string.Join(", ", managementPages.Concat(managementEndpoints)
            .Where(item => item.Policies.Contains(AppFeatures.Management.Tenant_Manage) && item.Policies.Contains(AuthPolicies.PRIVILEGED_ACCESS) is false).Select(item => item.Name)), "These open, or answer, a session past the limit of privileged ones.");
    }

    [TestMethod]
    public async Task ManagementReads_Should_AnswerOnlyAVerifiedSession()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["Identity:ElevatedAccessExpiration"] = "0.00:20:00").Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);

        // A password sign-in confirms nothing beyond the password.
        await client.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken);

        var users = client.GetController<IUserManagementController>();
        var groups = client.GetController<IRoleManagementController>();
        var audit = client.GetController<IAuditController>();
        var jobs = client.GetController<IBackgroundJobsController>();

        Dictionary<string, Func<Task>> reads = new()
        {
            ["the users"] = () => users.WithQuery("$top=1").GetUsers(cancellationToken),
            ["the online users' count"] = () => users.GetOnlineUsersCount(cancellationToken),
            ["a user's sessions"] = () => users.GetUserSessions(userId, cancellationToken),
            ["a user's features"] = () => users.GetClaims(userId, cancellationToken),
            ["the user groups"] = () => groups.WithQuery("$top=1").GetRoles(cancellationToken),
            ["the settings"] = () => client.GetController<IAppSettingsController>().GetSettings(cancellationToken),
            ["the system prompts"] = () => client.GetController<IChatbotController>().GetSystemPrompts(cancellationToken),
            ["the support requests"] = () => client.GetController<IChatbotController>().WithQuery("$top=1").GetSupportRequests(cancellationToken),
            ["the activity log"] = () => audit.WithQuery("$top=1").GetLog(cancellationToken),
            ["the activity log's people"] = () => audit.GetPeople(cancellationToken),
            ["an item's history"] = () => audit.WithQuery("$top=1").GetItemHistory(AuditItemType.User, userId.ToString(), cancellationToken),
            ["the connected applications"] = () => client.GetController<IOAuthClientManagementController>().GetAllClients(cancellationToken),
            ["the tenants"] = () => client.GetController<ITenantManagementController>().WithQuery("$top=1").GetTenants(cancellationToken),
            ["the background jobs' counts"] = () => jobs.GetOverview(cancellationToken),
            ["the background jobs"] = () => jobs.GetJobs(BackgroundJobState.Succeeded, 0, 1, null, cancellationToken),
            ["the recurring jobs"] = () => jobs.GetRecurringJobs(cancellationToken)
        };

        foreach (var (name, read) in reads)
        {
            await Assert.ThrowsExactlyAsync<ForbiddenException>(read, $"A session that confirmed nothing reads {name}.");
        }

        var confirmedOn = DateTimeOffset.UtcNow;
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        foreach (var (_, read) in reads)
        {
            await read();
        }

        var until = await ElevatedUntil(client);
        Assert.IsNotNull(until);
        Assert.AreEqual(20, (until.Value - confirmedOn).TotalMinutes, delta: 1, "The confirmation doesn't last as long as the setting says.");

        await client.AuthManager.RefreshToken(requestedBy: nameof(ManagementReads_Should_AnswerOnlyAVerifiedSession));
        Assert.AreEqual(until, await ElevatedUntil(client), "Renewing the access token changed when the confirmation ends.");
    }

    private static async Task<DateTimeOffset?> ElevatedUntil(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetElevatedSessionExpiresOn();
    }
}
