namespace Boilerplate.Tests.Features.Urls;

[TestClass]
public class QueryStringsSurviveTheRoundTripTests
{
    /// <summary>
    /// Every link the app builds or opens - the culture, the return url after sign-in, a grid's <c>$filter</c> - goes
    /// through <see cref="AppQueryStringCollection"/>. A link from an ad network or a mail client may repeat a key, and
    /// opening it must not fail: it was a 500 on the landing page, and a blank screen in the WebAssembly app. A value read
    /// from a link is the decoded one, and a value put into a link comes back unchanged, a literal percent sign included.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void QueryStringsSurviveTheRoundTrip()
    {
        foreach (var query in new[] { "?utm_source=a&utm_source=b&culture=fa-IR", "?a=1&a=1", "?a=1&A=2", "?a=1&a=2&a=3" })
        {
            var parsed = AppQueryStringCollection.Parse(query);

            Assert.IsNotEmpty(parsed, $"A link with {query} opens with none of its values.");
        }

        Assert.AreEqual("fa-IR", ValueOf(AppQueryStringCollection.Parse("?utm_source=a&utm_source=b&culture=fa-IR"), "culture"), "A repeated key loses the link's other values.");

        var decoded = AppQueryStringCollection.Parse("?q=100%20off&returnUrl=%2Fproducts%2F42");
        Assert.AreEqual("100 off", ValueOf(decoded, "q"));
        Assert.AreEqual("/products/42", ValueOf(decoded, "returnUrl"), "The user lands on the wrong page after signing in.");

        foreach (var value in new[] { "contains(name,'100% off')", "100%20off", "contains(name,'a b')", "/products/42?tab=specs&x=1", "سلام دنیا", "a+b" })
        {
            var written = new AppQueryStringCollection { ["$filter"] = value }.ToString();

            Assert.AreEqual(value, ValueOf(AppQueryStringCollection.Parse(written!), "$filter"), $"'{value}' comes back changed from the link '{written}'.");
        }
    }

    private static string? ValueOf(AppQueryStringCollection queryString, string key) => queryString[key]?.ToString();
}
