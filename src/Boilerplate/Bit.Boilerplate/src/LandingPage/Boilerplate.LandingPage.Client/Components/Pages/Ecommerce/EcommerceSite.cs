namespace Boilerplate.LandingPage.Client.Components.Pages.Ecommerce;

public static class EcommerceSite
{
    public const string Path = "/ecommerce";

    public static LandingSite Info { get; } = new()
    {
        Key = "ecommerce",
        Path = Path,
        Name = "Fernhouse",
        AccentColor = "#1E6B47",
        Layout = typeof(EcommerceLayout),
        NotFound = typeof(EcommerceNotFound),
        Logo = typeof(EcommerceLogo),
        Strings = typeof(EcommerceStrings),
        WebAppUrl = "https://example.com/dashboard",
        Platforms =
        [
            new(LandingPlatform.iOS, LandingPlatformStatus.Live, "https://example.com/ios"),
            new(LandingPlatform.Android, LandingPlatformStatus.Live, "https://example.com/android"),
            new(LandingPlatform.Web, LandingPlatformStatus.Live, "https://example.com/dashboard")
        ],
        Company = new()
        {
            LegalName = "Fernhouse Living B.V.",
            Address = "Keizersgracht 221, 1016 DV Amsterdam, Netherlands",
            Email = "hello@fernhouse.example",
            Phone = "+31 20 555 0142",
            RegistrationNumber = "KvK 81234567",
            VatId = "NL862345671B01",
            Representative = "Noor van Dijk",
            LegalUpdatedOn = new(2026, 12, 28)
        }
    };
}
