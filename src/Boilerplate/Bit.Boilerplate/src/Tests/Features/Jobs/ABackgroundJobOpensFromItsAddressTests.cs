using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;
using Hangfire;

namespace Boilerplate.Tests.Features.Jobs;

/// <summary>The open background job is in the page's address: a link and a reload open it, and Back closes it.</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ABackgroundJobOpensFromItsAddressTests : AppPageTest
{
    [TestMethod]
    public async Task ABackgroundJobOpensFromItsAddress()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);

        var jobId = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>()
            .Schedule<EmailServiceJobsRunner>(runner => runner.SendEmailJob("maya@example.com", "Maya", "Your sign-in code", "Your code is 482910", null!, default), TimeSpan.FromDays(1));
        var address = AuditText.ItemUrl(new AuditEntryDto { Action = AuditAction.Viewed, ItemType = AuditItemType.BackgroundJob, ItemId = jobId })!;

        // A mailed code gives the step-up too, so the page asks for none.
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);

        var opened = Page.GetByRole(AriaRole.Dialog).Filter(new() { HasText = $"#{jobId}" });

        await Page.GotoAsync(new Uri(server.WebAppAddress, address).ToString());
        await Expect(opened).ToBeVisibleAsync();

        await opened.GetByRole(AriaRole.Button, new() { Name = AppStrings.Close, Exact = true }).ClickAsync();
        await Expect(opened).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.BackgroundJobs}$"));

        await Page.Locator(".tile").Filter(new() { HasText = AppStrings.BackgroundJobsStateScheduled }).ClickAsync();
        await Page.GetByRole(AriaRole.Rowheader).Filter(new() { HasText = $"#{jobId}" }).ClickAsync();
        await Expect(opened).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(address)}$"));

        await Page.GoBackAsync();
        await Expect(opened).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.BackgroundJobs}$"));
    }
}
