using Boilerplate.Shared.Features.Chatbot;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>The team opens a request on the Support requests page, answers it, and deletes another after a confirmation.</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SupportRequestsPageTests : AppPageTest
{
    [TestMethod]
    public async Task TheTeamAnswersARequestOnItsPage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.ApiAppAddress };
        var code = await SendRequest();
        var otherCode = await SendRequest();

        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);

        // A mailed code gives the step-up the page asks for.
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);
        await Page.GoToInApp(PageUrls.SupportRequests);

        // The newest unanswered are on the first page, whatever other tests left in the database.
        var row = Page.GetByRole(AriaRole.Row).Filter(new() { HasText = code });
        await Expect(row).ToContainTextAsync(AppStrings.SupportRequestNotAnswered);
        await row.GetByText(code).ClickAsync();

        await Expect(Page.GetByText(AppStrings.SupportRequestNoEmail)).ToBeVisibleAsync();
        await Expect(Button(AppStrings.SupportRequestSendAnswer)).ToBeDisabledAsync();
        await Page.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.SupportRequestAnswer }).FillAsync("It works again.");
        await Button(AppStrings.SupportRequestSendAnswer).ClickAsync();

        await Expect(BitSnackBarUtils.GetSnackBar(Page, string.Format(AppStrings.SupportRequestAnswerSent, code))).ToBeVisibleAsync();

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().SupportRequests.IgnoreQueryFilters().SingleAsync(request => request.Code == code, cancellationToken);
            Assert.AreEqual("It works again.", saved.Answer);
        }

        // Behind the unanswered, so it can be on a later page.
        await Expect(row.Filter(new() { HasText = AppStrings.SupportRequestNotAnswered })).ToHaveCountAsync(0);

        var otherRow = Page.GetByRole(AriaRole.Row).Filter(new() { HasText = otherCode });
        await otherRow.GetByText(otherCode).ClickAsync();
        await Button(AppStrings.Delete).ClickAsync();
        await Page.GetByRole(AriaRole.Dialog).Filter(new() { HasText = AppStrings.DeleteSupportRequest }).GetByRole(AriaRole.Button, new() { Name = AppStrings.Delete, Exact = true }).ClickAsync();

        await Expect(otherRow).ToHaveCountAsync(0);

        async Task<string> SendRequest()
        {
            using var sent = await visitor.PostAsJsonAsync("api/v1/Chatbot/RequestHumanFollowUp", new HumanFollowUpRequestDto { ConversationSummary = "The export fails.", PhoneNumber = "+31612345678" }, cancellationToken);
            return (await sent.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<HumanFollowUpResponseDto>(cancellationToken))!.Code!;
        }
    }

    private ILocator Button(string name) => Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
}
