using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Cli.Infrastructure;
using Bit.Cli.Licensing;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

/// <summary>
/// A project's license, as bit checks it before a command: signed by bit Fabric (here, by <see cref="FakeBitFabric"/>'s
/// key), for the id in the project's bit.json, and naming the first commit of the repository's history, which real git
/// answers for.
/// </summary>
[TestClass]
public class LicenseTests
{
    private static readonly DateTimeOffset issued = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A command that checks the license, then fails on its own, quickly and without starting anything: bit diff from a
    /// version that isn't one. Its exit code tells whether the license let it run.
    /// </summary>
    private static readonly string[] aCommand = ["diff", "not-a-version"];

    private const int CommandRan = CliApp.ExitUsage;

    /// <summary>The two refusals of a trial, as bit Fabric words them (its LicensingStrings.resx).</summary>
    private const string RepositoryHadItsTrial = "A git repository gets one trial, and this one already has a trial or a license. Give this app a repository of its own: its safe deployment and more depend on it, and repositories cost nothing and have no limit in number.";

    private const string ProjectHasItsLicense = "This project already has its license, which app.bitfabric.co/licenses gives again to the team that holds it.";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AValidLicense_Should_LetTheCommandRun_WithoutAWord()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        project.SaveLicense(project.Sign("free", issued, issued.AddDays(365), holder: "Jane Doe"));

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
        Assert.DoesNotContain("license", project.Host.Output);
    }

    [TestMethod]
    public async Task TheVsCodePagesNotice_Should_StayQuietForTwoWeeks_ThenSayWhenTheTrialEnds()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(13));
        project.SaveLicense(project.Sign("trial", issued, issued.AddDays(30)));
        var cli = project.Host.Services;
        using var license = new Extension.ExtensionLicense(cli, new Extension.ExtensionProject(cli, project.Directory));

        await license.RefreshAsync();
        Assert.IsNull(license.Notice, "A trial says nothing for its first two weeks.");

        cli.License.Clock = new Clock(issued.AddDays(15));
        await license.RefreshAsync();
        Assert.AreEqual(Extension.LicenseNoticeKind.TrialEnding, license.Notice?.Kind);
        Assert.AreEqual(issued.AddDays(30), license.Notice!.Ends);
        StringAssert.StartsWith(license.Notice.Link, $"https://app.bitfabric.co/license?project=Contoso&id={project.Id:D}&commit={project.FirstCommit}&code=");

        cli.License.Clock = new Clock(issued.AddDays(31));
        await license.RefreshAsync();
        Assert.AreEqual(Extension.LicenseNoticeKind.TrialEnded, license.Notice?.Kind);
    }

    [TestMethod]
    public async Task AProjectWithoutALicense_Should_Stop_WithTheLinkThatGetsItOne()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, $"(free for your first project): https://app.bitfabric.co/license?project=Contoso&id={project.Id:D}&commit={project.FirstCommit}&cli=");
        StringAssert.Contains(project.Host.Output, "Run bit license for its trial", "The check itself asks no server for one.");
    }

    /// <summary>
    /// The link names this bit's version and the project's bit Boilerplate version, and the options its bit.json says it was
    /// made with unless telemetry is off, which bit Fabric keeps with the license: a project licensed with no Trial has them too.
    /// </summary>
    [TestMethod]
    [DataRow(null, true)]
    [DataRow("off", false)]
    public async Task TheLink_Should_NameTheVersions_AndTheOptions_UnlessTelemetryIsOff(string? telemetry, bool carries)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(variables: telemetry is null ? null : new() { ["BIT_CLI_TELEMETRY"] = telemetry });
        File.WriteAllText(project.BitJsonPath, File.ReadAllText(project.BitJsonPath).Replace("\"template\": \"bit-bp\",",
            "\"template\": \"bit-bp\", \"version\": \"11.0.0\", \"options\": { \"database\": \"PostgreSQL\", \"module\": \"Admin\", \"aspire\": true, \"sentry\": \"bit-option-sentry\" },"));

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Matches(project.Host.FlatOutput, new System.Text.RegularExpressions.Regex($"&commit=[0-9a-f]+&cli={System.Text.RegularExpressions.Regex.Escape(Uri.EscapeDataString(BuildInfo.Version))}&template=11\\.0\\.0"));
        Assert.AreEqual(carries, project.Host.FlatOutput.Contains("&options=database:PostgreSQL,module:Admin,aspire:true ", StringComparison.Ordinal), project.Host.FlatOutput);
        Assert.IsFalse(project.Host.FlatOutput.Contains("bit-option-", StringComparison.Ordinal), "A placeholder is no option.");
    }

    [TestMethod]
    public async Task AnEditedLicense_Should_BeTreatedAsNone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        var license = project.Sign("trial", issued, issued.AddDays(30));
        var parts = license.Split('.');
        // The same license, a year longer.
        var payload = System.Text.Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(parts[1])).Replace("2026-12-01", "2027-12-01", StringComparison.Ordinal);
        project.SaveLicense($"{parts[0]}.{System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(payload))}.{parts[2]}");

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "https://app.bitfabric.co/license?");
    }

    [TestMethod]
    public async Task ALicenseSignedWithAnotherKey_Should_BeTreatedAsNone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        using var someoneElse = new FakeBitFabric();
        project.SaveLicense(someoneElse.Sign(project.Id, project.FirstCommit, "free", issued, issued.AddDays(365)));

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
    }

    [TestMethod]
    public async Task AnotherProjectsLicense_Should_BeTreatedAsNone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        project.SaveLicense(project.Host.BitFabric.Sign(Guid.NewGuid(), project.FirstCommit, "free", issued, issued.AddDays(365), name: "Fabrikam"));

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "another project, Fabrikam.");
        StringAssert.Contains(project.Host.Output, "https://app.bitfabric.co/license?");
    }

    /// <summary>Signed by bit Fabric, with a plan only a newer bit knows.</summary>
    [TestMethod]
    public async Task ALicenseWithAPlanBitDoesntKnow_Should_NameBitUpdate()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        project.SaveLicense(project.Sign("pro", issued, issued.AddDays(365)));

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "bit update");
    }

    /// <summary>bit accepts a license signed with any of the keys it carries, so bit Fabric can go over to its spare one.</summary>
    [TestMethod]
    public async Task ALicenseSignedWithTheSpareKey_Should_LetTheCommandRun()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        using var spare = new FakeBitFabric();
        project.Host.Services.License.PublicKeys = [project.Host.BitFabric.PublicKey, spare.PublicKey];
        project.SaveLicense(spare.Sign(project.Id, project.FirstCommit, "free", issued, issued.AddDays(365)));

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);

        project.SaveLicense(project.Sign("free", issued, issued.AddDays(365)));

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
    }

    /// <summary>A license that can't be checked without git's history, which another license wouldn't change.</summary>
    [TestMethod]
    [DataRow(true, "Install git")]
    [DataRow(false, "not a git repository")]
    public async Task ALicenseGitCantBeAskedAbout_Should_NameGit_WithNoLinkAndNoWait(bool gitIsMissing, string reason)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(prompter: new ScriptedPrompter());
        project.SaveLicense(project.Sign("free", issued, issued.AddDays(365)));
        project.Host.BitFabric.Online = true;

        if (gitIsMissing)
        {
            ((IDictionary<string, string>)project.Host.Environment.Variables)["PATH"] = "";
        }
        else
        {
            project.LoseGitFolder();
        }

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, reason);
        Assert.DoesNotContain("another project", project.Host.Output);
        Assert.DoesNotContain("https://app.bitfabric.co/license?", project.Host.Output);
        Assert.IsEmpty(project.Host.BitFabric.Requests);
    }

    /// <summary>The license page refuses a link without the first commit, so bit says what gets the project one.</summary>
    [TestMethod]
    [DataRow(false, "Commit the project to git")]
    [DataRow(true, "git fetch --unshallow")]
    public async Task AProjectWithoutItsFirstCommit_Should_BeToldWhatToDo_WithNoLinkAndNoWait(bool shallowClone, string cure)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var original = await LicensedProject.CreateAsync(prompter: new ScriptedPrompter());
        await original.GitAsync("commit", "-q", "--allow-empty", "-m", "A second commit");
        using var clone = shallowClone ? await LicensedProject.CloneAsync(original, depth: 1, new ScriptedPrompter()) : null;
        var project = clone ?? original;

        if (shallowClone is false)
        {
            project.LoseGitFolder();
            await project.GitAsync("init", "-q", "-b", "main");
        }

        project.Host.BitFabric.Online = true;

        foreach (var command in new[] { aCommand, ["license"] })
        {
            Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(command), project.Host.Output);
            StringAssert.Contains(project.Host.Output, cure);
            Assert.DoesNotContain("https://app.bitfabric.co/license?", project.Host.Output);
            Assert.IsEmpty(project.Host.BitFabric.Requests, "Neither a trial nor a license can name a commit bit doesn't know.");
        }
    }

    [TestMethod]
    public async Task ABitJsonWithConflictMarks_Should_BeNamedAsOneBitCantRead()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        File.WriteAllText(project.BitJsonPath, "<<<<<<< HEAD\n{}\n=======\n{}\n>>>>>>> theirs\n");

        Assert.AreEqual(CliApp.ExitUsage, await project.Host.RunAsync("license"), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "conflict marks");
    }

    /// <summary>bit.json copied into another repository, with the project's id and license: its first commit isn't there.</summary>
    [TestMethod]
    public async Task ACopiedBitJsonInAnotherRepository_Should_PointToBitLicense()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var original = await LicensedProject.CreateAsync();
        var license = original.Sign("free", issued, issued.AddDays(365));

        using var copy = await LicensedProject.CreateAsync(id: original.Id, prompter: new ScriptedPrompter());
        copy.Host.Services.License.PublicKeys = [original.Host.BitFabric.PublicKey];
        copy.SaveLicense(license);

        Assert.AreEqual(CliApp.ExitFailed, await copy.Host.RunAsync(aCommand), copy.Host.Output);
        StringAssert.Contains(copy.Host.Output, $"first commit {original.FirstCommit[..7]}, which isn't in this repository's history. Run bit license");
        Assert.DoesNotContain("https://app.bitfabric.co/license?", copy.Host.Output, "Its id may be another project's, which bit license asks about.");
    }

    /// <summary>
    /// A license that names another repository's first commit is either the same project in a new repository, which keeps
    /// its id, or a new app made from a copy, which gets one of its own, with a trial and a link that name it.
    /// </summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public async Task BitLicenseInAnotherRepository_Should_GiveANewAppAnIdOfItsOwn_AndKeepTheSameProjects(bool isNewApp, bool asks)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var original = await LicensedProject.CreateAsync();
        var prompter = asks ? new ScriptedPrompter().On("same project", isNewApp ? "A new app" : "The same project") : null;
        using var copy = await LicensedProject.CreateAsync(id: original.Id, prompter: prompter);
        copy.Host.Services.License.PublicKeys = [original.Host.BitFabric.PublicKey, copy.Host.BitFabric.PublicKey];
        copy.Host.Services.License.WaitLimit = TimeSpan.Zero;
        copy.Host.BitFabric.Online = true;
        copy.Host.BitFabric.TrialsIssued = issued;
        copy.SaveLicense(original.Sign("free", issued, issued.AddDays(365)));
        copy.WriteDocsMcpSettings();

        string[] answer = asks ? [] : [isNewApp ? "--new-app" : "--same-project"];
        Assert.AreEqual(isNewApp ? CliApp.ExitOk : CliApp.ExitFailed, await copy.Host.RunAsync(["license", .. answer]), copy.Host.Output);

        var id = Guid.Parse(copy.ReadBitJson()["projectId"]!.GetValue<string>());
        Assert.AreEqual(isNewApp, id != original.Id, copy.Host.Output);
        StringAssert.Contains(copy.Host.Output, $"https://app.bitfabric.co/license?project=Contoso&id={id:D}&commit={copy.FirstCommit}&");
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy.Directory, ".mcp.json")), isNewApp ? $"/public-mcp?project={id:D}\"" : "/public-mcp\"");
        Assert.HasCount(isNewApp ? 1 : 0, copy.Host.BitFabric.Requests, "Only a new app has a trial to ask for.");
    }

    [TestMethod]
    public async Task BitLicenseInAnotherRepository_Should_NameAnOptionForEachAnswer_WhenItCantAsk()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var original = await LicensedProject.CreateAsync();
        using var copy = await LicensedProject.CreateAsync(id: original.Id);
        copy.Host.Services.License.PublicKeys = [original.Host.BitFabric.PublicKey];
        copy.SaveLicense(original.Sign("free", issued, issued.AddDays(365)));
        var before = File.ReadAllText(copy.BitJsonPath);

        Assert.AreEqual(CliApp.ExitUsage, await copy.Host.RunAsync("license"), copy.Host.Output);
        StringAssert.Contains(copy.Host.FlatOutput, "bit license --same-project");
        StringAssert.Contains(copy.Host.FlatOutput, "bit license --new-app");
        Assert.AreEqual(before, File.ReadAllText(copy.BitJsonPath));
    }

    /// <summary>The original's history fetched into the copy and grafted under its first commit, by a replace ref or the old grafts file.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AGraftedHistory_Should_NotPassForTheProjects(bool replaceRef)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var original = await LicensedProject.CreateAsync();
        var license = original.Sign("free", issued, issued.AddDays(365));

        using var copy = await LicensedProject.CreateAsync(id: original.Id);
        copy.Host.Services.License.PublicKeys = [original.Host.BitFabric.PublicKey];
        copy.SaveLicense(license);
        await copy.GitAsync("fetch", "-q", original.Directory, "main");

        if (replaceRef)
        {
            await copy.GitAsync("replace", "--graft", copy.FirstCommit, original.FirstCommit);
        }
        else
        {
            File.WriteAllText(Path.Combine(copy.Directory, ".git", "info", "grafts"), $"{copy.FirstCommit} {original.FirstCommit}\n");
        }

        Assert.IsTrue((await copy.GitAsync("merge-base", "--is-ancestor", original.FirstCommit, "HEAD")).Succeeded, "git itself takes the graft.");

        Assert.AreEqual(CliApp.ExitFailed, await copy.Host.RunAsync(aCommand), copy.Host.Output);
    }

    [TestMethod]
    public async Task AShallowCloneWithoutTheFirstCommit_Should_AskForTheRest_AndGoOn()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var original = await LicensedProject.CreateAsync();
        original.SaveLicense(original.Sign("free", issued, issued.AddDays(365)));
        await original.GitAsync("add", "-A");
        await original.GitAsync("commit", "-q", "-m", "Add the license");

        using var clone = await LicensedProject.CloneAsync(original, depth: 1);
        clone.Host.Services.License.PublicKeys = [original.Host.BitFabric.PublicKey];

        Assert.AreEqual("true", (await clone.GitAsync("rev-parse", "--is-shallow-repository")).Output.Trim());
        Assert.AreEqual(CommandRan, await clone.Host.RunAsync(aCommand), clone.Host.Output);
        StringAssert.Contains(clone.Host.FlatOutput, "git fetch --unshallow");
    }

    [TestMethod]
    [DataRow(1, CommandRan, false)]
    [DataRow(13, CommandRan, false)]
    [DataRow(20, CommandRan, true)]
    [DataRow(29, CommandRan, true)]
    [DataRow(31, CliApp.ExitFailed, true)]
    public async Task ATrial_Should_BeSilentForTwoWeeks_ThenSayWhenItEnds_ThenStop(int day, int exitCode, bool linksTheLicensePage)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(day - 1).AddHours(1));
        project.SaveLicense(project.Sign("trial", issued, issued.AddDays(30)));

        Assert.AreEqual(exitCode, await project.Host.RunAsync(aCommand), project.Host.Output);

        if (linksTheLicensePage)
        {
            StringAssert.Contains(project.Host.Output, "https://app.bitfabric.co/license?");
        }
        else
        {
            Assert.DoesNotContain("license", project.Host.Output);
        }

        if (exitCode is CliApp.ExitFailed)
        {
            StringAssert.Contains(project.Host.Output, "ended on 1 December 2026, and this computer's date is 1 December 2026.");
        }
    }

    /// <summary>The day the license page and VS Code show, which is this computer's, not UTC's.</summary>
    [TestMethod]
    public async Task TheLastDay_Should_BeInTheComputersTimeZone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        var ends = new DateTimeOffset(2026, 12, 28, 2, 0, 0, TimeSpan.Zero);
        using var project = await LicensedProject.CreateAsync();
        project.Host.Services.License.Clock = new Clock(ends.AddDays(-5), TimeZoneInfo.CreateCustomTimeZone("New York", TimeSpan.FromHours(-5), null, null));
        project.SaveLicense(project.Sign("trial", ends.AddDays(-30), ends));

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "on 27 December 2026");
    }

    [TestMethod]
    [DataRow(300, CommandRan, false)]
    [DataRow(340, CommandRan, true)]
    [DataRow(370, CommandRan, true)]
    [DataRow(380, CliApp.ExitFailed, true)]
    public async Task AFreeLicense_Should_SayWhenItEnds_AndKeepWorkingTwoWeeksAfter(int day, int exitCode, bool linksTheLicensePage)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(day - 1).AddHours(1));
        project.SaveLicense(project.Sign("free", issued, issued.AddDays(365), holder: "Jane Doe"));

        Assert.AreEqual(exitCode, await project.Host.RunAsync(aCommand), project.Host.Output);

        if (linksTheLicensePage)
        {
            StringAssert.Contains(project.Host.Output, "https://app.bitfabric.co/license?");
        }
        else
        {
            Assert.DoesNotContain("license", project.Host.Output);
        }
    }

    /// <summary>A clock turned back to before the license ended would keep it going; bit refuses a license from the future.</summary>
    [TestMethod]
    public async Task ALicenseIssuedInTheFuture_Should_BeTreatedAsNone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(-10), prompter: new ScriptedPrompter());
        project.SaveLicense(project.Sign("free", issued, issued.AddDays(365)));
        project.Host.BitFabric.Online = true;

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "computer's date, 22 October 2026");
        Assert.DoesNotContain("https://app.bitfabric.co/license?", project.Host.Output, "A new license would be dated later still.");
        Assert.IsEmpty(project.Host.BitFabric.Requests);
    }

    [TestMethod]
    public async Task BitLicense_Should_SaveALicenseThatIsTheProjects()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        var license = project.Sign("free", issued, issued.AddDays(365), holder: "Jane Doe");

        Assert.AreEqual(0, await project.Host.RunAsync("license", license), project.Host.Output);
        Assert.AreEqual(license, project.ReadBitJson()["license"]?.GetValue<string>());
        StringAssert.Contains(project.Host.FlatOutput, "Commit bit.json, so your team and CI have it too.");

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
    }

    [TestMethod]
    public async Task BitLicense_Should_RefuseOneThatIsntTheProjects_AndLeaveBitJsonAlone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        var before = File.ReadAllText(project.BitJsonPath);

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync("license", project.Host.BitFabric.Sign(Guid.NewGuid(), project.FirstCommit, "free", issued, issued.AddDays(365))), project.Host.Output);
        Assert.AreEqual(before, File.ReadAllText(project.BitJsonPath));
    }

    /// <summary>A bit.json that lost its projectId gets it back from the project's own license, given or already there.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitLicense_Should_TakeTheIdFromTheProjectsLicense_WhenBitJsonHasNone(bool given)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        var license = project.Sign("free", issued, issued.AddDays(365));
        File.WriteAllText(project.BitJsonPath, given ? """{ "name": "Contoso" }""" : $$"""{ "name": "Contoso", "license": "{{license}}" }""");
        project.WriteDocsMcpSettings();

        Assert.AreEqual(0, await project.Host.RunAsync(given ? ["license", license] : ["license"]), project.Host.Output);
        Assert.AreEqual($"{project.Id:D}", project.ReadBitJson()["projectId"]?.GetValue<string>());
        Assert.AreEqual(license, project.ReadBitJson()["license"]?.GetValue<string>());
        StringAssert.Contains(File.ReadAllText(Path.Combine(project.Directory, ".mcp.json")), $"/public-mcp?project={project.Id:D}\"");
    }

    [TestMethod]
    public async Task BitLicense_Should_LeaveBitJsonAlone_WhenItRefusesALicenseAndThereIsNoId()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        const string bitJson = """{ "name": "Contoso" }""";
        File.WriteAllText(project.BitJsonPath, bitJson);

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync("license", "not-a-license"), project.Host.Output);
        Assert.AreEqual(bitJson, File.ReadAllText(project.BitJsonPath));
    }

    /// <summary>The trial bit new asked for in vain, offline for example, comes from bit license.</summary>
    [TestMethod]
    public async Task BitLicense_Should_GetTheTrialOfAProjectThatHasNone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        project.Host.BitFabric.Online = true;
        project.Host.BitFabric.TrialsIssued = issued;

        Assert.AreEqual(0, await project.Host.RunAsync("license"), project.Host.Output);
        Assert.AreEqual("trial", ProjectLicense.Verify(project.ReadBitJson()["license"]?.GetValue<string>(), [project.Host.BitFabric.PublicKey])?.Plan);
        StringAssert.Contains(project.Host.FlatOutput, "Commit bit.json, so your team and CI have it too.");
        Assert.HasCount(1, project.Host.BitFabric.Requests);
    }

    [TestMethod]
    [DataRow(null, "bit Fabric gave no trial.")]
    [DataRow(RepositoryHadItsTrial, RepositoryHadItsTrial)]
    [DataRow(ProjectHasItsLicense, ProjectHasItsLicense)]
    public async Task BitLicense_Should_SayWhyThereIsNoTrial_AndGiveTheLink(string? refusal, string said)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        project.Host.BitFabric.Online = refusal is not null;
        project.Host.BitFabric.TrialRefusal = refusal;

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync("license"), project.Host.Output);
        StringAssert.Contains(project.Host.Output, said);
        StringAssert.Contains(project.Host.Output, $"https://app.bitfabric.co/license?project=Contoso&id={project.Id:D}&commit={project.FirstCommit}&cli=");
        Assert.IsNull(project.ReadBitJson()["license"]);
    }

    [TestMethod]
    public async Task BitLicenseAlone_Should_ShowTheLicenseAndTheLink()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        project.SaveLicense(project.Sign("trial", issued, issued.AddDays(30)));

        Assert.AreEqual(0, await project.Host.RunAsync("license"), project.Host.Output);
        StringAssert.Contains(project.Host.Output, $"https://app.bitfabric.co/license?project=Contoso&id={project.Id:D}&commit={project.FirstCommit}&cli=");
        Assert.DoesNotContain("Renew", project.Host.Output, "A trial isn't renewed: the link gets the project its license.");
    }

    /// <summary>At a terminal, bit waits for the license the link's page issues, saves it, and the command goes on.</summary>
    [TestMethod]
    public async Task AWaitingBit_Should_SaveTheLicenseIssuedForItsCode_AndGoOn()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(prompter: new ScriptedPrompter());
        var license = project.Sign("free", issued, issued.AddDays(365));
        project.Host.BitFabric.Online = true;
        project.Host.BitFabric.NextClaim = license;

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
        Assert.AreEqual(license, project.ReadBitJson()["license"]?.GetValue<string>());

        var code = System.Text.RegularExpressions.Regex.Match(project.Host.Output, "&code=([A-Za-z0-9_-]+)").Groups[1].Value;
        Assert.AreEqual($"claim {code}", project.Host.BitFabric.Requests.Single(), "It asks with the code of the link it printed.");
        StringAssert.Contains(project.Host.FlatOutput, "Sign in or create an account there.");
        StringAssert.Contains(project.Host.FlatOutput, "Commit bit.json, so your team and CI have it too.");
    }

    [TestMethod]
    public async Task AWaitingBit_Should_KeepWhatChangedInBitJsonMeanwhile()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(prompter: new ScriptedPrompter());
        var license = project.Sign("free", issued, issued.AddDays(365));
        project.Host.BitFabric.Online = true;
        project.Host.BitFabric.OnClaim = () =>
        {
            project.Host.BitFabric.OnClaim = null;

            var bitJson = project.ReadBitJson();
            bitJson["cli"] = new JsonObject { ["version"] = "12.0.0" };
            File.WriteAllText(project.BitJsonPath, bitJson.ToJsonString());
            project.Host.BitFabric.OnClaim = () => project.Host.BitFabric.NextClaim = license;
        };

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
        Assert.AreEqual(license, project.ReadBitJson()["license"]?.GetValue<string>());
        Assert.AreEqual("12.0.0", project.ReadBitJson()["cli"]?["version"]?.GetValue<string>());
    }

    /// <summary>A new run has another code, so running the command again doesn't fetch a license issued for this one's.</summary>
    [TestMethod]
    public async Task AWaitThatRanOut_Should_SayHowToSaveTheLicense()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(prompter: new ScriptedPrompter());
        project.Host.Services.License.WaitLimit = TimeSpan.Zero;

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.FlatOutput, "bit license <license>");
        StringAssert.Contains(project.Host.FlatOutput, "app.bitfabric.co/licenses");
        Assert.DoesNotContain("Run the command again", project.Host.FlatOutput);
    }

    /// <summary>The banner is drawn again as the wait ends, so by then it mustn't say that bit waits.</summary>
    [TestMethod]
    public async Task TheVsCodePagesWait_Should_BeOver_WhenItSaysHowItEnded()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(31));
        project.SaveLicense(project.Sign("trial", issued, issued.AddDays(30)));
        var cli = project.Host.Services;
        cli.License.WaitLimit = TimeSpan.Zero;
        using var license = new Extension.ExtensionLicense(cli, new Extension.ExtensionProject(cli, project.Directory));
        var ended = new TaskCompletionSource<(Extension.LicenseWait Outcome, bool IsWaiting)>();
        license.Changed += outcome =>
        {
            if (outcome is { } how)
            {
                ended.TrySetResult((how, license.IsWaiting));
            }
        };

        license.WaitForLicense();

        Assert.AreEqual((Extension.LicenseWait.NoneCame, false), await ended.Task.WaitAsync(TimeSpan.FromSeconds(60), TestContext.CancellationToken));
    }

    /// <summary>With no link that would help, the page still says why bit's commands stop.</summary>
    [TestMethod]
    public async Task TheVsCodePagesNotice_Should_HaveNoLink_WhenALicenseWouldntHelp()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(-10));
        project.SaveLicense(project.Sign("free", issued, issued.AddDays(365)));
        var cli = project.Host.Services;
        using var license = new Extension.ExtensionLicense(cli, new Extension.ExtensionProject(cli, project.Directory));

        await license.RefreshAsync();

        Assert.AreEqual(Extension.LicenseNoticeKind.NoLicense, license.Notice?.Kind);
        Assert.IsNull(license.Notice!.Link);
        StringAssert.Contains(license.Notice.Reason, "computer's date");
    }

    [TestMethod]
    public async Task InCI_Bit_Should_OnlyPrintTheLink()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(prompter: new ScriptedPrompter(), variables: new() { ["GITHUB_ACTIONS"] = "true" });
        project.Host.BitFabric.Online = true;
        project.Host.BitFabric.NextClaim = project.Sign("free", issued, issued.AddDays(365));

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.Output, "https://app.bitfabric.co/license?");
        Assert.DoesNotContain("&code=", project.Host.Output, "Nothing here waits for the license with it.");
        Assert.IsEmpty(project.Host.BitFabric.Requests);
        Assert.IsNull(project.ReadBitJson()["license"]);
    }

    [TestMethod]
    [DataRow("telemetry")]
    [DataRow("--version")]
    [DataRow("diff", "--help")]
    [DataRow("license", "--help")]
    public async Task Commands_Should_NeverCheck_WhenTheyWorkOnNoProject(params string[] command)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();

        Assert.AreEqual(0, await project.Host.RunAsync(command), project.Host.Output);
    }

    [TestMethod]
    public async Task AFolderWithoutBitJson_Should_HaveNothingToCheck()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        File.Delete(project.BitJsonPath);

        await project.Host.RunAsync(aCommand);

        Assert.DoesNotContain("license", project.Host.Output);
    }

    /// <summary>Deleting projectId from bit.json doesn't turn the check off.</summary>
    [TestMethod]
    public async Task AProjectOnTheFirstLicensedTemplateWithoutAnId_Should_Stop_UntilBitLicenseGivesItOne()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        const string bitJson = """{ "template": "bit-bp", "version": "11.0.0-pre-24", "name": "Contoso" }""";
        File.WriteAllText(project.BitJsonPath, bitJson);

        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
        StringAssert.Contains(project.Host.FlatOutput, "bit license");
        Assert.AreEqual(bitJson, File.ReadAllText(project.BitJsonPath), "Only bit license writes the id.");

        project.WriteDocsMcpSettings();
        await project.Host.RunAsync("license");

        var id = Guid.Parse(project.ReadBitJson()["projectId"]!.GetValue<string>());
        StringAssert.Contains(project.Host.Output, $"https://app.bitfabric.co/license?project=Contoso&id={id:D}&commit=");
        StringAssert.Contains(File.ReadAllText(Path.Combine(project.Directory, ".mcp.json")), $"/public-mcp?project={id:D}\"", "The documentation server knows the project by its id.");
    }

    /// <summary>A project made before licenses never had an id.</summary>
    [TestMethod]
    [DataRow("11.0.0-pre-22")]
    [DataRow("10.4.0")]
    public async Task AProjectOnAnOlderTemplate_Should_HaveNothingToCheck(string version)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        File.WriteAllText(project.BitJsonPath, $$"""{ "template": "bit-bp", "version": "{{version}}", "name": "Contoso" }""");

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
        Assert.DoesNotContain("license", project.Host.Output);
    }

    /// <summary>bit Boilerplate's own source, which CI runs bit setup on: the template's bit.json, without an id.</summary>
    [TestMethod]
    public async Task TheTemplatesOwnFolder_Should_HaveNothingToCheck()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync();
        File.WriteAllText(project.BitJsonPath, """{ "template": "bit-bp", "version": "11.0.0-pre-24", "name": "Boilerplate" }""");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(project.Directory, ".template.config")).FullName, "template.json"), "{}");

        Assert.AreEqual(CommandRan, await project.Host.RunAsync(aCommand), project.Host.Output);
        Assert.DoesNotContain("license", project.Host.Output);
    }

    [TestMethod]
    public void ARelease_Should_AcceptBitFabricsProductionKeyAlone()
    {
#if DEBUG
        CollectionAssert.AreEqual(LicenseKeys.Production.Append(LicenseKeys.Test).ToArray(), LicenseKeys.Accepted.ToArray());
#else
        CollectionAssert.AreEqual(LicenseKeys.Production, LicenseKeys.Accepted.ToArray());
#endif
    }

    /// <summary>A key pasted in part, or a private one, would fail here rather than in every project.</summary>
    [TestMethod]
    public void EveryAcceptedKey_Should_BeAPublicKeyOfItsOwn()
    {
        foreach (var key in LicenseKeys.Accepted)
        {
            using var ecdsa = System.Security.Cryptography.ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
            Assert.AreEqual(256, ecdsa.KeySize);
        }

        Assert.HasCount(LicenseKeys.Accepted.Count, LicenseKeys.Accepted.Distinct());
    }

    [TestMethod]
    public async Task BitNew_Should_NameTheProject_AskForItsTrial_AndPutItsIdOnTheDocsMcpAddress()
    {
        using var host = new TestHost(HostOs.Linux);
        host.BitFabric.Online = true;
        host.Services.License.PublicKeys = [host.BitFabric.PublicKey];
        const string firstCommit = "0123456789abcdef0123456789abcdef01234567";
        string? committedBitJson = null;

        GeneratesAProject(host);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("git", "rev-list --max-parents=0 HEAD", 0, firstCommit);
        host.Runner.On("git", "commit -q -m Create", spec =>
        {
            committedBitJson = File.ReadAllText(Path.Combine(spec.WorkingDirectory!, "bit.json"));
            return new ProcessResult { ExitCode = 0 };
        });

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--yes", "--no-setup", "--no-trust"), host.Output);

        var directory = Path.Combine(host.WorkingDirectory, "Contoso");
        var bitJson = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "bit.json")))!.AsObject();
        var id = Guid.Parse(bitJson["projectId"]!.GetValue<string>());

        StringAssert.Contains(committedBitJson, $"\"projectId\": \"{id:D}\"", "The first commit has the project's id.");
        Assert.AreNotEqual(Guid.Parse("11111111-1111-1111-1111-111111111111"), id, "Each project gets an id of its own, whatever the template's bit.json says.");
        Assert.AreEqual("11.0.0", bitJson["version"]!.GetValue<string>(), "The rest of bit.json is as it was.");

        using var trial = JsonDocument.Parse(host.BitFabric.Requests.Single());
        Assert.AreEqual(id.ToString("D"), trial.RootElement.GetProperty("project").GetString());
        Assert.AreEqual("Contoso", trial.RootElement.GetProperty("name").GetString());
        Assert.AreEqual(firstCommit, trial.RootElement.GetProperty("commit").GetString());

        var license = ProjectLicense.Verify(bitJson["license"]!.GetValue<string>(), [host.BitFabric.PublicKey]);
        Assert.IsNotNull(license);
        Assert.AreEqual(id, license.Project);
        Assert.AreEqual("trial", license.Plan);
        Assert.IsTrue(host.Runner.Calls.Any(call => call.FileName is "git" && call.Arguments.FirstOrDefault() is "commit" && Path.GetFileName(call.Arguments[^1]) is "bit.json"), "The trial is committed.");

        StringAssert.Contains(File.ReadAllText(Path.Combine(directory, ".mcp.json")), $"https://api.bitfabric.co/public-mcp?project={id:D}\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(directory, ".mcp.json")), "https://test.example.com/dev-mcp\"", "Only the public MCP server's address names the project.");
        StringAssert.Contains(File.ReadAllText(Path.Combine(directory, ".codex", "config.toml")), $"https://api.bitfabric.co/public-mcp?project={id:D}\"");
    }

    [TestMethod]
    public async Task BitNewOffline_Should_FinishWithOneLine_AndLeaveTheProjectUnlicensed()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("dotnet", "new bit-bp", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var directory = Directory.CreateDirectory(arguments[arguments.IndexOf("--output") + 1]).FullName;

            NewWorkflowTests.WriteProject(directory, "Contoso");
            File.WriteAllText(Path.Combine(directory, "bit.json"), """{ "name": "Contoso" }""");

            return new ProcessResult { ExitCode = 0 };
        });
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("git", "rev-list --max-parents=0 HEAD", 0, "0123456789abcdef0123456789abcdef01234567");
        host.Out.Profile.Width = 80;

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--yes", "--no-setup", "--no-trust"), host.Output);

        var bitJson = JsonNode.Parse(File.ReadAllText(Path.Combine(host.WorkingDirectory, "Contoso", "bit.json")))!.AsObject();
        Assert.IsTrue(Guid.TryParse(bitJson["projectId"]?.GetValue<string>(), out _));
        Assert.IsNull(bitJson["license"]);
        StringAssert.Contains(host.Out.Output, "run bit license ", "An 80-column terminal has room for the command.");
    }

    /// <summary>A second app in a repository whose first commit has had its trial, for example.</summary>
    [TestMethod]
    public async Task BitNewRefusedATrial_Should_SayWhyInBitFabricsWords()
    {
        using var host = new TestHost(HostOs.Linux);
        host.BitFabric.Online = true;
        host.BitFabric.TrialRefusal = RepositoryHadItsTrial;

        GeneratesAProject(host);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 0, host.WorkingDirectory);
        host.Runner.On("git", "rev-list --max-parents=0 HEAD", 0, "0123456789abcdef0123456789abcdef01234567");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--yes", "--no-setup", "--no-trust"), host.Output);
        StringAssert.Contains(host.FlatOutput, host.BitFabric.TrialRefusal);
        Assert.DoesNotContain("didn't answer", host.FlatOutput);
    }

    [TestMethod]
    public async Task BitNewWithAProjectId_Should_GiveTheProjectThatId_InBitJsonAndTheDocsMcpAddress()
    {
        using var host = new TestHost(HostOs.Linux);
        host.BitFabric.Online = true;
        host.Services.License.PublicKeys = [host.BitFabric.PublicKey];
        var given = Guid.Parse("5c3e1d0a-8b7f-4e2a-9d61-2f4b8a7c0e13");

        GeneratesAProject(host);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("git", "rev-list --max-parents=0 HEAD", 0, "0123456789abcdef0123456789abcdef01234567");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--project-id", $"{given:D}", "--yes", "--no-setup", "--no-trust"), host.Output);

        var directory = Path.Combine(host.WorkingDirectory, "Contoso");
        var bitJson = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "bit.json")))!.AsObject();

        Assert.AreEqual($"{given:D}", bitJson["projectId"]!.GetValue<string>());
        StringAssert.Contains(File.ReadAllText(Path.Combine(directory, ".mcp.json")), $"https://api.bitfabric.co/public-mcp?project={given:D}\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(directory, ".codex", "config.toml")), $"https://api.bitfabric.co/public-mcp?project={given:D}\"");

        using var trial = JsonDocument.Parse(host.BitFabric.Requests.Single());
        Assert.AreEqual($"{given:D}", trial.RootElement.GetProperty("project").GetString(), "Its trial is asked for that id, as for any other.");
    }

    [TestMethod]
    [DataRow("not-a-guid")]
    [DataRow("5c3e1d0a-8b7f-4e2a-9d61")]
    [DataRow("00000000-0000-0000-0000-000000000000")]
    [DataRow("")]
    public async Task BitNewWithAMalformedProjectId_Should_Refuse_BeforeCreatingAnything(string given)
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--project-id", given, "--yes", "--no-setup", "--no-trust"), host.Output);
        Assert.IsFalse(host.Runner.Calls.Any(call => call.FileName is "dotnet"), "Nothing ran.");
        Assert.IsFalse(Directory.Exists(Path.Combine(host.WorkingDirectory, "Contoso")));
    }

    /// <summary>
    /// The trial request names the CI bit runs in, which bit Fabric only keeps out of its figures: the trial bit gets and
    /// saves is the same in CI as outside it.
    /// </summary>
    [TestMethod]
    [DataRow(null, null)]
    [DataRow("GITHUB_ACTIONS", "true")]
    [DataRow("TF_BUILD", "True")]
    [DataRow("CI", "true")]
    public async Task BitNewsTrialRequest_Should_NameTheCi_OnlyInCi(string? variable, string? value)
    {
        using var host = new TestHost(HostOs.Linux, variables: variable is null ? null : new Dictionary<string, string> { [variable] = value! });
        host.BitFabric.Online = true;
        host.Services.License.PublicKeys = [host.BitFabric.PublicKey];

        GeneratesAProject(host);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("git", "rev-list --max-parents=0 HEAD", 0, "0123456789abcdef0123456789abcdef01234567");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--yes", "--no-setup", "--no-trust"), host.Output);

        using var trial = JsonDocument.Parse(host.BitFabric.Requests.Single());
        Assert.AreEqual(variable is not null, trial.RootElement.TryGetProperty("ci", out _));

        var bitJson = JsonNode.Parse(File.ReadAllText(Path.Combine(host.WorkingDirectory, "Contoso", "bit.json")))!.AsObject();
        var license = ProjectLicense.Verify(bitJson["license"]?.GetValue<string>(), [host.BitFabric.PublicKey]);
        Assert.IsNotNull(license);
        Assert.AreEqual("trial", license.Plan);
    }

    /// <summary>
    /// The template options a project was made with go along with its trial unless telemetry is off, and
    /// never a free-text option: an address could name the person behind it. The trial is the same either way.
    /// </summary>
    [TestMethod]
    [DataRow(null, true)]
    [DataRow("all", true)]
    [DataRow("errors", false)]
    [DataRow("off", false)]
    [DataRow("log", true)]
    public async Task BitNewsTrialRequest_Should_CarryTheTemplateOptions_UnlessTelemetryIsOff(string? telemetry, bool carries)
    {
        using var host = new TestHost(HostOs.Linux, variables: telemetry is null ? null : new Dictionary<string, string> { ["BIT_CLI_TELEMETRY"] = telemetry });
        host.BitFabric.Online = true;
        host.Services.License.PublicKeys = [host.BitFabric.PublicKey];

        GeneratesAProject(host);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("git", "rev-list --max-parents=0 HEAD", 0, "0123456789abcdef0123456789abcdef01234567");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--database", "PostgreSQL", "--yes", "--no-setup", "--no-trust"), host.Output);

        using var trial = JsonDocument.Parse(host.BitFabric.Requests.Single());
        Assert.AreEqual(carries, trial.RootElement.TryGetProperty("options", out var options), trial.RootElement.ToString());
        Assert.AreEqual(BuildInfo.Version, trial.RootElement.GetProperty("cliVersion").GetString(), "The versions go at every telemetry level.");
        Assert.AreEqual("11.0.0", trial.RootElement.GetProperty("templateVersion").GetString());

        if (carries)
        {
            Assert.AreEqual("PostgreSQL", options.GetProperty("database").GetString(), "A picked option is sent as picked.");
            Assert.IsTrue(options.TryGetProperty("aspire", out _), "An option left at its default is sent too.");
            Assert.IsFalse(options.TryGetProperty("apiServerUrl", out _), "A free-text option isn't.");
        }
    }

    /// <summary>The check doesn't look at whether it runs in CI: a trial that has ended stops a command there too.</summary>
    [TestMethod]
    [DataRow(null, null)]
    [DataRow("GITHUB_ACTIONS", "true")]
    [DataRow("TF_BUILD", "True")]
    [DataRow("CI", "true")]
    public async Task ATrialThatHasEnded_Should_StopTheCommand_InCiAsOutside(string? variable, string? value)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var project = await LicensedProject.CreateAsync(now: issued.AddDays(30).AddHours(1), variables: variable is null ? null : new() { [variable] = value! });
        project.SaveLicense(project.Sign("trial", issued, issued.AddDays(30)));

        Assert.AreEqual(variable is not null, project.Host.Environment.IsCI);
        Assert.AreEqual(CliApp.ExitFailed, await project.Host.RunAsync(aCommand), project.Host.Output);
    }

    /// <summary>
    /// --project-id with the id of a project someone else made: bit Fabric answers with that project's trial, which names
    /// that project's first commit, not this repository's, so bit doesn't keep it, and this project has no license. Putting
    /// that trial in bit.json by hand gives nothing either.
    /// </summary>
    [TestMethod]
    public async Task BitNewWithSomeoneElsesId_Should_GetNoLicense_AndItsCommandsStop()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath());
        using var identity = new GitIdentity(host.Root);
        var theirs = Guid.NewGuid();
        var theirTrial = host.BitFabric.Sign(theirs, "0123456789abcdef0123456789abcdef01234567", "trial", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(29));
        host.BitFabric.Online = true;
        host.BitFabric.Trials[theirs] = theirTrial;
        host.Services.License.PublicKeys = [host.BitFabric.PublicKey];

        GeneratesAProject(host);
        RunsGitForReal(host);

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", NewWorkflowTests.FakeTemplatePackage(host), "--project-id", $"{theirs:D}", "--yes", "--no-setup", "--no-trust"), host.Output);

        var directory = Path.Combine(host.WorkingDirectory, "Contoso");
        var bitJsonPath = Path.Combine(directory, "bit.json");
        var bitJson = JsonNode.Parse(File.ReadAllText(bitJsonPath))!.AsObject();

        Assert.AreEqual($"{theirs:D}", bitJson["projectId"]!.GetValue<string>());
        Assert.IsNull(bitJson["license"], "bit doesn't keep a trial that names another first commit.");

        host.Services.License.ChecksCommands = true;

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync([.. aCommand, "--project", directory]), host.Output);
        StringAssert.Contains(host.Output, $"https://app.bitfabric.co/license?project=Contoso&id={theirs:D}&commit=");

        bitJson["license"] = theirTrial;
        File.WriteAllText(bitJsonPath, bitJson.ToJsonString());

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync([.. aCommand, "--project", directory]), host.Output);
    }

    /// <summary>
    /// A demo of the template starts its repository with an empty commit that is the same in every run, and its id isn't a
    /// secret, so anyone can make that first commit and that bit.json. Without the demo's license, that repository is a
    /// project with no license, whose commands stop.
    /// </summary>
    [TestMethod]
    public async Task AReproducedFirstCommit_WithoutTheLicense_Should_Stop()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        var demoId = Guid.NewGuid();
        using var demo = await LicensedProject.CreateAsync(id: demoId, reproducibleFirstCommit: true);
        using var reproduced = await LicensedProject.CreateAsync(id: demoId, reproducibleFirstCommit: true);
        reproduced.Host.Services.License.PublicKeys = [demo.Host.BitFabric.PublicKey];

        Assert.AreEqual(demo.FirstCommit, reproduced.FirstCommit, "Anyone can make the same first commit.");

        demo.SaveLicense(demo.Sign("free", issued, issued.AddDays(365)));
        Assert.AreEqual(CommandRan, await demo.Host.RunAsync(aCommand), demo.Host.Output);

        Assert.AreEqual(CliApp.ExitFailed, await reproduced.Host.RunAsync(aCommand), reproduced.Host.Output);
        StringAssert.Contains(reproduced.Host.Output, $"https://app.bitfabric.co/license?project=Contoso&id={demoId:D}&commit={reproduced.FirstCommit}&cli=");
    }

    /// <summary>
    /// bit new's <c>dotnet new</c>, as the fake runner answers it: the project, with the template's bit.json and its id, which
    /// bit new replaces, and the public MCP server's address in two AI tools' settings.
    /// </summary>
    private static void GeneratesAProject(TestHost host)
    {
        host.Runner.On("dotnet", "new bit-bp", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var directory = Directory.CreateDirectory(arguments[arguments.IndexOf("--output") + 1]).FullName;

            NewWorkflowTests.WriteProject(directory, "Contoso");
            File.WriteAllText(Path.Combine(directory, "bit.json"), """
                {
                    "template": "bit-bp",
                    "version": "11.0.0",
                    "name": "Contoso",
                    "projectId": "11111111-1111-1111-1111-111111111111",
                    "options": {
                        "database": "Sqlite"
                    }
                }
                """);
            File.WriteAllText(Path.Combine(directory, ".mcp.json"), """{ "mcpServers": { "bitplatform": { "type": "http", "url": "https://api.bitfabric.co/public-mcp" }, "dev-mcp-test": { "type": "http", "url": "https://test.example.com/dev-mcp" } } }""");
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(directory, ".codex")).FullName, "config.toml"), "[mcp_servers.bitplatform]\nurl = \"https://api.bitfabric.co/public-mcp?project=old\"\n");

            return new ProcessResult { ExitCode = 0 };
        });
    }

    /// <summary>The fake runner runs git for real, so bit new makes a real repository, whose first commit the check looks for.</summary>
    private static void RunsGitForReal(TestHost host)
    {
        var git = new ProcessRunner(host.Environment, CliLog.None);

        host.Runner.Executables["git"] = "git";
        host.Runner.OnAsync("git", "", git.RunAsync);
    }

    /// <summary>A git repository with a first commit, a bit.json with the project's id, and bit checking its license.</summary>
    private sealed class LicensedProject : IDisposable
    {
        private readonly GitIdentity identity;

        private readonly ProcessRunner runner;

        private LicensedProject(TestHost host, GitIdentity identity)
        {
            Host = host;
            this.identity = identity;
            runner = new ProcessRunner(host.Environment, CliLog.None);
        }

        public TestHost Host { get; }

        public string Directory => Host.WorkingDirectory;

        public string BitJsonPath => Path.Combine(Directory, "bit.json");

        public Guid Id { get; private set; }

        public string FirstCommit { get; private set; } = "";

        /// <param name="reproducibleFirstCommit">
        /// Starts the history with an empty commit that is the same in every repository it's made in, as the template's demo
        /// workflows do (See .github/actions/new-demo-project), with the project's files in the second commit.
        /// </param>
        public static async Task<LicensedProject> CreateAsync(Guid? id = null, DateTimeOffset? now = null, IPrompter? prompter = null, Dictionary<string, string>? variables = null, bool reproducibleFirstCommit = false)
        {
            var project = Start(now, prompter, variables);

            await project.GitAsync("init", "-q", "-b", "main");

            if (reproducibleFirstCommit)
            {
                await project.runner.RunAsync(new ProcessSpec
                {
                    FileName = "git",
                    Arguments = ["commit", "-q", "--allow-empty", "-m", "The demo's root"],
                    WorkingDirectory = project.Directory,
                    Environment = new Dictionary<string, string?>
                    {
                        ["GIT_AUTHOR_NAME"] = "bit Fabric",
                        ["GIT_AUTHOR_EMAIL"] = "noreply@bitfabric.co",
                        ["GIT_AUTHOR_DATE"] = "2026-11-26T00:00:00Z",
                        ["GIT_COMMITTER_NAME"] = "bit Fabric",
                        ["GIT_COMMITTER_EMAIL"] = "noreply@bitfabric.co",
                        ["GIT_COMMITTER_DATE"] = "2026-11-26T00:00:00Z"
                    }
                });
            }

            File.WriteAllText(project.BitJsonPath, $$"""
                {
                    "template": "bit-bp",
                    "name": "Contoso",
                    "projectId": "{{id ?? Guid.NewGuid():D}}"
                }
                """);
            // Two projects made the same second from the same files would share their first commit.
            File.WriteAllText(Path.Combine(project.Directory, "README.md"), $"Contoso {Guid.NewGuid():N}");
            await project.GitAsync("add", "-A");
            await project.GitAsync("commit", "-q", "-m", "Create Contoso with bit new");
            await project.ReadAsync();

            return project;
        }

        public static async Task<LicensedProject> CloneAsync(LicensedProject original, int depth, IPrompter? prompter = null)
        {
            var project = Start(null, prompter, null);

            System.IO.Directory.Delete(project.Directory);
            await project.GitAsync("clone", "-q", "--depth", $"{depth}", new Uri(original.Directory).AbsoluteUri, project.Directory);
            await project.ReadAsync();

            return project;
        }

        private static LicensedProject Start(DateTimeOffset? now, IPrompter? prompter, Dictionary<string, string>? variables)
        {
            var allVariables = GitIdentity.RealPath();

            foreach (var (key, value) in variables ?? [])
            {
                allVariables[key] = value;
            }

            var host = new TestHost(variables: allVariables, prompter: prompter, realProcesses: true, checksLicenses: true);
            host.Services.License.PublicKeys = [host.BitFabric.PublicKey];
            host.Services.License.Clock = new Clock(now ?? issued.AddDays(1));
            host.Services.License.PollInterval = TimeSpan.FromMilliseconds(10);
            host.Services.License.WaitLimit = TimeSpan.FromSeconds(30);

            return new LicensedProject(host, new GitIdentity(host.Root));
        }

        private async Task ReadAsync()
        {
            Id = Guid.Parse(ReadBitJson()["projectId"]!.GetValue<string>());
            FirstCommit = (await GitAsync("rev-list", "--max-parents=0", "HEAD")).OutputLines.Last().Trim();
        }

        public string Sign(string plan, DateTimeOffset from, DateTimeOffset until, string holder = "")
            => Host.BitFabric.Sign(Id, FirstCommit, plan, from, until, holder: holder);

        public void SaveLicense(string license)
        {
            var bitJson = ReadBitJson();
            bitJson["license"] = license;
            File.WriteAllText(BitJsonPath, bitJson.ToJsonString());
        }

        /// <summary>Takes the project out of its repository, as a downloaded ZIP of it is.</summary>
        public void LoseGitFolder() => System.IO.Directory.Move(Path.Combine(Directory, ".git"), Path.Combine(Host.Root, "lost.git"));

        /// <summary>An AI tool's settings with the public MCP server's address, which names no project yet.</summary>
        public void WriteDocsMcpSettings() => File.WriteAllText(Path.Combine(Directory, ".mcp.json"), """{ "mcpServers": { "bitplatform": { "type": "http", "url": "https://api.bitfabric.co/public-mcp" } } }""");

        public JsonObject ReadBitJson() => JsonNode.Parse(File.ReadAllText(BitJsonPath))!.AsObject();

        public Task<ProcessResult> GitAsync(params string[] arguments)
            => runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = System.IO.Directory.Exists(Directory) ? Directory : Host.Root });

        public void Dispose()
        {
            identity.Dispose();
            Host.Dispose();
        }
    }

    private sealed class Clock(DateTimeOffset now, TimeZoneInfo? zone = null) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => zone ?? TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
