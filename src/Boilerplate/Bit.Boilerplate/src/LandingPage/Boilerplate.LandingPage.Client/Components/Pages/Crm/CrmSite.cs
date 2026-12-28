namespace Boilerplate.LandingPage.Client.Components.Pages.Crm;

public static class CrmSite
{
    public const string Path = "/crm";

    public const string TrialUrl = "https://example.com/sign-up";

    public const string SalesEmail = "sales@brightlane.example";

    public static LandingSite Info { get; } = new()
    {
        Key = "crm",
        Path = Path,
        Name = "Brightlane",
        AccentColor = "#C8371D",
        Layout = typeof(CrmLayout),
        NotFound = typeof(CrmNotFound),
        Logo = typeof(CrmLogo),
        Strings = typeof(CrmStrings),
        WebAppUrl = "https://example.com/dashboard",
        Platforms =
        [
            new(LandingPlatform.Web, LandingPlatformStatus.Live, "https://example.com/dashboard"),
            new(LandingPlatform.Windows, LandingPlatformStatus.Live, "https://example.com/windows"),
            new(LandingPlatform.Linux, LandingPlatformStatus.Live, "https://example.com/linux"),
            new(LandingPlatform.macOS, LandingPlatformStatus.Live, "https://example.com/macos"),
            new(LandingPlatform.iOS, LandingPlatformStatus.Live, "https://example.com/ios"),
            new(LandingPlatform.Android, LandingPlatformStatus.Live, "https://example.com/android")
        ],
        Company = new()
        {
            LegalName = "Brightlane Software Limited",
            Address = "14 Hanover Quay, Dublin 2, D02 VY60, Ireland",
            Email = "hello@brightlane.example",
            Phone = "+353 1 555 0187",
            RegistrationNumber = "CRO 712345",
            VatId = "IE3712345LH",
            Representative = "Aoife Brennan",
            LegalUpdatedOn = new(2026, 12, 28)
        }
    };
}
