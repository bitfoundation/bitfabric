using Bit.Fabric.Server.Api.Features.Identity.Services;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The lookup key of an email and the throwaway domains, without a server (bitfabric-internal/specs/accounts.md, "One
/// inbox, one account" and "No throwaway addresses").
/// </summary>
[TestClass, TestCategory("FastTest")]
public class EmailCanonicalFormTests
{
    [TestMethod]
    [DataRow("ysmoradi@gmail.com", "YSMORADI@GMAIL.COM", DisplayName = "Gmail as it is")]
    [DataRow("y.s.moradi@gmail.com", "YSMORADI@GMAIL.COM", DisplayName = "Gmail's dots")]
    [DataRow("ysmoradi+1@gmail.com", "YSMORADI@GMAIL.COM", DisplayName = "Gmail's +tag")]
    [DataRow("Y.SMoradi+news@GoogleMail.com", "YSMORADI@GMAIL.COM", DisplayName = "googlemail.com, dots, a tag and case")]
    [DataRow("me+test@outlook.com", "ME@OUTLOOK.COM", DisplayName = "Outlook's +tag")]
    [DataRow("sales+eu@company.com", "SALES@COMPANY.COM", DisplayName = "A company's +tag")]
    [DataRow("first.last@company.com", "FIRST.LAST@COMPANY.COM", DisplayName = "A company's dots count")]
    [DataRow("+news@company.com", "+NEWS@COMPANY.COM", DisplayName = "A plus with nothing before it stays")]
    [DataRow("not-an-email", "NOT-AN-EMAIL", DisplayName = "No @")]
    public void AnEmail_Should_BeKeyedByTheInboxItReaches(string email, string expected)
    {
        Assert.AreEqual(expected, new AppLookupNormalizer().NormalizeEmail(email));
    }

    [TestMethod]
    public void Names_Should_StayAsIdentityKeysThem()
    {
        var normalizer = new AppLookupNormalizer();

        Assert.AreEqual("Y.S+1@GMAIL.COM", normalizer.NormalizeName("y.s+1@gmail.com"), "A user name that looks like an address is still a name.");
        Assert.IsNull(normalizer.NormalizeEmail(null));
    }

    [TestMethod]
    [DataRow("someone@mailinator.com", true, DisplayName = "A listed domain")]
    [DataRow("someone@MAILINATOR.com", true, DisplayName = "In any case")]
    [DataRow("someone@inbox.mailinator.com", true, DisplayName = "A subdomain of a listed one")]
    [DataRow("someone@yopmail.com", true, DisplayName = "Another listed domain")]
    [DataRow("someone@gmail.com", false, DisplayName = "A mailbox people keep")]
    [DataRow("someone@company.com", false, DisplayName = "A company's own")]
    [DataRow("someone@com", false, DisplayName = "A bare top-level domain")]
    [DataRow(null, false, DisplayName = "No address")]
    public void ThrowawayDomains_Should_BeKnown(string? email, bool isDisposable)
    {
        Assert.AreEqual(isDisposable, DisposableEmailDomains.IsDisposable(email));
    }
}
