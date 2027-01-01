//-:cnd:noEmit
using System.Runtime.CompilerServices;

namespace Boilerplate.LandingPage.Client.Infrastructure;

public static class LandingCultures
{
    public static bool InvariantGlobalization { get; } =
#if InvariantGlobalization
        true;
#else
        false;
#endif

    public static CultureInfo Default => field ??= new CultureInfo("en-US");

    // The app's languages, named and ordered as its language picker has them (See CultureInfoManager.SupportedCultures)
    public static (string DisplayName, CultureInfo Culture)[] Supported => field ??= InvariantGlobalization
        ? [("English", Default)]
        :
        [
            ("English", Default),
            ("Nederlands", Create("nl-NL")),
            ("فارسی", CreatePersian()),
            ("svenska", Create("sv-SE")),
            ("हिन्दी", Create("hi-IN")),
            ("中文", Create("zh-CN")),
            ("español", Create("es-ES")),
            ("français", Create("fr-FR")),
            ("العربية", Create("ar-SA")),
            ("Deutsch", Create("de-DE")),
            ("dansk", Create("da-DK"))
        ];

    /// <summary>
    /// What hreflang names: each language with its country, and alone too, so a page in Spanish is offered in Mexico as well
    /// as in Spain.
    /// </summary>
    public static (string Language, CultureInfo Culture)[] Alternates => field ??= [.. Supported.SelectMany(s => new[] { (s.Culture.Name, s.Culture), (s.Culture.TwoLetterISOLanguageName, s.Culture) })];

    // Written here, not in resx: each one shows in the other language, whose resources the visitor hasn't downloaded
    public static IReadOnlyDictionary<string, (string Suggestion, string Switch)> Suggestions { get; } = new Dictionary<string, (string, string)>
    {
        ["en-US"] = ("This page is also available in English.", "Read it in English"),
        ["nl-NL"] = ("Deze pagina is er ook in het Nederlands.", "Lees in het Nederlands"),
        ["fa-IR"] = ("این صفحه به فارسی هم هست.", "خواندن به فارسی"),
        ["sv-SE"] = ("Den här sidan finns även på svenska.", "Läs den på svenska"),
        ["hi-IN"] = ("यह पेज हिन्दी में भी उपलब्ध है।", "हिन्दी में पढ़ें"),
        ["zh-CN"] = ("此页面也有中文版。", "阅读中文版"),
        ["es-ES"] = ("Esta página también está disponible en español.", "Leerla en español"),
        ["fr-FR"] = ("Cette page existe aussi en français.", "La lire en français"),
        ["ar-SA"] = ("هذه الصفحة متاحة أيضًا باللغة العربية.", "اقرأها بالعربية"),
        ["de-DE"] = ("Diese Seite gibt es auch auf Deutsch.", "Auf Deutsch lesen"),
        ["da-DK"] = ("Denne side findes også på dansk.", "Læs den på dansk")
    };

    public static CultureInfo? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        return Supported.Select(s => s.Culture).FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    // Only the exact spelling of a non-default culture counts; the server redirects every other form to the canonical URL
    public static bool IsPrefix(string? segment)
    {
        return Find(segment) is { } culture && culture.Name != Default.Name && culture.Name == segment;
    }

    public static (CultureInfo Culture, string Path) Split(string absolutePath)
    {
        var path = string.IsNullOrEmpty(absolutePath) ? "/" : absolutePath;
        var segments = path.Split('/', 3);

        if (segments.Length > 1 && IsPrefix(segments[1]))
            return (Find(segments[1])!, segments.Length > 2 ? $"/{segments[2].TrimStart('/')}" : "/");

        return (Default, path);
    }

    public static string Localize(string path, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(path)) path = "/";

        if (culture.Name == Default.Name) return path;

        return path == "/" ? $"/{culture.Name}" : $"/{culture.Name}{path}";
    }

    private static CultureInfo Create(string name) => OperatingSystem.IsBrowser() ? CultureInfo.CreateSpecificCulture(name) : new CultureInfo(name);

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
        culture.DateTimeFormat.YearMonthPattern = "MMMM yyyy";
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
