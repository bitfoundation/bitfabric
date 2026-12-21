using Microsoft.Extensions.Configuration;

namespace Boilerplate.Tests.Features.Chatbot;

[TestClass]
public class ReadAloudPlaysUnderThePagesPolicyTests
{
    /// <summary>
    /// Read aloud plays a silent data: clip on the click, which lets a phone play the answer's audio from a blob once it
    /// arrives, so the page's Content-Security-Policy has to allow both as media.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void ReadAloudPlaysUnderThePagesPolicy()
    {
        var csp = Boilerplate.Client.Core.Components.Layout.ContentSecurityPolicy.BuildCspString(new(),
            new AbsoluteServerAddressProvider { GetAddress = () => new Uri("https://api.example.invalid/") }, new ConfigurationBuilder().Build());

        var mediaSrc = csp.Split(';').Single(directive => directive.Trim().StartsWith("media-src ", StringComparison.Ordinal))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains("data:", mediaSrc, "The page blocks the silent clip, and a phone stays silent.");
        Assert.Contains("blob:", mediaSrc, "The page blocks the answer's audio.");
    }
}
