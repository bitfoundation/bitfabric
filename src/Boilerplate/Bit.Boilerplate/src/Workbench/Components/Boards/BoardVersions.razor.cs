namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A board's version under its title (BoardFrame): its current one, which opens what changed in each, newest first, from the
/// board's catalog entry (<see cref="WorkbenchBoard.Versions"/>). Its words are in the board's language, whatever language the
/// Workbench is in, and its dates on the Gregorian calendar the boards' own dates are written in.
/// </summary>
public partial class BoardVersions
{
    [Parameter, EditorRequired] public WorkbenchBoard Board { get; set; } = default!;

    /// <summary>The language the board is written in (BoardFrame.Language), which these words follow.</summary>
    [Parameter, EditorRequired] public string Language { get; set; } = default!;

    private WorkbenchBoardVersion Current => Board.Version!;

    private IEnumerable<WorkbenchBoardVersion> Versions => Board.Versions.OrderByDescending(version => version.Number);

    private string TitleId => $"board-versions-{Board.Id}";

    private CultureInfo Culture
    {
        get
        {
            try
            {
                return CultureInfo.GetCultureInfo(Language);
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.CurrentUICulture;
            }
        }
    }

    /// <summary>The day a version came out, in the board's language on the Gregorian calendar, as "1 December 2026".</summary>
    private string DateOf(WorkbenchBoardVersion version)
    {
        var culture = Culture;

        if (culture.Calendar is not GregorianCalendar)
        {
            culture = (CultureInfo)culture.Clone();
            culture.DateTimeFormat.Calendar = culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() ?? new GregorianCalendar();
        }

        return version.Date.ToString("d MMMM yyyy", culture);
    }

    /// <summary>A text of the Workbench's in the board's language, or the text itself when it is no key of the Workbench's.</summary>
    private string Text(string key, params object[] arguments)
    {
        var text = WorkbenchStrings.ResourceManager.GetString(key, Culture) ?? key;

        return arguments.Length == 0 ? text : string.Format(Culture, text, arguments);
    }
}
