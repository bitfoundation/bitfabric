namespace Boilerplate.WorkbenchTests.Features.Progress;

/// <summary>A secret of several lines, like a PEM key, pasted into a question on the Progress page in a browser.</summary>
[TestClass, TestCategory("UITest")]
public class ProgressSecretUITests : ProgressPageTest
{
    [TestMethod]
    public async Task ASecretOfSeveralLines_Should_BeStoredLineByLineAndStayHidden()
    {
        const string secret = "-----BEGIN PRIVATE KEY-----\nbm90IGEga2V5\n-----END PRIVATE KEY-----";

        var (id, _) = await Agent.Create("Claude Code", new(null, "Publish the iOS app", null, null, null, null, null,
            [new("pem", "Your App Store key", null, null, null, null, Secret: new("file", null, null))], null), CancellationToken.None);

        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await OpenProgress($"progress/{id}");

        var field = Ask("pem").GetByPlaceholder(WorkbenchStrings.ProgressSecretPlaceholder);

        await Page.EvaluateAsync("text => navigator.clipboard.writeText(text)", secret);
        await field.ClickAsync();
        await Page.Keyboard.PressAsync("ControlOrMeta+V");
        await Expect(field).Not.ToHaveValueAsync(string.Empty);

        Assert.IsTrue(await field.EvaluateAsync<bool>("field => field.type === 'password' || getComputedStyle(field).webkitTextSecurity === 'disc'"), "Nobody beside the screen reads it.");

        await Press(Ask("pem").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ProgressSecretStore }));
        await Expect(Ask("pem")).ToHaveCountAsync(0);

        Assert.AreEqual(secret, await File.ReadAllTextAsync(WorkbenchSecrets.FilePath(id!, "pem")));
    }
}
