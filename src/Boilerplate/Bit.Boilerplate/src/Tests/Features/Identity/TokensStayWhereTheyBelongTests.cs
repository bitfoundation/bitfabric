using System.Text;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A token the app can't read, or one that has expired, counts as signed out rather than crashing a page or signing
/// anyone in; and only the realtime hub reads a token from the url, since a url ends up in server and proxy logs.
/// </summary>
[TestClass]
public class TokensStayWhereTheyBelongTests
{
    [TestMethod, TestCategory("FastTest")]
    public void TokensStayWhereTheyBelong()
    {
        // A stale cookie, or the "null" a past bug wrote, reads as signed out: no error dialog on every page, no user.
        string[] malformedTokens =
        [
            "header.bnVsbA.signature", // its payload is the JSON literal null
            "not-a-jwt",
            "header..signature",
            "header.!!!not-base64!!!.signature",
            "header.eyJhIjox.signature", // truncated json
            "header.WyJhbiIsImFycmF5Il0.signature", // a json array
        ];

        foreach (var malformedToken in malformedTokens)
        {
            Assert.IsFalse(IAuthTokenProvider.ParseAccessToken(malformedToken, validateExpiry: true).IsAuthenticated(), malformedToken);
            Assert.IsFalse(IAuthTokenProvider.ParseAccessToken(malformedToken, validateExpiry: false).IsAuthenticated(), malformedToken);
        }

        // A good token still reads as its user...
        var goodToken = Token($$"""{"name":"the-user","exp":{{DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()}}}""");
        var user = IAuthTokenProvider.ParseAccessToken(goodToken, validateExpiry: true);
        Assert.IsTrue(user.IsAuthenticated());
        var name = user.FindFirst("name");
        Assert.IsNotNull(name);
        Assert.AreEqual("the-user", name.Value);
        Assert.IsFalse(IAuthTokenProvider.ParseAccessToken(goodToken, validateExpiry: true, minimumLifetime: TimeSpan.FromMinutes(10)).IsAuthenticated(),
            "The expiry isn't checked again for a token that was already read.");

        // ...while an expired one, or one whose expiry can't be read, counts as expired, so it gets refreshed. The app can
        // still show the user from it before the refresh comes back.
        string[] expiredTokens =
        [
            Token($$"""{"name":"the-user","exp":{{DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds()}}}"""),
            Token("""{"name":"the-user","exp":"not-a-number"}"""),
            Token("""{"name":"the-user","exp":null}"""),
            Token("""{"name":"the-user"}"""),
        ];

        foreach (var expiredToken in expiredTokens)
        {
            Assert.IsFalse(IAuthTokenProvider.ParseAccessToken(expiredToken, validateExpiry: true).IsAuthenticated(), expiredToken);
            Assert.IsTrue(IAuthTokenProvider.ParseAccessToken(expiredToken, validateExpiry: false).IsAuthenticated(), expiredToken);
        }

        // A browser can't put a header on a WebSocket, so the hub takes the token from the url, over a cookie left from the
        // account she switched away from...
        Assert.AreEqual("hub-token", Request("/app-hub", "?id=connection&access_token=hub-token").GetAccessToken());
        Assert.AreEqual("hub-token", Request("/app-hub", "?access_token=hub-token", cookie: "access_token=stale-token").GetAccessToken());

        // ...and nothing else does.
        Assert.IsNull(Request("/api/v1/User/GetCurrentUser", "?access_token=leaked-token").GetAccessToken());
    }

    private static string Token(string payload)
    {
        var base64Url = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return $"header.{base64Url}.signature";
    }

    private static HttpContext Request(string path, string query, string? cookie = null)
    {
        var context = new DefaultHttpContext();

        context.Request.Path = path;
        context.Request.QueryString = new(query);

        if (cookie is not null)
        {
            context.Request.Headers.Cookie = cookie;
        }

        return context;
    }
}
