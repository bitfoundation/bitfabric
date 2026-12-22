namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// The page state kept with a comment is a file named after an id that comes from the review document, which a browser
/// can write, so the id must never lead out of the folder.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchReviewAttachmentsTests
{
    private readonly WorkbenchReviewAttachments attachments = new();

    [TestMethod]
    [DataRow("../../escape")]
    [DataRow("..")]
    [DataRow("a/b")]
    [DataRow("a\\b")]
    [DataRow("C:")]
    [DataRow("")]
    [DataRow("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task AnIdThatIsNotLettersAndDigits_Should_BeRefused(string id)
    {
        Assert.IsFalse(await attachments.SaveState(id, "{}"));
        Assert.IsNull(await attachments.ReadState(id));

        attachments.DeleteState(id);
    }
}
