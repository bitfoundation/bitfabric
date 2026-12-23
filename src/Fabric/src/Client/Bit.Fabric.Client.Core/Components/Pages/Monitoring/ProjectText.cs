using System.Text.RegularExpressions;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>Texts that a phone's narrow lines or a right-to-left language would break: times, and sentences that carry code.</summary>
public static partial class ProjectText
{
    /// <summary>A sentence whose code and names, such as <c>max-age=31536000</c>, read left to right with their own digits in Persian and Arabic too.</summary>
    public static RenderFragment WithCode(string? text) => builder =>
    {
        text ??= "";
        var shown = 0;

        if (CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft)
        {
            foreach (Match run in LatinRun().Matches(text))
            {
                var code = WithoutSentencePunctuation(run.Value);

                builder.AddContent(0, text[shown..run.Index]);
                builder.OpenElement(1, "bdi");
                builder.AddAttribute(2, "dir", "ltr");
                builder.AddAttribute(3, "class", "app-latin-digits");
                builder.AddContent(4, code);
                builder.CloseElement();

                shown = run.Index + code.Length;
            }
        }

        builder.AddContent(5, text[shown..]);
    };

    /// <summary>A date or a time in the reader's culture, whose AM or PM never starts a line of its own.</summary>
    public static string Time(DateTimeOffset at, string format)
    {
        var text = at.ToString(format, CultureInfo.CurrentUICulture);
        var space = text.LastIndexOf(' ');

        return space > 0 && char.IsLetter(text[^1]) ? $"{text[..space]}\u00A0{text[(space + 1)..]}" : text;
    }

    /// <summary>The run without the sentence's own marks at its end, and without a bracket the sentence opened before it.</summary>
    private static string WithoutSentencePunctuation(string run)
    {
        var code = run.TrimEnd(sentenceMarks);

        while (code.EndsWith(')') && code.Count(c => c is ')') > code.Count(c => c is '('))
        {
            code = code[..^1].TrimEnd(sentenceMarks);
        }

        return code;
    }

    private static readonly char[] sentenceMarks = [' ', '.', ',', ':', ';', '!', '?', '('];

    /// <summary>Printable ASCII with a letter in its first word; a bracket before it belongs to the sentence.</summary>
    [GeneratedRegex(@"[!-'*-~]*[A-Za-z][ -~]*")]
    private static partial Regex LatinRun();
}
