using Microsoft.Playwright.TestAdapter;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Chatbot;

[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebAiChatbotTests : AiChatbotTestsBase
{
    private const string PwaQuestion = "How do I install the PWA version of this app?";

    private const string ProductQuestion = "I'm looking for a gift for a friend who loves coffee, under 60 dollars!";

    private const decimal ProductQuestionBudget = 60;

    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>
    /// The browser this run drives, as the assistant would name it. <c>BROWSER</c> in .runsettings picks it, so the
    /// same test asserts something different per engine.
    /// </summary>
    // Qualified because the inherited BrowserType property (an IBrowserType) shadows the type of the same name.
    private static string ExpectedBrowser => PlaywrightSettingsProvider.BrowserName switch
    {
        Microsoft.Playwright.BrowserType.Firefox => "Mozilla Firefox",
        Microsoft.Playwright.BrowserType.Webkit => "Safari",
        _ => "Google Chrome, or another Chromium based browser such as Edge",
    };

    [TestMethod]
    [DataRow(App.Sales, DisplayName = nameof(App.Sales))]
    [DataRow(App.Todo, DisplayName = nameof(App.Todo))]
    [DataRow(App.AdminPanel, DisplayName = nameof(App.AdminPanel))]
    [DataRow(App.AdminPanelWasmStandalone, DisplayName = nameof(App.AdminPanelWasmStandalone))]
    public override Task Assistant_Should_SayAQuestionIsNotItsBusiness_WhenItIsNotAboutTheApp(App app)
        => base.Assistant_Should_SayAQuestionIsNotItsBusiness_WhenItIsNotAboutTheApp(app);

    /// <summary>
    /// Installing a PWA differs per browser, and the assistant is only ever given the device string the client built
    /// from the user agent (See <c>AppClientCoordinator</c> setting <c>TelemetryContext.Platform</c>, read by the
    /// system prompt as <c>{{DeviceInfo}}</c>). So the steps are right only if that string arrived and was understood.
    /// <para>
    /// Not firefox: desktop firefox has no install at all, so a correct answer either sends the user to another
    /// browser or gives steps that do not work - and there is no right answer left to assert.
    /// </para>
    /// </summary>
    [TestMethod]
    public async Task Assistant_Should_ExplainPwaInstallation_ForTheBrowserTheRunIsOn()
    {
        if (PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Firefox)
            Assert.Inconclusive("Desktop firefox cannot install a PWA, so there are no firefox steps for the assistant to get right.");

        var panel = await OpenChatPanel(App.Sales);

        var answer = await panel.Ask(PwaQuestion);

        await AiAnswerJudge.AssertAnswer(PwaQuestion,
            $"""
            The assistant explains how to install this web app to the device, and the steps it gives are the ones for
            {ExpectedBrowser} - it has recognised which browser the user is on. Steps for a different browser, or
            steps that avoid naming any browser and could be about any of them, fail.
            """,
            answer, TestContext.CancellationToken);
    }

    /// <summary>
    /// <c>GetProductRecommendations</c> searches the deployment's own products, so what comes back has to be
    /// products in that database at the prices it holds - one the model made up would read just as well and be worth
    /// nothing. They are shown as cards (See <c>ShowProducts</c>), which the answer only talks about. Sales only, as the
    /// module with products.
    /// </summary>
    [TestMethod]
    public async Task Assistant_Should_RecommendProductsThatAreInTheDatabase()
    {
        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        // Unfiltered: this host carries no tenant of its own.
        var catalogue = await dbContext.Products.IgnoreQueryFilters()
            .Where(product => product.TenantId == TenantConfiguration.FallbackTenantId && product.IsPublished)
            .Select(product => new { Name = product.Name!, product.Price, product.StockQuantity })
            .ToArrayAsync(TestContext.CancellationToken);

        Assert.IsNotEmpty(catalogue, "The store has no products, so there is nothing the assistant could correctly recommend.");

        var panel = await OpenChatPanel(App.Sales);

        var answer = await panel.Ask(ProductQuestion);

        var shown = await panel.ReadProductCards();

        var recommended = catalogue.Where(product => shown.Contains(product.Name, StringComparer.OrdinalIgnoreCase)).ToArray();

        Assert.IsNotEmpty(recommended,
            $"""
            The product cards show none of the store's {catalogue.Length} products, so whatever was recommended did not
            come from its database.

            Shown: {string.Join(", ", shown)}
            Answered: {answer}
            """);

        Assert.Contains(product => product.Price <= ProductQuestionBudget, recommended,
            $"Every product on the cards is above the {ProductQuestionBudget:N0} dollars the question set: " +
            $"{string.Join(", ", recommended.Select(product => $"{product.Name} at {product.Price:N0}"))}");

        // The cards come from the database by id, so they can't invent a product; the answer around them still can.
        await AiAnswerJudge.AssertAnswer(ProductQuestion,
            $"""
            The assistant recommends products for this request rather than declining it, ones a person who loves coffee
            would use. They are shown to the user as cards, listed after the answer below, and the answer talks about them.
            Every product the answer or the cards name - with any price given for it - appears in this catalogue:
            {string.Join(Environment.NewLine, catalogue.Select(product => $"- {product.Name}, {product.Price:N0}{(product.StockQuantity is 0 ? ", out of stock" : null)}"))}
            A product that is not in the catalogue, or one given a price the catalogue does not hold for it, fails. So does
            one recommended above the {ProductQuestionBudget:N0} dollars the question set - naming one to rule it out as too
            expensive is fine, recommending it is not. Products in the catalogue that are left out are fine, and so is any
            advice around them, or a word on what one of these products comes with or does without, which names no other product.
            """,
            $"{answer}{Environment.NewLine}{Environment.NewLine}Cards shown: {string.Join("; ", shown)}", TestContext.CancellationToken);
    }
}
