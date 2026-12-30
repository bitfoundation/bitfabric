namespace Boilerplate.Tests.Features.Identity;

[TestClass]
public class AWaitIsRoundedUpTests
{
    [TestMethod, TestCategory("FastTest")]
    [DataRow(20, "1 minute")]
    [DataRow(119, "2 minutes")]
    [DataRow(300, "5 minutes")]
    [DataRow(5400, "1 hour, 30 minutes")]
    public void AWait_Should_BeRoundedUpToTheNextMinute(int seconds, string expected)
    {
        var culture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

            Assert.AreEqual(expected, TimeSpan.FromSeconds(seconds).HumanizeWait());
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }
}
