using System.Runtime.CompilerServices;

namespace Bit.Fabric.LandingPage.Client.Infrastructure;

public static class LandingCultures
{
    public static bool InvariantGlobalization { get; } =
#if InvariantGlobalization
        true;
#else
        false;
#endif

    public static CultureInfo Default => field ??= Create("en-US");

    // [mirror] the app's languages, named and ordered as its language picker has them - keep in sync with:
    // - src/Shared/Infrastructure/Services/CultureInfoManager.cs (SupportedCultures)
    public static (string DisplayName, CultureInfo Culture)[] Supported => field ??= InvariantGlobalization
        ? [("English US", Default)]
        :
        [
            ("English US", Default),
            ("English UK", Create("en-GB")),
            ("Nederlands", Create("nl-NL")),
            ("فارسی", CreatePersian()),
            ("svenska", Create("sv-SE")),
            ("हिन्दी", Create("hi-IN")),
            ("中文", Create("zh-CN")),
            ("español", Create("es-ES")),
            ("français", Create("fr-FR")),
            ("العربية", CreateArabic()),
            ("Deutsch", Create("de-DE")),
            ("dansk", Create("da-DK"))
        ];

    public static CultureInfo? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        return Supported.Select(s => s.Culture).FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The language for what a browser asks for: that one, else the first in the same language, so <c>de-AT</c> and a bare <c>de</c> get German.</summary>
    public static CultureInfo? FindClosest(string? name)
    {
        var language = name?.Split('-')[0];

        return Find(name) ?? Supported.Select(s => s.Culture).FirstOrDefault(c => string.Equals(c.TwoLetterISOLanguageName, language, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a path's first segment names one of the site's languages, as every page's address starts with one.</summary>
    public static bool IsPrefix(string? segment) => Find(segment) is not null;

    public static (CultureInfo Culture, string Path) Split(string absolutePath)
    {
        var path = string.IsNullOrEmpty(absolutePath) ? "/" : absolutePath;
        var segments = path.Split('/', 3);

        if (segments.Length > 1 && Find(segments[1]) is { } culture)
            return (culture, segments.Length > 2 ? $"/{segments[2]}" : "/");

        return (Default, path);
    }

    /// <summary>
    /// <paramref name="path"/>, a site-relative address such as <c>/features</c>, in <paramref name="culture"/>:
    /// <c>/en-US/features</c>, the address a full page load serves it under, as the app's are (See the server's culture
    /// redirection). A link written this way takes a search engine to the page in the language it found the link in.
    /// </summary>
    public static string Localize(string path, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(path)) path = "/";

        if (InvariantGlobalization) return path;

        return $"/{culture.Name}{path}";
    }

    /// <summary><paramref name="url"/> in the current language (See <see cref="Localize"/>).</summary>
    public static string GetCurrentCultureUrl(string url) => Find(CultureInfo.CurrentUICulture.Name) is { } culture ? Localize(url, culture) : url;

    public static CultureInfo? GetCultureInfo(string? cultureName) => Find(cultureName);

    private static CultureInfo Create(string name) => OperatingSystem.IsBrowser() ? CultureInfo.CreateSpecificCulture(name) : new CultureInfo(name);

    /// <summary>ar-SA is the site's one Arabic, and most of its readers expect the Gregorian calendar rather than .NET's default for it.</summary>
    private static CultureInfo CreateArabic()
    {
        var culture = Create("ar-SA");

        culture.DateTimeFormat.Calendar = new GregorianCalendar();

        return culture;
    }

    // [mirror] the fa-IR culture customization - keep in sync with:
    // - src/Shared/Infrastructure/Services/CultureInfoManager.cs (CustomizeCultureInfoForFaCulture)
    private static CultureInfo CreatePersian()
    {
        var culture = Create("fa-IR");

        Get_CalendarField(culture) = new PersianCalendar();

        string[] dayNames = ["یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه"];
        // The empty 13th name fills the slot 13-month calendars reserve; it must exist even when unused
        string[] monthNames = ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند", ""];

        culture.DateTimeFormat.AMDesignator = "ق.ظ";
        culture.DateTimeFormat.PMDesignator = "ب.ظ";
        culture.DateTimeFormat.ShortDatePattern = "yyyy/MM/dd";
        culture.DateTimeFormat.LongDatePattern = "dddd d MMMM yyyy";
        culture.DateTimeFormat.MonthNames = monthNames;
        culture.DateTimeFormat.MonthGenitiveNames = monthNames;
        culture.DateTimeFormat.AbbreviatedMonthNames = monthNames;
        culture.DateTimeFormat.AbbreviatedMonthGenitiveNames = monthNames;
        culture.DateTimeFormat.DayNames = dayNames;
        culture.DateTimeFormat.AbbreviatedDayNames = dayNames;
        culture.DateTimeFormat.ShortestDayNames = ["ی", "د", "س", "چ", "پ", "ج", "ش"];

        return culture;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_calendar")]
    private static extern ref Calendar Get_CalendarField(CultureInfo cultureInfo);

    public static void Apply(CultureInfo culture)
    {
        // The defaults are process-wide, so only the browser sets them; on the server they would leak into other requests
        if (OperatingSystem.IsBrowser())
        {
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }

        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
