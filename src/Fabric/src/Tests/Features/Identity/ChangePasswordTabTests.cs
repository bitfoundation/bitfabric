using Bit.Fabric.Client.Core.Components.Pages.Settings.Account;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The Change password tab asks for the current password, so a user who forgot it needs a way out from there.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ChangePasswordTabTests
{
    [TestMethod]
    public async Task ChangePasswordTab_Should_LinkToForgotPassword_AndBackToTheAccountSection()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(CancellationToken.None);

        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ChangePasswordTab>());

        var link = cut.FindAll("a").SingleOrDefault(a => a.TextContent.Trim() == AppStrings.ForgotPasswordLink);

        Assert.IsNotNull(link, $"The tab must offer the Forgot password link. Markup was:{Environment.NewLine}{cut.Markup}");
        Assert.AreEqual($"{PageUrls.ForgotPassword}?return-url={Uri.EscapeDataString($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}")}",
            link.GetAttribute("href"));
    }
}
