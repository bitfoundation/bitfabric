//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Identity.Dtos;
//#endif
using Microsoft.Extensions.AI;

namespace Boilerplate.Tests.Features.Chatbot;

[TestClass, TestCategory("UITest"), Retry(2)]
public class AiChatFollowsThePersonTests : AiChatPanelTestBase
{
    private const string Question = "what do you offer?";

    /// <summary>
    /// What a visitor asked goes on once they sign in, the chat opened again only after a reload.
    /// </summary>
    [TestMethod]
    public async Task TheConversationFollowsThePerson()
    {
        var cancellationToken = TestContext.CancellationToken;

        var chatClient = new TestChatClient { StreamingUpdates = (_, _) => [new ChatResponseUpdate(ChatRole.Assistant, "Here is a list.")] };

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            // Without a chat api key the agents aren't registered; the key is never used.
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        // ---- A visitor asks, then signs in with the chat closed ----
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        var panel = await OpenChatPanel();
        await SendChatMessage(panel, Question, chatClient);
        await WaitUntilKeptOnTheDevice(Question);

        var user = await TestUser.CreateAndSignIn(Page, server, cancellationToken);

        panel = await OpenChatPanel();
        await Expect(panel.GetByText(Question)).ToBeVisibleAsync();
        //#if (multitenant == true)

        // ---- A first tenant is entered with it... ----
        await Enter(await AddTenant(server, user.Id), server, cancellationToken);
        panel = await OpenChatPanel();
        await Expect(panel.GetByText(Question)).ToBeVisibleAsync();

        // ---- ...and another tenant gets a conversation of its own ----
        await Enter(await AddTenant(server, user.Id), server, cancellationToken);
        panel = await OpenChatPanel();
        await Expect(panel.GetByText(Question)).ToHaveCountAsync(0);
        Assert.IsFalse(await IsKeptOnTheDevice(Question), "The conversation of the first tenant is still kept on the device.");
        //#endif
    }
    //#if (multitenant == true)

    /// <summary>Puts the page into the tenant, by the tokens the app itself would keep after a switch.</summary>
    private async Task Enter(Guid tenantId, AppTestServer server, CancellationToken cancellationToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        var refreshToken = await Page.EvaluateAsync<string>("() => localStorage.getItem('refresh_token') ?? sessionStorage.getItem('refresh_token')");
        using var response = await httpClient.PostAsJsonAsync("api/v1/Identity/Refresh", new RefreshTokenRequestDto { RefreshToken = refreshToken, RequestedTenantId = tenantId }, cancellationToken);
        var tokens = (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<TokenResponseDto>(cancellationToken))!;

        foreach (var (name, value) in new[] { ("access_token", tokens.AccessToken!), ("refresh_token", tokens.RefreshToken!) })
        {
            await Page.EvaluateAsync("([name, value]) => (localStorage.getItem(name) ? localStorage : sessionStorage).setItem(name, value)", new[] { name, value });
        }

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
    }

    private static async Task<Guid> AddTenant(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var name = $"t{Guid.NewGuid():N}";
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = name, Title = name, IsActive = true };

        await dbContext.Tenants.AddAsync(tenant);
        await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow });
        await dbContext.SaveChangesAsync();

        return tenant.Id;
    }
    //#endif
}
