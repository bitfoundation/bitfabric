namespace Bit.Fabric.E2ETests.Features.Identity;

[TestClass, TestCategory(TestCategories.Unit)]
public partial class RefusedSignInsTests
{
    private static readonly Uri site = new("https://api-test.example.com/");

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"bit-fabric-e2e-refused-{Guid.NewGuid():N}");

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    [TestMethod]
    public void ARefusedPassword_Should_BeKnownToTheNextRun()
    {
        new RefusedSignIns(folder).Remember(site, "member@example.com", "the old password", "401 InvalidUserCredentials");

        var refusal = new RefusedSignIns(folder).Find(site, "Member@Example.com", "the old password");

        Assert.IsNotNull(refusal);
        Assert.Contains("401 InvalidUserCredentials", refusal);
    }

    [TestMethod]
    public void ANewPassword_Should_BeTriedAgain()
    {
        new RefusedSignIns(folder).Remember(site, "member@example.com", "the old password", "401 InvalidUserCredentials");

        var nextRun = new RefusedSignIns(folder);

        Assert.IsNull(nextRun.Find(site, "member@example.com", "the new password"));
        Assert.IsNull(nextRun.Find(site, "another@example.com", "the old password"));
        Assert.IsNull(nextRun.Find(new Uri("https://api-staging.example.com/"), "member@example.com", "the old password"));
    }

    [TestMethod]
    public void TheMarker_Should_HoldNoSecret()
    {
        new RefusedSignIns(folder).Remember(site, "member@example.com", "the old password\nAUTHENTICATOR KEY", "401 InvalidUserCredentials");

        var marker = File.ReadAllText(Directory.GetFiles(folder).Single());

        Assert.DoesNotContain("the old password", marker);
        Assert.DoesNotContain("AUTHENTICATOR KEY", marker);
    }
}
