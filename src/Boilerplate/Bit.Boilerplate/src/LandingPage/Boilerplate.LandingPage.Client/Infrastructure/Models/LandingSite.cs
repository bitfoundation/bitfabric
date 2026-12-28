namespace Boilerplate.LandingPage.Client.Infrastructure.Models;

public enum LandingPlatform
{
    iOS,
    Android,
    Windows,
    macOS,
    Linux,
    Web
}

public static class LandingPlatforms
{
    /// <summary>The platform a browser runs on, or null for one no store link is for, such as ChromeOS.</summary>
    public static LandingPlatform? FromUserAgent(string userAgent)
    {
        return Has("iPhone") || Has("iPad") || Has("iPod") ? LandingPlatform.iOS
            : Has("Android") ? LandingPlatform.Android
            : Has("Windows") ? LandingPlatform.Windows
            : Has("Macintosh") ? LandingPlatform.macOS
            : Has("Linux") && Has("CrOS") is false ? LandingPlatform.Linux
            : null;

        bool Has(string name) => userAgent.Contains(name, StringComparison.OrdinalIgnoreCase);
    }
}

public enum LandingPlatformStatus
{
    Live,
    PreOrder,
    ComingSoon
}

public enum LandingLaunchMode
{
    Launched,
    Staged,
    PreLaunch
}

public sealed record LandingPlatformLink(LandingPlatform Platform, LandingPlatformStatus Status, string? Url = null);

public sealed record LandingCompany
{
    public required string LegalName { get; init; }

    public required string Address { get; init; }

    public required string Email { get; init; }

    public string? Phone { get; init; }

    public string? RegistrationNumber { get; init; }

    public string? VatId { get; init; }

    public string? Representative { get; init; }

    /// <summary>When the legal texts last changed, which each legal page shows.</summary>
    public required DateOnly LegalUpdatedOn { get; init; }
}

public sealed record LandingSite
{
    // More than a label: the chat's facts, the preview image, the gallery's colors and the tour all find the sample by it
    public required string Key { get; init; }

    public required string Path { get; init; }

    public required string Name { get; init; }

    public required string AccentColor { get; init; }

    public required Type Layout { get; init; }

    public required Type NotFound { get; init; }

    public required Type Logo { get; init; }

    public required Type Strings { get; init; }

    public LandingPlatformLink[] Platforms { get; init; } = [];

    public string? AppleAppId { get; init; }

    public string? WebAppUrl { get; init; }

    public string? StatusUrl { get; init; }

    public required LandingCompany Company { get; init; }

    public bool IsPreLaunch => Platforms.All(p => p.Status is not LandingPlatformStatus.Live);

    public LandingLaunchMode Mode => IsPreLaunch ? LandingLaunchMode.PreLaunch
        : Platforms.All(p => p.Status is LandingPlatformStatus.Live) ? LandingLaunchMode.Launched
        : LandingLaunchMode.Staged;

    public LandingPlatformLink? Find(LandingPlatform platform) => Platforms.FirstOrDefault(p => p.Platform == platform);
}
