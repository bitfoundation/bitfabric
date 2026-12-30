using Bunit;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Client.Core.Components.Layout.Header;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The account menu's other accounts and the questions it opens: signing out and a locked account's PIN.
/// <para>
/// Rendered in memory on the app's own client services, with the api's controllers faked, so it needs no server and no browser.
/// </para>
/// </summary>
[TestClass]
public class TheAccountMenusDialogsTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task ACancelledSignOut_Should_ForgetThatAllAccountsWereTicked()
    {
        await using var ctx = await SignedInBunitContext.Create(Guid.NewGuid());

        var cut = RenderSignOutQuestion(ctx);

        await cut.InvokeAsync(() => cut.Find("input[type=checkbox]").Click());
        Assert.IsTrue(cut.Find("input[type=checkbox]").HasAttribute("checked"), "The box wasn't ticked, so the rest of this test means nothing.");

        await cut.InvokeAsync(() => Button(cut, AppStrings.Cancel).Click());
        Assert.IsFalse(cut.Instance.IsOpen);

        cut.Render(parameters => parameters.Add(dialog => dialog.IsOpen, true));

        Assert.IsFalse(cut.Find("input[type=checkbox]").HasAttribute("checked"), "The next sign out would end every account on the device.");
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task TooManyWrongPins_Should_BeSaidAndMoveTheFocusToSignIn()
    {
        await using var ctx = await SignedInBunitContext.Create(Guid.NewGuid());

        // The tenth wrong PIN has just removed the account from the device, so nothing is kept of it here.
        var cut = ctx.Render<UnlockAccountModal>(parameters => parameters.Add(modal => modal.UserSession, new() { UserId = Guid.NewGuid(), FullName = "Someone", PinLock = new() }));

        await cut.InvokeAsync(async () =>
        {
            var pinInput = cut.FindComponent<PinInput>().Instance;
            await pinInput.ValueChanged.InvokeAsync("00000000");
            await pinInput.OnFill.InvokeAsync("00000000");
        });

        Assert.Contains(AppStrings.TooManyWrongPins, cut.Markup);
        Assert.Contains(AppStrings.TooManyWrongPins, cut.Find("[role=alert]").TextContent);

        var signIn = cut.FindComponents<BitButton>().First(button => button.Markup.Contains(AppStrings.SignIn, StringComparison.Ordinal));
        var focused = (ElementReference)ctx.JSInterop.Invocations.Last(call => call.Identifier.EndsWith(".focus", StringComparison.Ordinal)).Arguments[0]!;
        Assert.AreEqual(signIn.Instance.RootElement.Id, focused.Id);
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ALockedAccount_Should_SayThatItAsksForItsPin()
    {
        await using var ctx = await SignedInBunitContext.Create(Guid.NewGuid());

        await ctx.Storage.SetItem("user_sessions", $$"""
            [{"userId":"{{Guid.NewGuid()}}","fullName":"Someone","email":"someone@example.com","refreshTokenExpiresOn":"{{DateTimeOffset.UtcNow.AddDays(1):O}}","pinLock":{} }]
            """);

        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AppMenu>());

        await cut.InvokeAsync(() => cut.Find(".app-menu button").Click());

        cut.WaitForAssertion(() =>
        {
            var account = cut.Find(".account-button");
            Assert.Contains("someone@example.com", account.TextContent);
            Assert.IsNotEmpty(account.QuerySelectorAll($"[title='{AppStrings.LockedWithPin}']"));
        });
    }

    private static IRenderedComponent<SignOutConfirmDialog> RenderSignOutQuestion(SignedInBunitContext ctx)
        => ctx.Render<SignOutConfirmDialog>(parameters => parameters.Add(dialog => dialog.IsOpen, true).Add(dialog => dialog.CanSignOutOfAllAccounts, true));

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<SignOutConfirmDialog> cut, string text)
        => cut.FindAll("button").First(button => button.TextContent.Trim() == text);
}
