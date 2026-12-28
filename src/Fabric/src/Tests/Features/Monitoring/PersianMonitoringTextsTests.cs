using System.Collections;

namespace Bit.Fabric.Tests.Features.Monitoring;

[TestClass, TestCategory("FastTest")]
public partial class PersianMonitoringTextsTests
{
    /// <summary>What the pages around them say in Persian, the monitoring pages say in Persian too; Deploy, data center and Performance stay in English.</summary>
    [TestMethod]
    public void MonitoringTexts_Should_UseTheAppsPersianWords()
    {
        var english = AppStrings.ResourceManager.GetResourceSet(CultureInfo.GetCultureInfo("fa-IR"), createIfNotExists: true, tryParents: true)!
            .Cast<DictionaryEntry>()
            .Where(entry => entry.Key is string key && key.StartsWith("Monitoring", StringComparison.Ordinal))
            .Where(entry => EnglishWordRegex().IsMatch((string)entry.Value!))
            .Select(entry => $"{entry.Key}: {entry.Value}")
            .Order()
            .ToArray();

        Assert.IsEmpty(english, string.Join(Environment.NewLine, english));
    }

    // Not followed by a word boundary: a Persian ending joins the English word, as in jobها.
    [GeneratedRegex("(?<![a-z])(health report|incident|team|licen[sc]e|push|sms|restart|database|jobs?)(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex EnglishWordRegex();
}
