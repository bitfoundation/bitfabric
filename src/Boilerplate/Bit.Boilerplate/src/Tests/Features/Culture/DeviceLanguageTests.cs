namespace Boilerplate.Tests.Features.Culture;

[TestClass]
public class DeviceLanguageTests
{
    /// <summary>A device names the user's region too, such as <c>de-AT</c> or <c>es-MX</c>, and the app has one culture for most languages.</summary>
    [TestMethod, TestCategory("FastTest"), TestCategory("Localization")]
    public void ALanguageOfAnotherRegion_Should_GetTheClosestCulture()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("The app has one language only.");
        }

        foreach (var (_, culture) in CultureInfoManager.SupportedCultures)
        {
            var language = culture.TwoLetterISOLanguageName;

            Assert.AreEqual(culture.Name, ClosestCulture(culture.Name));
            Assert.StartsWith(language, ClosestCulture(language));
            Assert.StartsWith(language, ClosestCulture($"{language}-ZZ"));
        }

        Assert.IsNull(ClosestCulture("xx-XX"));
    }

    private static string? ClosestCulture(string deviceLanguage) => CultureInfoManager.GetClosestCulture(deviceLanguage)?.Name;
}
