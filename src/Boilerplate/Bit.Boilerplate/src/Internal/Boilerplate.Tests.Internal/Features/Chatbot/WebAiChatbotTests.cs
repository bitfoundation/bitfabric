using Microsoft.Playwright.TestAdapter;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Chatbot;

[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebAiChatbotTests : AiChatbotTestsBase
{
    private const string PwaQuestion = "How do I install the PWA version of this app?";

    private const string ProductQuestion = "I'm searching for a Benz SUV electric car with a 75K budget!";

    /// <summary>The seeded manufacturer the product question names; see CategoryConfiguration.</summary>
    private const string BenzCategory = "Benz";

    private const decimal ProductQuestionBudget = 75_000;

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
    /// <c>GetProductRecommendations</c> searches the deployment's own products, so what comes back has to be cars in
    /// that database at the prices it holds - one written out of the model's own knowledge of Mercedes-Benz would
    /// read just as well and be worth nothing. The cars are shown as cards (See <c>ShowProducts</c>), which the answer
    /// only talks about. Sales only, as the module with products.
    /// </summary>
    [TestMethod]
    public async Task Assistant_Should_RecommendProductsThatAreInTheDatabase()
    {
        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        // Unfiltered: the products belong to the deployment's store tenant, and this host carries no tenant of its own.
        var benzCars = await dbContext.Products.IgnoreQueryFilters()
            .Where(product => product.Category!.Name == BenzCategory)
            .Select(product => new { Name = product.Name!, product.Price })
            .ToArrayAsync(TestContext.CancellationToken);

        Assert.IsGreaterThan(0, benzCars.Length,
            $"The deployment's database holds no '{BenzCategory}' products, so there is nothing the assistant could correctly recommend.");

        var panel = await OpenChatPanel(App.Sales);

        var answer = await panel.Ask(ProductQuestion);

        var shown = await panel.ReadProductCards();

        var recommended = benzCars.Where(car => shown.Contains(car.Name, StringComparer.OrdinalIgnoreCase)).ToArray();

        Assert.IsGreaterThan(0, recommended.Length,
            $"""
            The product cards show none of the {benzCars.Length} {BenzCategory} cars in the deployment's database, so
            whatever was recommended did not come from there.

            Shown: {string.Join(", ", shown)}
            Answered: {answer}
            """);

        Assert.Contains(car => car.Price <= ProductQuestionBudget, recommended,
            $"Every {BenzCategory} car on the cards is above the {ProductQuestionBudget:N0} budget the question set: " +
            $"{string.Join(", ", recommended.Select(car => $"{car.Name} at {car.Price:N0}"))}");

        // The cards come from the database by id, so they can't invent a car; the answer around them still can.
        await AiAnswerJudge.AssertAnswer(ProductQuestion,
            $"""
            The assistant recommends cars for this request rather than declining it. The cars are shown to the user as
            cards, listed after the answer below, and the answer talks about them. Every car the answer or the cards name
            - with any price given for it - appears in this catalogue:
            {string.Join(Environment.NewLine, benzCars.Select(car => $"- {car.Name}, {car.Price:N0}"))}
            A car that is not in the catalogue, or one given a price the catalogue does not hold for it, fails. So does
            one recommended above the {ProductQuestionBudget:N0} budget the question set - naming a car to rule it out as
            too expensive is fine, recommending it is not. Cars in the catalogue that are left out are fine, and so is
            any advice around them.
            """,
            $"{answer}{Environment.NewLine}{Environment.NewLine}Cards shown: {string.Join("; ", shown)}", TestContext.CancellationToken);
    }
}
