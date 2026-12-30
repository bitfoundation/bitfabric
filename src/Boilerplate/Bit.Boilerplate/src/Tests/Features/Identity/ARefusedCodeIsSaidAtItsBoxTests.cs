using Bunit;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Pages.Identity;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A code the server refuses leaves its box empty for the next one, with the reason under it, wherever a code is asked for.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class ARefusedCodeIsSaidAtItsBoxTests
{
    private const string Email = "sara@example.com";

    private static readonly LocalizedString InvalidUserCredentials = new(nameof(AppStrings.InvalidUserCredentials), AppStrings.InvalidUserCredentials);
    private static readonly LocalizedString InvalidToken = new(nameof(AppStrings.InvalidToken), AppStrings.InvalidToken);
    private static readonly LocalizedString ExpiredToken = new(nameof(AppStrings.ExpiredToken), AppStrings.ExpiredToken);

    private readonly IIdentityController identityController = A.Fake<IIdentityController>();

    /// <summary>The server answers a wrong code like a wrong password, which nobody typed here.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SigningIn_Should_SayTheCodeIsWrong(bool atTheSecondStep)
    {
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._))
            .ReturnsLazily((SignInRequestDto request, CancellationToken _) => atTheSecondStep && request.TwoFactorCode is null
                ? new SignInResponseDto { RequiresTwoFactor = true }
                : throw new UnauthorizedException(InvalidUserCredentials));

        await using var ctx = CreateContext();
        var page = await OpenTheCodeBox(ctx);

        await BitOtpInputUtils.FillOtpInputs(page, "123456");

        if (atTheSecondStep)
        {
            Assert.HasCount(1, page.FindComponents<TfaPanel>());
            await BitOtpInputUtils.FillOtpInputs(page, "654321");
        }

        AssertRefused(page, AppStrings.InvalidToken);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ContinuingWithoutACode_Should_AskForIt(bool atTheSecondStep)
    {
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._)).Returns(new SignInResponseDto { RequiresTwoFactor = true });

        await using var ctx = CreateContext();
        var page = await OpenTheCodeBox(ctx);
        if (atTheSecondStep) await BitOtpInputUtils.FillOtpInputs(page, "123456");

        await page.Find("form").SubmitAsync();

        AssertRefused(page, string.Format(AppStrings.RequiredAttribute_ValidationError, AppStrings.Code));
    }

    [TestMethod]
    public async Task ARecoveryCode_Should_LeaveItsFieldToo()
    {
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._))
            .ReturnsLazily((SignInRequestDto request, CancellationToken _) => request.TwoFactorCode is null
                ? new SignInResponseDto { RequiresTwoFactor = true }
                : throw new UnauthorizedException(InvalidUserCredentials));

        await using var ctx = CreateContext();
        var page = await OpenTheCodeBox(ctx);
        await BitOtpInputUtils.FillOtpInputs(page, "123456");

        await page.Find(RecoveryCodeField).InputAsync(new() { Value = "ABCDE-FGHIJ" });
        await page.Find("form").SubmitAsync();

        AssertRefused(page, AppStrings.InvalidToken);
        Assert.IsTrue(string.IsNullOrEmpty(page.Find(RecoveryCodeField).GetAttribute("value")));
    }

    [TestMethod]
    public async Task ACode_Should_StayTypedAfterALostConnection_UntilANewOneIsSent()
    {
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._)).Throws(() => new TransientException());

        await using var ctx = CreateContext();
        var page = await OpenTheCodeBox(ctx);

        await BitOtpInputUtils.FillOtpInputs(page, "123456");
        Assert.AreEqual("123456", TypedCode(page));

        await page.FindAll("a, button").Single(element => element.TextContent.Trim() == AppStrings.Resend).ClickAsync(new());
        Assert.AreEqual("", TypedCode(page));
    }

    [TestMethod]
    public async Task ConfirmingAnEmail_Should_SayWhyTheCodeDidNotWork()
    {
        A.CallTo(() => identityController.ConfirmEmail(A<ConfirmEmailRequestDto>._, A<CancellationToken>._)).Throws(() => new BadRequestException(ExpiredToken));

        await using var ctx = CreateContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.Confirm}?email={Email}");
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ConfirmPage>());

        await BitOtpInputUtils.FillOtpInputs(page, "123456");

        AssertRefused(page, AppStrings.ExpiredToken);
    }

    /// <summary>The mailed code has passed by the time the second one is asked for, so only a refusal of the mailed one leads back to it.</summary>
    [TestMethod]
    public async Task ResettingThePassword_Should_AskAgainForTheCodeThatWasRefused()
    {
        var refusals = new Queue<BadRequestException>([new(new LocalizedString(nameof(AppStrings.ResetPasswordTwoFactorCodeRequired), AppStrings.ResetPasswordTwoFactorCodeRequired)), new(InvalidToken), new(ExpiredToken)]);
        A.CallTo(() => identityController.ResetPassword(A<ResetPasswordRequestDto>._, A<CancellationToken>._)).Throws(refusals.Dequeue);

        await using var ctx = CreateContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.ResetPassword}?email={Email}");
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ResetPasswordPage>());

        await BitOtpInputUtils.FillOtpInputs(page, "123456");
        await page.Find($"input[placeholder='{AppStrings.PasswordPlaceholder}']").ChangeAsync(new() { Value = "P@ssw0rdP@ssw0rd" });
        await page.Find($"input[placeholder='{AppStrings.ConfirmPassword}']").ChangeAsync(new() { Value = "P@ssw0rdP@ssw0rd" });
        await page.Find("form").SubmitAsync();

        var secondCode = "input[autocomplete='one-time-code']";
        await page.Find(secondCode).ChangeAsync(new() { Value = "654321" });
        await page.Find("form").SubmitAsync();

        Assert.AreEqual(AppStrings.InvalidToken, ShownReason(page));
        Assert.IsTrue(string.IsNullOrEmpty(page.Find(secondCode).GetAttribute("value")));

        await page.Find(secondCode).ChangeAsync(new() { Value = "654321" });
        await page.Find("form").SubmitAsync();

        AssertRefused(page, AppStrings.ExpiredToken);
    }

    private static string RecoveryCodeField => $"input[placeholder='{AppStrings.TwoFactorRecoveryCode}']";

    private static async Task<IRenderedComponent<CascadingAuthenticationState>> OpenTheCodeBox(BunitContext ctx)
    {
        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = Email });
        await page.Find("form").SubmitAsync();

        return page;
    }

    private static string TypedCode(IRenderedComponent<CascadingAuthenticationState> page) => string.Concat(page.FindAll(".bit-otp-inp").Select(box => box.GetAttribute("value")));

    private static string ShownReason(IRenderedComponent<CascadingAuthenticationState> page) => string.Concat(page.FindAll(".validation-message").Select(message => message.TextContent));

    private static void AssertRefused(IRenderedComponent<CascadingAuthenticationState> page, string reason)
    {
        Assert.AreEqual(reason, ShownReason(page));
        Assert.AreEqual("", TypedCode(page));
    }

    private BunitContext CreateContext()
    {
        A.CallTo(() => identityController.GetSupportedExternalAuthSchemes(A<CancellationToken>._)).Returns(Array.Empty<string>());

        var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(identityController));
        ctx.RenderTree.Add<AppBitParams>(); // The code box's six digits

        return ctx;
    }
}
