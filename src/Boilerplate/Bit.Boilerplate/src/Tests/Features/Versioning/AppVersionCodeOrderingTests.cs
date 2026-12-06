namespace Boilerplate.Tests.Features.Versioning;

[TestClass]
public class AppVersionCodeOrderingTests
{
    /// <summary>
    /// A version is compared by its code, so the minimum version check and a push aimed at some app versions pick the right
    /// ones: 1.10 is newer than 1.9, though as text it sorts below it. A version the code can't represent is no code at
    /// all rather than one that collides with a real build, and the version shown is the one the user runs.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void AppVersionCodeOrdering()
    {
        Assert.IsLessThan(0, string.CompareOrdinal("1.10.0", "1.9.0"), "Text no longer sorts 1.10 below 1.9, so the check below proves nothing.");

        foreach (var (newer, older) in new[] { ("1.10.0", "1.9.0"), ("2.0.0", "1.999.999"), ("1.0.1", "1.0.0") })
        {
            Assert.IsGreaterThan(AppVersionCodes.TryEncode(older)!.Value, AppVersionCodes.TryEncode(newer)!.Value, $"{newer} doesn't count as newer than {older}.");
        }

        // 1.0.1000 and 1.1000.0 would be the same code as 1.1.0 and 2.0.0.
        foreach (var version in new[] { null, "", "not-a-version", "1.0.0-rc1", "1.0.1000", "1.1000.0", "-1.0.0", "0.0.0", "2100.0.1" })
        {
            Assert.IsNull(AppVersionCodes.TryEncode(version), $"'{version}' gets a code, which a real build could have too.");
        }

        foreach (var (version, shown) in new[] { ("1.2.3", "1.2.3"), ("1.0", "1.0.0"), ("1.0.0.7", "1.0.0") })
        {
            Assert.AreEqual(shown, AppVersionCodes.Decode(AppVersionCodes.TryEncode(version)), $"{version} is shown as another version.");
        }
    }
}
