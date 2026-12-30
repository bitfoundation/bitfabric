//+:cnd:noEmit
using Bit.BlazorUI;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Pages.Identity;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Client.Core.Components.Pages.Identity.SignUp;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The pages of signing up and signing in say what happens: a mailed link's page is busy from its first paint, the confirm
/// page tells whoever has an account already what their message is, the address typed goes along to the sign-in page, and a
/// password that is too short is answered plainly.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class TheSignInPagesSayWhatHappensTests
{
    private readonly IIdentityController identityController = A.Fake<IIdentityController>();

    [TestMethod]
    [DataRow($"{PageUrls.SignIn}?email=sara@example.com&otp=the-links-long-token", nameof(AppStrings.SendMagicLinkButtonText))]
    [DataRow($"{PageUrls.Confirm}?email=sara@example.com&emailToken=the-links-long-token", nameof(AppStrings.EmailTokenConfirmButtonText))]
    [DataRow($"{PageUrls.Confirm}?phoneNumber=%2B14155552671&phoneToken=123456", nameof(AppStrings.PhoneTokenConfirmButtonText))]
    public async Task AMailedLinksPage_Should_BeBusyUntilTheAppRuns(string link, string button)
    {
        await using var ctx = CreateContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var page = Open(ctx, link);

        var submit = page.FindComponents<BitButton>().Single(component => component.Instance.ButtonType is BitButtonType.Submit);
        Assert.IsTrue(submit.Instance.Loading, $"'{AppStrings.ResourceManager.GetString(button)}' waits to be pressed, as if the link hadn't worked.");
        A.CallTo(() => identityController.SignIn(A<SignInRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();
        A.CallTo(() => identityController.ConfirmEmail(A<ConfirmEmailRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();
        A.CallTo(() => identityController.ConfirmPhone(A<ConfirmPhoneRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [TestMethod]
    [DataRow($"{PageUrls.Confirm}?email=sara@example.com", nameof(AppStrings.ConfirmEmailHaveAccount))]
    [DataRow($"{PageUrls.Confirm}?phoneNumber=%2B14155552671", nameof(AppStrings.ConfirmPhoneHaveAccount))]
    public async Task TheConfirmPage_Should_SayWhatAMessageWithoutACodeMeans(string address, string text)
    {
        await using var ctx = CreateContext();

        Assert.Contains(AppStrings.ResourceManager.GetString(text)!, Open(ctx, address).Find("section").TextContent);
    }

    [TestMethod]
    [DataRow(PageUrls.SignUp, "sara@example.com", null)]
    [DataRow($"{PageUrls.Confirm}?email=sara@example.com", null, null)]
    [DataRow($"{PageUrls.Confirm}?phoneNumber=%2B14155552671", null, "415")]
    public async Task ThePagesLinkToSignIn_Should_CarryTheAddress(string address, string? typed, string? phone)
    {
        await using var ctx = CreateContext();
        var page = Open(ctx, address);
        if (typed is not null)
        {
            await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = typed });
        }

        var signIn = Open(ctx, page.FindComponents<BitLink>().Select(link => link.Instance.Href!).Single(href => new Uri(href).AbsolutePath == PageUrls.SignIn));

        Assert.AreEqual(phone is null ? "Email" : "Phone", signIn.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        Assert.Contains(input => phone is null ? input.GetAttribute("value") == "sara@example.com" : input.GetAttribute("value")?.Contains(phone) is true, signIn.FindAll("input"));
    }

    [TestMethod]
    public async Task AShortPassword_Should_BeAnsweredPlainly()
    {
        await using var ctx = CreateContext();
        //#if (captcha == "reCaptcha")
        ctx.JSInterop.Setup<string>("grecaptcha.getResponse").SetResult("solved");
        //#endif
        var page = Open(ctx, PageUrls.SignUp);

        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });
        await page.Find("input[type='password']").ChangeAsync(new() { Value = "abc12" });
        await page.Find("form").SubmitAsync();

        Assert.Contains("Password must be at least 8 characters.", page.FindAll(".validation-message").Select(message => message.TextContent.Trim()));
    }

    private static IRenderedComponent<CascadingAuthenticationState> Open(BunitContext ctx, string address)
    {
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);

        return ctx.Render<CascadingAuthenticationState>(parameters =>
        {
            switch (new Uri(new Uri("https://app"), address).AbsolutePath)
            {
                case PageUrls.SignIn: parameters.AddChildContent<SignInPanel>(); break;
                case PageUrls.SignUp: parameters.AddChildContent<SignUpPage>(); break;
                default: parameters.AddChildContent<ConfirmPage>(); break;
            }
        });
    }

    private BunitContext CreateContext()
    {
        A.CallTo(() => identityController.GetSupportedExternalAuthSchemes(A<CancellationToken>._)).Returns(Array.Empty<string>());

        var ctx = AppFeaturesPanelTests.CreateContext(configuration => configuration["FeatureSwitches:SignUp"] = "true", services => services.AddSingleton(identityController));
        ctx.RenderTree.Add<AppBitParams>(); // The code box's six digits

        return ctx;
    }
}
