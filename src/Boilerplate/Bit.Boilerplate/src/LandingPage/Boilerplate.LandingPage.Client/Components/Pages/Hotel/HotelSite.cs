namespace Boilerplate.LandingPage.Client.Components.Pages.Hotel;

public static class HotelSite
{
    public const string Path = "/hotel";

    public const double TripadvisorRating = 4.8;

    public const int TripadvisorReviewCount = 612;

    public const string TripadvisorUrl = "https://www.tripadvisor.com/Search?q=Alder%20%26%20Salt%20Amrum";

    public static LandingSite Info { get; } = new()
    {
        Key = "hotel",
        Path = Path,
        Name = "Alder & Salt",
        AccentColor = "#1F5E66",
        Layout = typeof(HotelLayout),
        NotFound = typeof(HotelNotFound),
        Logo = typeof(HotelLogo),
        Strings = typeof(HotelStrings),
        WebAppUrl = "https://example.com/dashboard",
        Platforms =
        [
            new(LandingPlatform.iOS, LandingPlatformStatus.Live, "https://example.com/ios"),
            new(LandingPlatform.Android, LandingPlatformStatus.Live, "https://example.com/android"),
            new(LandingPlatform.Web, LandingPlatformStatus.Live, "https://example.com/dashboard")
        ],
        Company = new()
        {
            LegalName = "Alder & Salt Hotel GmbH",
            Address = "Strandwai 14, 25946 Norddorf auf Amrum, Germany",
            Email = "stay@alderandsalt.example",
            Phone = "+49 4682 555 0177",
            RegistrationNumber = "HRB 15277 FL",
            VatId = "DE318744526",
            Representative = "Freya Nielsen",
            LegalUpdatedOn = new(2026, 12, 28)
        }
    };
}
