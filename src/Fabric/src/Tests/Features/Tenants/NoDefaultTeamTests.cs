using System.Security.Claims;
using Bit.Fabric.Server.Api;
using Bit.Fabric.Server.Api.Features.AppSettings;
using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Server.Api.Features.Projects.Models;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Tests.Features.Identity;
using Microsoft.Extensions.Options;

namespace Bit.Fabric.Tests.Features.Tenants;

[TestClass]
public class NoDefaultTeamTests
{
    private const string AiChat = "FeatureSwitches:AiChat";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A request without a team, a visitor's or that of an account in no team yet, belongs to none: it reads none of a
    /// team's rows and adds none, it gets the whole app's settings rather than the seeded Store team's, and the account it
    /// creates joins no team.
    /// </summary>
    // DoNotParallelize: the Store team's value of a setting reaches every server the tests start meanwhile, in the same database.
    [TestMethod, DoNotParallelize]
    public async Task ARequestWithoutATeam_Should_BelongToNone()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var storesProject = new Project { Id = Guid.NewGuid(), TenantId = TenantConfiguration.SeededTenantId, Name = "Store's", CreatedOn = DateTimeOffset.UtcNow };
        var storesValue = new AppSetting { Key = AiChat, Value = nameof(FeatureAccess.Off), TenantId = TenantConfiguration.SeededTenantId };

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Projects.AddAsync(storesProject, cancellationToken);
            await dbContext.AppSettings.AddAsync(storesValue, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<AppSettingsStore>().Reload(cancellationToken);
        }

        try
        {
            var wholeAppValue = server.ApiApp.Services.GetRequiredService<IOptionsMonitor<ServerApiSettings>>().CurrentValue.FeatureSwitches.AiChat;
            Assert.AreNotEqual(FeatureAccess.Off, wholeAppValue);

            await using (var visitorsRequest = Request(server, user: new ClaimsPrincipal(new ClaimsIdentity())))
            {
                var dbContext = visitorsRequest.ServiceProvider.GetRequiredService<AppDbContext>();

                Assert.IsFalse(await dbContext.Projects.AnyAsync(project => project.Id == storesProject.Id, cancellationToken), "A visitor read the Store team's project.");
                await Assert.ThrowsAsync<InvalidOperationException>(async () => await dbContext.Projects.AddAsync(new() { Name = "Nobody's", CreatedOn = DateTimeOffset.UtcNow }, cancellationToken),
                    "A visitor's project landed in a team.");

                Assert.AreEqual(wholeAppValue, visitorsRequest.ServiceProvider.GetRequiredService<ServerApiSettings>().FeatureSwitches.AiChat,
                    "A visitor got the Store team's settings.");
            }

            await using (var storeMembersRequest = Request(server, user: new ClaimsPrincipal(new ClaimsIdentity([new Claim(AppClaimTypes.TENANT_ID, TenantConfiguration.SeededTenantId.ToString())], "Test"))))
            {
                Assert.AreEqual(FeatureAccess.Off, storeMembersRequest.ServiceProvider.GetRequiredService<ServerApiSettings>().FeatureSwitches.AiChat,
                    "The Store team's member didn't get the Store team's settings.");
                Assert.IsTrue(await storeMembersRequest.ServiceProvider.GetRequiredService<AppDbContext>().Projects.AnyAsync(project => project.Id == storesProject.Id, cancellationToken),
                    "The Store team's member didn't read the Store team's project.");
            }

            var email = await TestUsers.SignUp(server, cancellationToken);
            var userId = await TestAccountUtils.ReadUserId(server, email, cancellationToken);

            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserRoles.IgnoreQueryFilters().AnyAsync(userRole => userRole.UserId == userId, cancellationToken),
                    "A new account joined a team's group.");
            }
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.AppSettings.Where(row => row.Id == storesValue.Id).ExecuteDeleteAsync(cancellationToken);
            await dbContext.Projects.IgnoreQueryFilters().Where(project => project.Id == storesProject.Id).ExecuteDeleteAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<AppSettingsStore>().Reload(cancellationToken);
        }
    }

    /// <summary>
    /// The AI chat has one prompt for the whole app: a new team gets none of its own, a team's admin can neither read nor
    /// change it, and what a global admin saves is what a visitor's chat reads.
    /// </summary>
    // DoNotParallelize: the prompt it changes is the one every chat test reads.
    [TestMethod, DoNotParallelize]
    public async Task TheAiChatsPrompt_Should_BeOneForTheWholeApp()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var teamAdminClient = server.CreateAppClient();
        var (teamAdminEmail, _) = await TestAccountUtils.CreateAndSignIn(teamAdminClient, cancellationToken);
        await TestAccountUtils.Elevate(teamAdminClient, teamAdminEmail, cancellationToken);
        var team = await teamAdminClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await teamAdminClient.AuthManager.SwitchTenant(team.Id, cancellationToken));

        var teamAdminsChatbot = teamAdminClient.GetController<IChatbotController>();
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => teamAdminsChatbot.GetSystemPrompts(cancellationToken), "A team's admin read the prompt.");
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => teamAdminsChatbot.GetSupportRequests(cancellationToken), "A team's admin read what people asked bit Fabric's team.");
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => teamAdminsChatbot.UpdateSystemPrompt(new() { PromptKind = PromptKind.Support, Markdown = "Hijacked" }, cancellationToken),
            "A team's admin changed the prompt.");

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.AreEqual(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().SystemPrompts.CountAsync(prompt => prompt.PromptKind == PromptKind.Support, cancellationToken),
                "A team got a prompt of its own.");
        }

        await using var globalAdminClient = server.CreateAppClient();
        var (globalAdminEmail, globalAdminId) = await TestAccountUtils.CreateAndSignIn(globalAdminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(globalAdminClient, globalAdminId, cancellationToken);
        await TestAccountUtils.Elevate(globalAdminClient, globalAdminEmail, cancellationToken);

        var chatbot = globalAdminClient.GetController<IChatbotController>();
        var prompt = (await chatbot.GetSystemPrompts(cancellationToken)).Single(prompt => prompt.PromptKind == PromptKind.Support);
        var original = prompt.Markdown;

        try
        {
            prompt.Markdown = $"{original}\n- {Guid.NewGuid()}";
            prompt = await chatbot.UpdateSystemPrompt(prompt, cancellationToken);

            await using var visitorsRequest = Request(server, user: new ClaimsPrincipal(new ClaimsIdentity()));
            Assert.AreEqual(prompt.Markdown, SystemPromptProvider.GetSystemPrompt(PromptKind.Support, visitorsRequest.ServiceProvider), "A visitor's chat didn't read the saved prompt.");
        }
        finally
        {
            prompt.Markdown = original;
            await chatbot.UpdateSystemPrompt(prompt, cancellationToken);
        }
    }

    /// <summary>A scope of the api with a request of <paramref name="user"/>'s, which is what TenantProvider reads.</summary>
    private static AsyncServiceScope Request(AppTestServer server, ClaimsPrincipal user)
    {
        var scope = server.ApiApp.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider, User = user };
        return scope;
    }
}
