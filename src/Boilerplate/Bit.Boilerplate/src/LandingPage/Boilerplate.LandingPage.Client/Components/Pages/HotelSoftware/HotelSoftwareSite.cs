namespace Boilerplate.LandingPage.Client.Components.Pages.HotelSoftware;

public static class HotelSoftwareSite
{
    public const string Path = "/hotel-software";

    public const string TrialUrl = "https://example.com/sign-up";

    public const string SalesEmail = "sales@lodgeboard.example";

    public const string PressEmail = "press@lodgeboard.example";

    public const string ReviewsUrl = "https://www.trustpilot.com/review/lodgeboard.example";

    public static LandingSite Info { get; } = new()
    {
        Key = "hotel-software",
        Path = Path,
        Name = "Lodgeboard",
        AccentColor = "#2F3439",
        Layout = typeof(HotelSoftwareLayout),
        NotFound = typeof(HotelSoftwareNotFound),
        Logo = typeof(HotelSoftwareLogo),
        Strings = typeof(HotelSoftwareStrings),
        WebAppUrl = "https://example.com/dashboard",
        Platforms =
        [
            new(LandingPlatform.Web, LandingPlatformStatus.Live, "https://example.com/dashboard"),
            new(LandingPlatform.Windows, LandingPlatformStatus.Live, "https://example.com/windows"),
            new(LandingPlatform.Linux, LandingPlatformStatus.Live, "https://example.com/linux"),
            new(LandingPlatform.iOS, LandingPlatformStatus.Live, "https://example.com/ios")
        ],
        Company = new()
        {
            LegalName = "Lodgeboard, Lda",
            Address = "Rua de Ceuta 118, 4050-190 Porto, Portugal",
            Email = "hello@lodgeboard.example",
            Phone = "+351 22 555 0142",
            RegistrationNumber = "NIPC 516234987",
            VatId = "PT516234987",
            Representative = "Teresa Lobo",
            LegalUpdatedOn = new(2026, 12, 28)
        }
    };
}
