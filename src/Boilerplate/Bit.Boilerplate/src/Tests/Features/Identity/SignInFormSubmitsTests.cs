//+:cnd:noEmit
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Pages.Identity.Components;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Client.Core.Components.Pages.Identity.SignUp;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Enter in the sign-in form does what its main button does, once, however many times it is pressed while the server
/// answers. When a step fails, the form comes back with what was typed in it.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class SignInFormSubmitsTests
{
    private readonly IIdentityController identityController = A.Fake<IIdentityController>();
    private readonly IWebAuthnService webAuthnService = A.Fake<IWebAuthnService>();

    [TestMethod]
    public async Task Enter_Should_SendTheCodeAndTheTypedCodeOnce()
    {
        List<string?> typedCodes = [];
        TaskCompletionSource sending = new();
        TaskCompletionSource<SignInResponseDto> signingIn = new();
        A.CallTo(() => identityController.SendOtp(A<IdentityRequestDto>._, A<string?>._, A<CancellationToken>._)).Returns(sending.Task);
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._))
            .Invokes((SignInRequestDto request, CancellationToken _) => typedCodes.Add(request.Otp)).Returns(signingIn.Task);

        await using var ctx = CreateContext(signUp: true);
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });
        Task[] enters = [page.Find("form").SubmitAsync(), page.Find("form").SubmitAsync()];
        sending.SetResult();
        await Task.WhenAll(enters);

        A.CallTo(() => identityController.SendOtp(A<IdentityRequestDto>.That.Matches(request => request.Email == "sara@example.com"), A<string?>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();

        // The last digit signs in, and Enter follows it.
        var codeBox = page.FindComponent<OtpPanel>().Instance;
        codeBox.Model.Otp = "123456";
        enters = [page.InvokeAsync(() => codeBox.OnSignIn.InvokeAsync(codeBox.Model.Otp)), page.Find("form").SubmitAsync()];
        signingIn.SetResult(new() { RequiresTwoFactor = true });
        await Task.WhenAll(enters);

        Assert.AreSequenceEqual(["123456"], typedCodes);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ARefusedPasskey_Should_LeaveTheFirstForm_ForAnotherWayIn(bool refusedAtTheTwoFactorCode)
    {
        A.CallTo(() => webAuthnService.IsWebAuthnAvailable()).Returns(true);
        A.CallTo(() => webAuthnService.GetWebAuthnConfiguredUserIds()).Returns([Guid.NewGuid()]);

        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._)).Returns(new SignInResponseDto { RequiresTwoFactor = true });
        A.CallTo(() => identityController.VerifyWebAuthAndSignIn(A<VerifyWebAuthnAndSignInRequestDto>._, A<CancellationToken>._))
            .ReturnsLazily((VerifyWebAuthnAndSignInRequestDto request, CancellationToken _) => refusedAtTheTwoFactorCode is false ? throw new UnknownException()
                : request.TfaCode is null ? new SignInResponseDto { RequiresTwoFactor = true }
                : throw new BadRequestException());

        await using var ctx = CreateContext(signUp: true);
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

        await page.WaitForElement(".bit-icon--Fingerprint").Closest("button")!.ClickAsync(new());

        if (refusedAtTheTwoFactorCode)
        {
            var codeBox = page.FindComponent<TfaPanel>().Instance;
            codeBox.Model.TwoFactorCode = "123456";
            await page.InvokeAsync(() => codeBox.OnTokenProvided.InvokeAsync(codeBox.Model.TwoFactorCode));
        }

        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });
        await page.FindAll("a, button, span").Last(element => element.TextContent.Trim() == AppStrings.SignInByPassword).ClickAsync(new());
        await page.Find("input[type='password']").ChangeAsync(new() { Value = "a-password" });
        await page.Find("form").SubmitAsync();

        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>.That.Matches(request => request.Password == "a-password"), A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TheTerms_Should_StandWhereAnAccountCanBeMade(bool signUp)
    {
        await using var ctx = CreateContext(signUp);
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

        Assert.HasCount(signUp ? 1 : 0, page.FindAll($"a[href='{PageUrls.Terms}']"));
    }

    /// <summary>The mailed link opens a page of its own, on which she picks nothing.</summary>
    [TestMethod]
    public async Task TheMailedLink_Should_FollowTheRememberMeOfTheFormThatAskedForIt()
    {
        List<bool> remembered = [];
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._))
            .Invokes((SignInRequestDto request, CancellationToken _) => remembered.Add(request.RememberMe)).Returns(new SignInResponseDto { RequiresTwoFactor = true });

        await using var ctx = CreateContext(signUp: true);
        await SubmitEmail(ctx, rememberMe: false);
        await ctx.DisposeComponentsAsync();

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.SignIn}?email=sara@example.com&otp=the-links-long-token");
        ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

        Assert.AreSequenceEqual([false], remembered);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AnotherAddress_Should_BeAStepBackFromACode(bool atTheTwoFactorCode)
    {
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._)).Returns(new SignInResponseDto { RequiresTwoFactor = true });

        await using var ctx = CreateContext(signUp: true);
        var page = await SubmitEmail(ctx);

        if (atTheTwoFactorCode)
        {
            await TypeCode(page);
            Assert.HasCount(1, page.FindComponents<TfaPanel>());
        }

        await page.FindAll("a, button").Single(element => element.TextContent.Trim() == AppStrings.UseAnotherEmailOrPhone).ClickAsync(new());

        AssertFormHolds(page, "sara@example.com");
    }

    /// <summary>The second step sends the first step's code again, which lasts two minutes.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ACodeThatRanOutAtTheSecondStep_Should_ReturnToTheForm(bool whileAskingForTheSecondCode)
    {
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._))
            .ReturnsLazily((SignInRequestDto request, CancellationToken _) => request.TwoFactorCode is null ? new SignInResponseDto { RequiresTwoFactor = true } : throw new BadRequestException(nameof(AppStrings.ExpiredToken)));
        A.CallTo(() => identityController.SendTwoFactorToken(A<SignInRequestDto>._, A<CancellationToken>._)).Throws(() => new BadRequestException(nameof(AppStrings.ExpiredToken)));

        await using var ctx = CreateContext(signUp: true);
        var page = await SubmitEmail(ctx);
        await TypeCode(page);

        var secondStep = page.FindComponent<TfaPanel>().Instance;
        secondStep.Model.TwoFactorCode = "654321";
        await page.InvokeAsync(() => whileAskingForTheSecondCode ? secondStep.OnSendTfaToken.InvokeAsync() : secondStep.OnTokenProvided.InvokeAsync());

        AssertFormHolds(page, "sara@example.com");
    }

    /// <summary>Only the app's own refusal, which says how long to wait, means a code is on its way.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TheCodeBox_Should_OpenOnlyWhenACodeWasSent(bool aCodeWasSentBefore)
    {
        TooManyRequestsException refusal = new("Too many requests");
        if (aCodeWasSentBefore)
        {
            refusal.Data["TryAgainIn"] = TimeSpan.FromMinutes(1);
        }
        A.CallTo(() => identityController.SendOtp(A<IdentityRequestDto>._, A<string?>._, A<CancellationToken>._)).Throws(refusal);

        await using var ctx = CreateContext(signUp: true);
        var page = await SubmitEmail(ctx);

        Assert.HasCount(aCodeWasSentBefore ? 1 : 0, page.FindComponents<OtpPanel>());
    }

    [TestMethod]
    public async Task AProvidersError_Should_LeaveTheFormAsItIs()
    {
        await using var ctx = CreateContext(signUp: true);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.SignIn}?return-url={PageUrls.Settings}");
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());
        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });

        var oneTap = page.FindComponent<OneTapSignInButton>();
        await page.InvokeAsync(() => oneTap.Instance.OnSignInPage.InvokeAsync($"{PageUrls.SignIn}?error={nameof(AppStrings.BadRequestException)}"));

        AssertFormHolds(page, "sara@example.com");
        Assert.AreEqual(PageUrls.Settings, oneTap.Instance.ReturnUrl);
    }

    /// <summary>A sign-up the server was too busy for made no account, so there is no code to confirm it with.</summary>
    [TestMethod]
    public async Task ASignUpThatWasNotTaken_Should_StayOnItsPage()
    {
        A.CallTo(() => identityController.SignUp(A<SignUpRequestDto>._, A<CancellationToken>._)).Throws(() => new TooManyRequestsException("Too many requests"));

        await using var ctx = CreateContext(signUp: true);
        //#if (captcha == "reCaptcha")
        ctx.JSInterop.Setup<string>("grecaptcha.getResponse").SetResult("solved");
        //#endif
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo(PageUrls.SignUp);
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignUpPage>());

        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });
        await page.Find("input[type='password']").ChangeAsync(new() { Value = "P@ssw0rdP@ssw0rd" });
        await page.Find("form").SubmitAsync();

        A.CallTo(() => identityController.SignUp(A<SignUpRequestDto>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.AreEqual(PageUrls.SignUp, new Uri(navigationManager.Uri).AbsolutePath);
    }

    private static async Task<IRenderedComponent<CascadingAuthenticationState>> SubmitEmail(BunitContext ctx, bool rememberMe = true)
    {
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

        if (rememberMe is false)
        {
            await page.Find("input[type='checkbox']").ClickAsync(new());
        }

        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });
        await page.Find("form").SubmitAsync();

        return page;
    }

    private static async Task TypeCode(IRenderedComponent<CascadingAuthenticationState> page)
    {
        var codeBox = page.FindComponent<OtpPanel>().Instance;
        codeBox.Model.Otp = "123456";
        await page.InvokeAsync(() => codeBox.OnSignIn.InvokeAsync(codeBox.Model.Otp));
    }

    private static void AssertFormHolds(IRenderedComponent<CascadingAuthenticationState> page, string email)
    {
        Assert.AreEqual(email, page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").GetAttribute("value"));
    }

    private BunitContext CreateContext(bool signUp)
    {
        A.CallTo(() => identityController.GetSupportedExternalAuthSchemes(A<CancellationToken>._)).Returns(Array.Empty<string>());

        var ctx = AppFeaturesPanelTests.CreateContext(configuration => configuration["FeatureSwitches:SignUp"] = signUp.ToString(), services => services.AddSingleton(identityController).AddSingleton(webAuthnService));
        ctx.RenderTree.Add<AppBitParams>(); // The code box's six digits

        return ctx;
    }
}
