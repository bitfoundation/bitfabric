using Boilerplate.Shared.Features.Products;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Multitenancy;

/// <summary>
/// The second seeded store on the Sales deployment, seen by its own member through what only a deployment has:
/// Cloudflare's edge in front of the api and the home page, and the chatbot's product search with a real model. The api,
/// the sitemap and the output cache in process are src/Tests' ATenantSeesOnlyItsOwnData. The host's own store sells things
/// for the home and this one gear for the outdoors, so an answer or a page that names the wrong store's products is
/// unmistakable.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebTenantIsolationTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task ATenantsMember_Should_SeeOnlyItsOwnCatalogue_InTheApiThePagesAndTheChatbot()
    {
        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        var membersProducts = await PublishedProductNames(TenantConfiguration.SummitTenantId);
        var hostsProducts = await PublishedProductNames(TenantConfiguration.FallbackTenantId);

        await using var memberApiClient = DeployedApiClientProvider.CreateApiClientFor(DeployedApps.Sales);
        await memberApiClient.Services.GetRequiredService<AuthManager>().SignIn(new() { Email = SummitUser.Email, Password = SummitUser.Password, RememberMe = true }, TestContext.CancellationToken);

        // ---- The api, off the very urls Home asks for, after an anonymous visitor asked for them ----
        // FeaturedProducts' query and ProductsSection's first page. Asked anonymously they are answered with the host's
        // store, which the CDN edge and the browser keep under the url alone (See AppResponseCachePolicy), as any visitor
        // of the last five minutes leaves it there. The member must still get their own store's rows (See AuthDelegatingHandler).
        ODataQuery[] homeQueries =
        [
            new() { Top = 5, OrderBy = $"{nameof(ProductDto.IsFeatured)} desc,{nameof(ProductDto.CreatedOn)} desc" },
            new() { Top = 12, Skip = 0, OrderBy = $"{nameof(ProductDto.CreatedOn)} desc,{nameof(ProductDto.ShortId)}" }
        ];

        await using (var anonymousApiClient = DeployedApiClientProvider.CreateApiClientFor(DeployedApps.Sales))
        {
            foreach (var query in homeQueries)
            {
                await anonymousApiClient.Services.GetRequiredService<IProductViewController>().WithQuery(query).Get(TestContext.CancellationToken);
            }
        }

        string[] seenOnHome = [];

        foreach (var query in homeQueries)
        {
            seenOnHome = [.. (await memberApiClient.Services.GetRequiredService<IProductViewController>().WithQuery(query).Get(TestContext.CancellationToken)).Select(p => p.Name!)];

            Assert.IsNotEmpty(seenOnHome, $"'{query}' answered the member with no product at all.");
            Assert.IsEmpty(seenOnHome.Except(membersProducts), $"'{query}' answered the member with the host's store, off a cache keyed on the url alone.");
        }

        // ---- UI: the home page of the signed-in member ----
        // The edge holds the host's answer to both of Home's queries now (See above), so this is the page a member gets
        // whenever anyone had come by first.
        var page = Page;
        await page.GotoAsync(new Uri(new Uri(DeployedApps.Sales), PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await WaitUntilInteractive(page);

        await SignIn(page, SummitUser.Email, SummitUser.Password);
        await page.GoToInApp(PageUrls.Home);

        await Expect(page.GetByText(seenOnHome[0], new() { Exact = true }).First).ToBeVisibleAsync();

        foreach (var hostsProduct in hostsProducts)
        {
            await Expect(page.GetByText(hostsProduct, new() { Exact = true })).ToHaveCountAsync(0);
        }

        // ---- SignalR: the chatbot searches the member's store ----
        const string question = "I'm going camping with a friend for a weekend. Which tent do you have for us?";

        var panel = await AiChatPanel.Open(page);
        var answer = await panel.Ask(question);
        var shown = await panel.ReadProductCards();

        await AiAnswerJudge.AssertAnswer(question,
            $"""
            The assistant offers a tent from this catalogue, in the answer or on the cards listed after it, which the answer
            talks about:
            {string.Join(Environment.NewLine, membersProducts.Select(name => $"- {name}"))}
            Offering or recommending anything that isn't in it fails, above all any of these, which belong to another store,
            so naming one means it searched the wrong catalogue: {string.Join(", ", hostsProducts)}. Saying it has no tent
            fails as well.
            """,
            $"{answer}{Environment.NewLine}{Environment.NewLine}Cards shown: {string.Join("; ", shown)}", TestContext.CancellationToken);

        Task<string[]> PublishedProductNames(Guid tenantId) => dbContext.Products.IgnoreQueryFilters()
            .Where(p => p.TenantId == tenantId && p.IsPublished)
            .OrderBy(p => p.Name)
            .Select(p => p.Name!)
            .ToArrayAsync(TestContext.CancellationToken);
    }
}
