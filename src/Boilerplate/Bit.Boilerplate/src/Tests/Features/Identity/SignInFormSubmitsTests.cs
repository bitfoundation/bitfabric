using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>Enter in the sign-in form does what its main button does, once, however many times it is pressed while the server answers.</summary>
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

    private BunitContext CreateContext(bool signUp)
    {
        A.CallTo(() => identityController.GetSupportedExternalAuthSchemes(A<CancellationToken>._)).Returns(Array.Empty<string>());

        var ctx = AppFeaturesPanelTests.CreateContext(configuration => configuration["FeatureSwitches:SignUp"] = signUp.ToString(), services => services.AddSingleton(identityController).AddSingleton(webAuthnService));
        ctx.RenderTree.Add<AppBitParams>(); // The code box's six digits

        return ctx;
    }
}
