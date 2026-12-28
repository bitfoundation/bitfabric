namespace Boilerplate.LandingPage.Client.Components.Pages.Accounting;

public static class AccountingSite
{
    public const string Path = "/accounting";

    public const string SignUpUrl = "https://example.com/sign-up";

    public static LandingSite Info { get; } = new()
    {
        Key = "accounting",
        Path = Path,
        Name = "Sumwise",
        AccentColor = "#21468A",
        Layout = typeof(AccountingLayout),
        NotFound = typeof(AccountingNotFound),
        Logo = typeof(AccountingLogo),
        Strings = typeof(AccountingStrings),
        WebAppUrl = "https://example.com/dashboard",
        Platforms =
        [
            new(LandingPlatform.iOS, LandingPlatformStatus.Live, "https://example.com/ios"),
            new(LandingPlatform.Android, LandingPlatformStatus.Live, "https://example.com/android"),
            new(LandingPlatform.Windows, LandingPlatformStatus.Live, "https://example.com/windows"),
            new(LandingPlatform.Linux, LandingPlatformStatus.Live, "https://example.com/linux"),
            new(LandingPlatform.Web, LandingPlatformStatus.Live, "https://example.com/dashboard")
        ],
        Company = new()
        {
            LegalName = "Sumwise GmbH",
            Address = "Margaretenstraße 70, 1050 Vienna, Austria",
            Email = "hello@sumwise.example",
            Phone = "+43 1 555 0193",
            RegistrationNumber = "FN 512384 k",
            VatId = "ATU71234567",
            Representative = "Clara Weninger",
            LegalUpdatedOn = new(2026, 12, 28)
        }
    };
}
