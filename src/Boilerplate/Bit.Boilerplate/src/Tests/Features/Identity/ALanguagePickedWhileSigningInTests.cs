using Bit.BlazorUI;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Client.Core.Components.Pages.Identity;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>A language picked while signing in or up, on the way from a page whose address names another one.</summary>
[TestClass, TestCategory("Localization")]
public class ALanguagePickedWhileSigningInTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    private static readonly string cameFrom = $"/{CultureInfoManager.DefaultCulture.Name}{PageUrls.Settings}";

    private static readonly CultureInfo? picked = CultureInfoManager.InvariantGlobalization ? null
        : CultureInfoManager.SupportedCultures.Select(supported => supported.Culture).FirstOrDefault(culture => culture.Name != CultureInfoManager.DefaultCulture.Name && culture.TwoLetterISOLanguageName != CultureInfoManager.DefaultCulture.TwoLetterISOLanguageName);

    [TestMethod]
    public async Task ThePageTheyReturnTo_Should_OpenInIt()
    {
        if (picked is null)
        {
            Assert.Inconclusive("The app has one language only.");
            return;
        }

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();

        // A new address confirmed with the link it was mailed
        var newEmail = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => client.GetController<IIdentityController>().SendOtp(new() { Email = newEmail }, cameFrom, cancellationToken));
        var confirmation = await server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);

        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = picked;

        await using (var ctx = server.CreateBunitContext())
        {
            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(confirmation.Link!.PathAndQuery);

            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ConfirmPage>());

            await AssertReturned(ctx, cut);
        }

        // A password on the sign-in page
        await using (var ctx = server.CreateBunitContext())
        {
            var cut = RenderSignInPanel(ctx);

            await cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.SignInByPassword).ClickAsync(new());
            cut.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").Change(user.Email);
            cut.Find($"input[placeholder='{AppStrings.PasswordPlaceholder}']").Change(user.Password);
            cut.Find("form").Submit();

            await AssertReturned(ctx, cut);
        }
    }

    /// <summary>The code's step keeps the user on the page, except for the page itself in another language.</summary>
    [TestMethod]
    public async Task TheCodesStep_Should_LetThePageChangeItsLanguage()
    {
        if (picked is null)
        {
            Assert.Inconclusive("The app has one language only.");
            return;
        }

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        await TestAccountUtils.ResetOtpAndLockoutState(server, user.Email, cancellationToken);

        await using var ctx = server.CreateBunitContext();
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo($"/{CultureInfoManager.DefaultCulture.Name}{PageUrls.SignIn}");

        var cut = RenderSignInPanel(ctx);
        cut.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").Change(user.Email);
        await cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.SendMagicLinkButtonText).ClickAsync(new());
        await cut.WaitForAssertionAsync(() => cut.FindComponent<BitOtpInput>(), timeout: TimeSpan.FromSeconds(30));

        await cut.InvokeAsync(() => navigationManager.NavigateTo($"/{picked.Name}{PageUrls.SignIn}"));

        await cut.WaitForAssertionAsync(() => Assert.AreEqual(navigationManager.ToAbsoluteUri($"/{picked.Name}{PageUrls.SignIn}").ToString(), navigationManager.Uri), timeout: TimeSpan.FromSeconds(30));

        // Another page, whatever language its address names, only closes the step.
        await cut.InvokeAsync(() => navigationManager.NavigateTo($"/{CultureInfoManager.DefaultCulture.Name}{PageUrls.Home}"));

        await cut.WaitForAssertionAsync(() => Assert.IsEmpty(cut.FindComponents<BitOtpInput>()), timeout: TimeSpan.FromSeconds(30));
        Assert.AreEqual(navigationManager.ToAbsoluteUri($"/{picked.Name}{PageUrls.SignIn}").ToString(), navigationManager.Uri);
    }

    private static IRenderedComponent<CascadingAuthenticationState> RenderSignInPanel(BunitContext ctx)
    {
        return ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>(panel => panel.Add(p => p.ReturnUrl, cameFrom)));
    }

    private static async Task AssertReturned(BunitContext ctx, IRenderedComponent<CascadingAuthenticationState> cut)
    {
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();

        await cut.WaitForAssertionAsync(() => Assert.AreEqual(navigationManager.ToAbsoluteUri($"/{picked!.Name}{PageUrls.Settings}").ToString(), navigationManager.Uri), timeout: TimeSpan.FromSeconds(30));
    }
}
