namespace Bit.Fabric.LandingPage.Client.Components.Pages;

public partial class TermsPage
{
    [AutoInject] private LandingAddresses addresses = default!;

    private static readonly IBitComponentParams[] linkParams = [new BitLinkParams { Underlined = true }];

    /// <summary>A section of the visitor's own settings, which are the app's.</summary>
    private string SettingsUrl(string section) => addresses.InApp(LandingCultures.GetCurrentCultureUrl($"{LandingRoutes.Settings}/{section}"));
}
