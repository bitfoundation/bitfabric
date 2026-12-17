using System.Text.RegularExpressions;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// Tells an agent's text whose letters were lost before it reached the Workbench. On Windows a program gets its command
/// line in the system's legacy code page, so a body sent as text on curl's command line arrives with a question mark for
/// every letter that code page lacks, such as all of Persian's, and the page would show the question marks as they are.
/// </summary>
public static partial class WorkbenchLostLetters
{
    public const string Problem = "The text arrived with question marks in place of its letters, as it does on Windows when a request's body is written on the command line, in the system's legacy code page. Send the body from a UTF-8 file instead, like curl --data-binary @body.json, or Invoke-RestMethod -InFile body.json.";

    /// <summary>The problem to answer with when any of <paramref name="texts"/> lost its letters, or null.</summary>
    public static string? Check(IEnumerable<string?> texts) => texts.Any(Lost) ? Problem : null;

    /// <summary>
    /// Whether the text has words of question marks only, as a word of lost letters becomes: one of three or more marks, with
    /// a second such word or nothing else around it. A "Why??", a C# <c>a ?? b</c> or one "???" among other words reads as written.
    /// </summary>
    public static bool Lost(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var words = QuestionMarksOnly().Matches(text);

        return words.Any(w => w.Value.Count(c => c is '?') >= 3) && (words.Count >= 2 || words[0].Value == text.Trim());
    }

    // A word of two or more question marks, with the punctuation the code page kept around it, like "???:" or "(????)".
    [GeneratedRegex(@"(?<!\S)\p{P}*\?{2,}\p{P}*(?!\S)")]
    private static partial Regex QuestionMarksOnly();
}
