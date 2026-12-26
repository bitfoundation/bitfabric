//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A shopper who isn't signed in signs in from a product page and is brought back to it: by the link the sign-in e-mail
/// carries, and by the code typed in the sign-in dialog that writing a review opens, which then lets her write it.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SignInFromProductPageTests : AppPageTest
{
    [TestMethod]
    public async Task SignInFromProductPage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        // The product page's address names a product by its short id, one the store of this address sells. Without a request
        // there is no tenant to filter by.
        int productShortId;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            productShortId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.IgnoreQueryFilters()
                //#if (multitenant == true)
                .Where(product => product.TenantId == TenantConfiguration.FallbackTenantId)
                //#endif
                .Where(product => product.IsPublished)
                .OrderBy(product => product.ShortId)
                .Select(product => product.ShortId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        Assert.AreNotEqual(0, productShortId, "There is no product to open.");
        var productPage = new Uri(server.WebAppAddress, $"{PageUrls.Product}/{productShortId}").ToString();

        // From the sign-in page the account menu's arrow opens, the link in the sign-in e-mail brings her back to the product page, signed in.
        await Page.GotoAsync(productPage, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.Locator("header .app-menu .bit-drm-btn").First.ClickAsync();
        await Page.Locator(".app-menu-callout").GetByRole(AriaRole.Link, new() { Name = AppStrings.OpenSignInPage, Exact = true }).ClickAsync();

        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.RequestMagicLinkAndOtpOnCurrentPanel(Page, email);

        var (confirmUrl, _) = await MagicLinkSignInUtils.ReadConfirmationEmail(server, email, cancellationToken);
        await Page.GotoAsync(confirmUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page).ToHaveURLAsync(new Regex($@"{Regex.Escape(PageUrls.Product)}/{productShortId}(/|\?|$)"));
        await Expect(Page.Locator(".bit-prs.persona").First).ToContainTextAsync(email);

        // Another shopper, in a browser of her own, presses Write a review, signs in with the code in the dialog it opens,
        // and the review she then writes reaches the store.
        await using var shoppersBrowser = await NewBrowserContext(server);
        var shoppersPage = await shoppersBrowser.NewPageAsync();

        await shoppersPage.GotoAsync(productPage, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await shoppersPage.WaitForBlazorInteractive();
        await shoppersPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.ProductWriteReview, Exact = true }).ClickAsync();

        var shoppersEmail = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.RequestMagicLinkAndOtpOnCurrentPanel(shoppersPage, shoppersEmail);

        var (_, code) = await MagicLinkSignInUtils.ReadConfirmationEmail(server, shoppersEmail, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(shoppersPage, code);

        await shoppersPage.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.ProductReviewQuestion, Exact = true }).FillAsync("Lovely, and it looks better every week.");
        await shoppersPage.Locator(".reviews-main .rate-stars").GetByRole(AriaRole.Radio).Nth(3).ClickAsync();
        await shoppersPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.Send, Exact = true }).ClickAsync();

        await Expect(shoppersPage.GetByText(AppStrings.ProductReviewAwaitsApproval)).ToBeVisibleAsync();
    }
}
