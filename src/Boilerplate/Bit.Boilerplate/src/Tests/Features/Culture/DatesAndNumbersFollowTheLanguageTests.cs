using Boilerplate.Client.Core.Components.Common;

namespace Boilerplate.Tests.Features.Culture;

/// <summary>Dates and numbers as a reader of each language writes them.</summary>
[TestClass]
public class DatesAndNumbersFollowTheLanguageTests
{
    private static readonly DateTimeOffset noon = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod, TestCategory("FastTest"), TestCategory("Localization")]
    [DataRow("en-US", "Thursday October 1")]
    [DataRow("en-GB", "Thursday 1 October")]
    [DataRow("de-DE", "Donnerstag 1. Oktober")]
    [DataRow("es-ES", "jueves 1 de octubre")]
    [DataRow("zh-CN", "星期四 10月1日")]
    public async Task ADay_Should_StandInTheLanguagesOwnOrder(string cultureName, string expected)
    {
        UseCulture(cultureName);

        var timeProvider = A.Fake<TimeProvider>();
        A.CallTo(() => timeProvider.GetUtcNow()).Returns(noon.AddDays(9));

        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization()
            .AddSingleton(A.Fake<IStorageService>())
            .AddSingleton(A.Fake<ITelemetryContext>())
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton(timeProvider)
            .AddSingleton<PubSubService>().AddSingleton<TimeZoneService>().AddSingleton<AuditText>()
            .BuildServiceProvider();

        services.GetRequiredService<TimeZoneService>().StartIn("UTC");

        Assert.AreEqual(expected, services.GetRequiredService<AuditText>().Day(noon));
    }

    [TestMethod, TestCategory("FastTest"), TestCategory("Localization")]
    public void APersianMonth_Should_ComeBeforeItsYear()
    {
        UseCulture("fa-IR");

        Assert.AreEqual("مهر 1405", noon.ToString("Y"));
    }

    [TestMethod, TestCategory("FastTest"), TestCategory("Localization")]
    public void AnArabicNumber_Should_HaveTheSeparatorsOfItsDigits()
    {
        UseCulture("ar-SA");

        Assert.AreEqual("1,234.5", 1234.5.ToString("N1"));
    }

    private static void UseCulture(string cultureName)
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("The app has one language only.");
        }

        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfoManager.CreateCultureInfo(cultureName);
    }
}
