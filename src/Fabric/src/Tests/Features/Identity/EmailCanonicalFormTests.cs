using Bit.Fabric.Server.Api.Features.Identity.Services;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The lookup key of an email, without a server: two addresses that reach one inbox are one account, and two that
/// reach two people never are (bitfabric-internal/specs/accounts.md, "One inbox, one account").
/// </summary>
[TestClass, TestCategory("FastTest")]
public class EmailCanonicalFormTests
{
    [TestMethod]
    [DataRow("someone@gmail.com", "SOMEONE@GMAIL.COM", DisplayName = "Gmail as it is")]
    [DataRow("some.o.ne@gmail.com", "SOMEONE@GMAIL.COM", DisplayName = "Gmail's dots")]
    [DataRow("someone+1@gmail.com", "SOMEONE@GMAIL.COM", DisplayName = "Gmail's +tag")]
    [DataRow("Some.One+news@GoogleMail.com", "SOMEONE@GMAIL.COM", DisplayName = "googlemail.com, dots, a tag and case")]
    [DataRow("me+test@outlook.com", "ME@OUTLOOK.COM", DisplayName = "Outlook's +tag")]
    [DataRow("sales+eu@company.com", "SALES@COMPANY.COM", DisplayName = "A company's +tag")]
    [DataRow("first.last@company.com", "FIRST.LAST@COMPANY.COM", DisplayName = "A company's dots count")]
    [DataRow("+news@company.com", "+NEWS@COMPANY.COM", DisplayName = "A plus with nothing before it stays")]
    [DataRow("not-an-email", "NOT-AN-EMAIL", DisplayName = "No @")]
    public void AnEmail_Should_BeKeyedByTheInboxItReaches(string email, string expected)
    {
        Assert.AreEqual(expected, new AppLookupNormalizer().NormalizeEmail(email));
    }
}
