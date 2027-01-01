using System.IO.Pipes;
using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class ProcessRunnerTests
{
    [TestMethod]
    public void Attempt_Should_SayWhereAndWithWhatButNotTheStandardInput()
    {
        var spec = new ProcessSpec
        {
            FileName = "gh",
            Arguments = ["secret", "set", "APP_CERTIFICATE", "--repo", "contoso/shop"],
            WorkingDirectory = "/src/shop",
            Environment = new Dictionary<string, string?> { ["DOTNET_NOLOGO"] = "1", ["GIT_CONFIG_COUNT"] = "2", ["ANDROID_HOME"] = "/opt/android", ["JAVA_HOME"] = null },
            StandardInput = "-----BEGIN CERTIFICATE-----"
        };

        StringAssert.Contains(spec.Attempt, "/src/shop");
        StringAssert.Contains(spec.Attempt, "ANDROID_HOME=/opt/android");
        StringAssert.Contains(spec.Attempt, "gh secret set APP_CERTIFICATE --repo contoso/shop");
        Assert.DoesNotContain("CERTIFICATE-----", spec.Attempt);
    }

    [TestMethod]
    public async Task AMissingCommand_Should_BeReportedAsNotFound()
    {
        var runner = new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None);

        var result = await runner.RunAsync(new ProcessSpec { FileName = "bit-cli-no-such-command-4f1d" });

        Assert.IsTrue(result.NotFound);
        Assert.IsFalse(result.Succeeded);
    }

    [TestMethod]
    public async Task OutputAndExitCode_Should_BeCaptured()
    {
        var runner = new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None);
        var lines = new List<string>();

        var result = await runner.RunAsync(new ProcessSpec { FileName = "dotnet", Arguments = ["--version"], OnOutputLine = lines.Add });

        Assert.IsTrue(result.Succeeded, result.Output);
        Assert.IsNotNull(Bit.Cli.Tools.ToolCatalog.ParseVersion(result.Output));
        Assert.IsNotEmpty(lines);
    }

    [TestMethod]
    [DataRow(0, "answer")]
    [DataRow(3, "answer\nwarning: look")]
    public async Task AWarningOfGit_Should_NotBeReadAsItsAnswer(int exitCode, string output)
    {
        var runner = new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None);

        var result = await runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["-c", $"alias.say=!echo 'warning: look' >&2; echo answer; exit {exitCode}", "say"] });

        Assert.AreEqual(exitCode, result.ExitCode, result.Output);
        Assert.AreEqual(output, string.Join('\n', result.OutputLines));
    }

    [TestMethod]
    public async Task ALongOutput_Should_KeepItsStartAndItsEnd()
    {
        // dotnet ef --verbose writes more than bit keeps, and its errors and warnings come last
        var file = Path.GetTempFileName();

        try
        {
            var list = string.Join('\0', Enumerable.Range(1, 60_000).Select(number => $"100644 src/file {number}.cs"));
            File.WriteAllLines(file, Enumerable.Range(1, 60_000).Select(line => $"verbose: line {line} of the build").Prepend(list).Append("warn: the last line"));
            var spec = OperatingSystem.IsWindows() ? new ProcessSpec { FileName = "cmd.exe", Arguments = ["/d", "/c", "type", file] } : new ProcessSpec { FileName = "cat", Arguments = [file] };

            var result = await new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).RunAsync(spec);

            Assert.AreEqual(list, result.OutputLines.First());
            Assert.AreEqual("warn: the last line", result.OutputLines.Last());
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void ColoredOutput_Should_ShowAsPlainTextNextToTheSpinner()
    {
        Assert.AreEqual("[18:02] Compiled App.razor.scss to App.razor.css.", CliConsole.PlainText("\u001b[90m[18:02] \u001b[32mCompiled App.razor.scss to App.razor.css.\u001b[0m"));
        Assert.AreEqual("Restored 2 projects", CliConsole.PlainText("\u001b]0;dotnet\u0007Restored\t2 projects\u001b[K"));
    }

    [TestMethod]
    public async Task ACommandThatTakesTooLong_Should_BeStopped()
    {
        var runner = new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None);
        var spec = OperatingSystem.IsWindows()
            ? new ProcessSpec { FileName = "powershell.exe", Arguments = ["-NoProfile", "-Command", "Start-Sleep -Seconds 30"], Timeout = TimeSpan.FromSeconds(1) }
            : new ProcessSpec { FileName = "sleep", Arguments = ["30"], Timeout = TimeSpan.FromSeconds(1) };

        var started = DateTime.UtcNow;
        var result = await runner.RunAsync(spec);

        Assert.IsTrue(result.TimedOut);
        Assert.IsLessThan(TimeSpan.FromSeconds(20), DateTime.UtcNow - started);
    }

    [TestMethod]
    public async Task ABatchFile_Should_ReceiveSpecialCharactersAsTyped()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        var directory = Directory.CreateTempSubdirectory("bit-cli-cmd-").FullName;
        File.WriteAllText(Path.Combine(directory, "print.ps1"), "foreach ($a in $args) { [Console]::Out.WriteLine($a) }");
        File.WriteAllText(Path.Combine(directory, "shim.cmd"), "@\"%SystemRoot%\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\" -NoProfile -File \"%~dp0print.ps1\" %*\r\n");
        string[] arguments = [@"C:\R&D\Shop", "a b", "x^y", "100%", "%PATH%", "(paren)", "semi;colon", "A&B (1)"];
        var runner = new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None);

        var result = await runner.RunAsync(new ProcessSpec { FileName = Path.Combine(directory, "shim.cmd"), Arguments = arguments });

        Assert.IsTrue(result.Succeeded, result.Output);
        CollectionAssert.AreEqual(arguments, result.OutputLines.ToArray(), result.Output);
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public async Task AProgram_Should_BeLookedForOnThePath()
    {
        var folder = Directory.CreateTempSubdirectory("bit-cli-tests-").FullName;
        var name = OperatingSystem.IsWindows() ? "bit-cli-stray.exe" : "bit-cli-stray";
        File.Copy(OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "whoami.exe") : "/bin/ls", Path.Combine(folder, name));
        var current = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(folder);
            var runner = new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None);

            Assert.IsTrue((await runner.RunAsync(new ProcessSpec { FileName = "bit-cli-stray" })).NotFound);
            Assert.IsFalse(runner.StartDetached(new ProcessSpec { FileName = "bit-cli-stray" }));
            Assert.IsFalse((await runner.RunAsync(new ProcessSpec { FileName = "bit-cli-stray", Environment = new Dictionary<string, string?> { ["PATH"] = folder } })).NotFound, "It brings its own PATH.");
        }
        finally
        {
            Directory.SetCurrentDirectory(current);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A pipe or an AI agent reads bit's output until nobody holds it, so a program that goes on after bit can't.</summary>
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task AProgramThatGoesOnAfterBit_Should_NotHoldItsOutput()
    {
        const int output = -11;
        using var reader = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        var before = GetStdHandle(output);

        SetStdHandle(output, reader.ClientSafePipeHandle.DangerousGetHandle());

        try
        {
            Assert.IsTrue(new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).StartDetached(new ProcessSpec { FileName = "ping", Arguments = ["-n", "10", "127.0.0.1"] }));
        }
        finally
        {
            SetStdHandle(output, before);
            reader.DisposeLocalCopyOfClientHandle();
        }

        Assert.AreEqual(-1, await Task.Run(reader.ReadByte).WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int standard);

    [DllImport("kernel32.dll")]
    private static extern bool SetStdHandle(int standard, nint handle);

    [TestMethod]
    public void Executables_Should_BeFoundOnThePath()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "" });
        var runner = new ProcessRunner(host.Environment, CliLog.None);

        Assert.IsNotNull(runner.FindExecutable("dotnet"));
        Assert.IsNull(runner.FindExecutable("bit-cli-no-such-command-4f1d"));
    }

    [TestMethod]
    public async Task ShellQuote_Should_GiveTheUsersShellBackEveryCharacter()
    {
        string[] values = ["plain", "with space", "it's", "a\"b", "$HOME, `date` and $(date)", @"C:\Program Files\dotnet", "!bang", "'quoted'", "a,b", "@splat", "user@example.com"];
        var os = OperatingSystem.IsWindows() ? HostOs.Windows : HostOs.Linux;
        var line = "echo " + string.Join(' ', values.Select(v => ProcessSpec.ShellQuote(v, os)));
        var shell = OperatingSystem.IsWindows()
            ? new ProcessSpec { FileName = "powershell.exe", Arguments = ["-NoProfile", "-NonInteractive", "-Command", "[System.Management.Automation.Language.Parser]::ParseInput($env:LINE, [ref]$null, [ref]$null).EndBlock.Statements[0].PipelineElements[0].CommandElements | Select-Object -Skip 1 | ForEach-Object { if ($_ -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $_.Value } else { 'expanded ' + $_.Extent.Text } }"] }
            : new ProcessSpec { FileName = "/bin/sh", Arguments = ["-c", "eval \"set -- $LINE\"; shift; for word in \"$@\"; do printf '%s\\n' \"$word\"; done"] };

        var words = await new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).RunAsync(shell with { Environment = new Dictionary<string, string?> { ["LINE"] = line } });

        CollectionAssert.AreEqual(values, words.OutputLines.ToArray(), line);
    }

    [TestMethod]
    public async Task AProgramWhosePathNeedsQuotes_Should_StillRunInPowerShell()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        var spec = new ProcessSpec { FileName = @"C:\Users\John Doe\podman.exe", Arguments = ["machine", "start"] };
        var line = spec.ShellCommandLine(HostOs.Windows);
        var parse = new ProcessSpec { FileName = "powershell.exe", Arguments = ["-NoProfile", "-NonInteractive", "-Command", "$errors = $null; $ast = [System.Management.Automation.Language.Parser]::ParseInput($env:LINE, [ref]$null, [ref]$errors); $errors.Count; $ast.EndBlock.Statements[0].PipelineElements[0].CommandElements[0].Value"], Environment = new Dictionary<string, string?> { ["LINE"] = line } };

        var result = await new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).RunAsync(parse);

        CollectionAssert.AreEqual(new[] { "0", spec.FileName }, result.OutputLines.ToArray(), line);
    }
}
