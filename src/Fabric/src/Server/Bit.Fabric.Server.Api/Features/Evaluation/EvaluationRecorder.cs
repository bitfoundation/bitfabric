using System.Text.RegularExpressions;
using Bit.Fabric.Server.Api.Features.Evaluation.Models;
using Bit.Fabric.Server.Api.Features.Growth;

namespace Bit.Fabric.Server.Api.Features.Evaluation;

/// <summary>
/// Keeps the anonymous concerns of an evaluation or a question, and nothing of its answer. The model is asked to name nothing
/// of the visitor; concerns that still carry an email address, a phone number or a web address aren't kept at all.
/// </summary>
public partial class EvaluationRecorder(AppDbContext dbContext, TimeProvider timeProvider, ILogger<EvaluationRecorder> logger)
{
    public const int MaxConcernsLength = 1000;

    /// <summary>Keeps one record; returns false when the concerns name something that identifies someone.</summary>
    /// <param name="culture">The language they were written in, such as <c>fa</c>; the request's own when null.</param>
    public async Task<bool> Record(EvaluationSource source, string concerns, string? culture, CancellationToken cancellationToken)
    {
        concerns = concerns.Trim();

        if (concerns.Length is 0 || Identifies(concerns))
        {
            logger.LogInformation("An evaluation's concerns weren't kept: they were empty or named an address, a phone number or a site.");
            GrowthMetrics.EvaluationAsked(source, kept: false);
            return false;
        }

        await dbContext.EvaluationConcerns.AddAsync(new()
        {
            Id = Guid.CreateVersion7(),
            CreatedOn = timeProvider.GetUtcNow(),
            Source = source,
            Concerns = concerns.Length > MaxConcernsLength ? concerns[..MaxConcernsLength] : concerns,
            Culture = Language(culture) ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        GrowthMetrics.EvaluationAsked(source, kept: true);

        return true;
    }

    /// <summary>
    /// Whether the text carries an email address, a phone number of seven digits or more, or a web address: any name with a
    /// dot before two or more lower-case letters, such as bloomflowers.biz. bit Fabric's own bitfabric.co, standing alone, names
    /// nobody; an email address or a subdomain on it still does. A library such as Node.js isn't a site.
    /// </summary>
    public static bool Identifies(string text)
        => Email().IsMatch(text)
           || Phone().Matches(text).Any(match => match.Value.Count(char.IsAsciiDigit) >= 7)
           || Address().IsMatch(OwnSite().Replace(text, "bit Fabric"));

    /// <summary>A language as its two or three letter code, such as <c>fa</c>; null for anything else.</summary>
    private static string? Language(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return null;

        try
        {
            return CultureInfo.GetCultureInfo(culture.Trim()) is { TwoLetterISOLanguageName: { Length: 2 or 3 } language } && language is not "iv" ? language : null;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"[^\s@]+@[^\s@]+\.[^\s@]+")]
    private static partial Regex Email();

    [GeneratedRegex(@"\+?\d[\d\s().-]{5,}\d")]
    private static partial Regex Phone();

    // The ending in lower case, as an address is written, so ASP.NET isn't one.
    [GeneratedRegex(@"(?i:https?://|www\.)|\b[A-Za-z0-9][A-Za-z0-9-]*(\.[A-Za-z0-9-]+)*\.(?!js\b)[a-z]{2,24}\b")]
    private static partial Regex Address();

    [GeneratedRegex(@"(?<![\w@.-])bitfabric\.co(?![\w.-]*\w)", RegexOptions.IgnoreCase)]
    private static partial Regex OwnSite();
}
