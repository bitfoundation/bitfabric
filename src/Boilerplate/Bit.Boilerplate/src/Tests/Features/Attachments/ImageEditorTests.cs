using System.Text.RegularExpressions;

namespace Boilerplate.Tests.Features.Attachments;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ImageEditorTests : AppPageTest
{
    /// <summary>
    /// A user crops and rotates her new profile picture in the editor, and the one saved is the edited one. In WebAssembly
    /// the editor's assemblies are loaded only when it opens, so opening it there proves they load and the services it
    /// injects are registered.
    /// </summary>
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task ImageEditor(string blazorMode)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = blazorMode)
            .Start(TestContext.CancellationToken);

        await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);

        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");

        var fileChooser = await Page.RunAndWaitForFileChooserAsync(async () =>
            await Page.GetByText(AppStrings.UploadNewImage, new() { Exact = true }).ClickAsync());

        await fileChooser.SetFilesAsync(new FilePayload
        {
            Name = "profile.png",
            MimeType = "image/png",
            Buffer = Convert.FromBase64String(ProfileImagePngBase64)
        });

        var imageEditor = Page.Locator(".image-editor");
        var save = imageEditor.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true });
        await Expect(save).ToBeEnabledAsync();

        foreach (var label in (string[])[AppStrings.Crop, AppStrings.RotateLeft, AppStrings.RotateRight, AppStrings.Undo, AppStrings.Redo])
        {
            await Expect(imageEditor.GetByRole(AriaRole.Button, new() { Name = label, Exact = true })).ToHaveCountAsync(1);
        }

        await imageEditor.GetByRole(AriaRole.Button, new() { Name = AppStrings.RotateRight, Exact = true }).ClickAsync();
        await Expect(imageEditor.GetByRole(AriaRole.Button, new() { Name = AppStrings.Undo, Exact = true })).ToBeEnabledAsync();

        await save.ClickAsync();

        // Watched from the page rather than the network: in Blazor Server the upload is the server's own request.
        await Expect(imageEditor).ToBeHiddenAsync();
        await Expect(Page.Locator("header .persona img").First).ToHaveAttributeAsync("src", new Regex("/api/v1/Attachment/GetAttachment/.+/UserProfileImageSmall", RegexOptions.IgnoreCase));
    }

    /// <summary>A 320 x 320 PNG: at least the 256 x 256 the small profile image needs.</summary>
    private const string ProfileImagePngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAUAAAAFACAIAAABC8jL9AAACtklEQVR42u3TQQkAAAgEwYtjRCMayw7+hIFJsLCpHuCpSAAGBgwMGBgMDBgYMDBgYDAwYGDAwGBgwMCAgQEDg4EBAwMGBgwMBgYMDBgYDAwYGDAwYGAwMGBgwMCAgcHAgIEBA4OBAQMDBgYMDAYGDAwYGAysAhgYMDBgYDAwYGDAwICBwcCAgQEDg4EBAwMGBgwMBgYMDBgYMDAYGDAwYGAwMGBgwMCAgcHAgIEBAwMGBgMDBgYMDAYGDAwYGDAwGBgwMGBgMDBgYMDAgIHBwICBAQMDBgYDAwYGDAwGBgwMGBgwMBgYMDBgYMDAYGDAwICBwcCAgQEDAwYGAwMGBgwMGBgMDBgYMDAYGDAwYGDAwGBgwMCAgcHAgIEBAwMGBgMDBgYMDBgYDAwYGDAwGBgwMGBgwMBgYMDAgIEBA4OBAQMDBgYDAwYGDAwYGAwMGBgwMBhYBTAwYGDAwGBgwMCAgQEDg4EBAwMGBgMDBgYMDBgYDAwYGDAwYGAwMGBgwMBgYMDAgIEBA4OBAQMDBgYMDAYGDAwYGAwMGBgwMGBgMDBgYMDAYGDAwICBAQODgQEDAwYGDAwGBgwMGBgMDBgYMDBgYDAwYGDAwICBwcCAgQEDg4EBAwMGBgwMBgYMDBgYMDAYGDAwYGAwMGBgwMCAgcHAgIEBA4OBAQMDBgYMDAYGDAwYGDAwGBgwMGBgMDBgYMDAgIHBwICBAQMDBgYDAwYGDAwGBgwMGBgwMBgYMDBgYDCwBGBgwMCAgcHAgIEBAwMGBgMDBgYMDAYGDAwYGDAwGBgwMGBgwMBgYMDAgIHBwICBAQMDBgYDAwYGDAwYGAwMGBgwMBgYMDBgYMDAYGDAwICBwcAqgIEBAwMGBgMDBgYMDBgYDAwYGDAwGBgwMGBgwMBgYMDAgIEBA4OBAQMDNwsofaDvEBH6IQAAAABJRU5ErkJggg==";
}
