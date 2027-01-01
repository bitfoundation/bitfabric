using Bit.Cli.Infrastructure;
using Bit.Cli.Licensing;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class CliLogTests
{
    [TestMethod]
    public void TheLogs_Should_BeTheUsersAlone()
    {
        using var host = new TestHost();
        Directory.CreateDirectory(host.Environment.LogsDirectory);

        using var log = new CliLog(host.Environment.LogsDirectory, "test");
        log.Write("a line");

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(host.Environment.LogsDirectory));
        }
    }

    [TestMethod]
    [DataRow("> git clone https://someone:abc123@github.com/contoso/shop.git", "> git clone https://***@github.com/contoso/shop.git")]
    [DataRow("Endpoint=smtp://smtp.contoso.com:587;UserName=shop;Password=abc123", "Endpoint=smtp://smtp.contoso.com:587;UserName=shop;Password=***")]
    [DataRow("bit run -p:SigningPassword=abc123", "bit run -p:SigningPassword=***")]
    [DataRow("postgres://shop:abc123@localhost:5432/shop", "postgres://***@localhost:5432/shop")]
    [DataRow("gho_abcdefghijklmnop0123", "***")]
    [DataRow("> bit share 5000 --allowed-mail alice@example.com", "> bit share 5000 --allowed-mail alice@example.com")]
    [DataRow("https://github.com/bitfoundation/bitfabric/tree/main/src/Cli@12.0.0", "https://github.com/bitfoundation/bitfabric/tree/main/src/Cli@12.0.0")]
    public void ALine_Should_BeLoggedWithoutItsSecrets(string line, string logged)
    {
        using var host = new TestHost();

        using (var log = new CliLog(host.Environment.LogsDirectory, "test"))
        {
            log.Write(line);
        }

        StringAssert.EndsWith(File.ReadAllText(Directory.GetFiles(host.Environment.LogsDirectory).Single()).TrimEnd(), $" {logged}");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AQuietCommand_Should_LeaveWhatItPrintsOutOfTheLog(bool quiet)
    {
        using var host = new TestHost();

        using (var log = new CliLog(host.Environment.LogsDirectory, "test"))
        {
            log.Write("a line");
            await new ProcessRunner(CliEnvironment.FromProcess(), log).RunAsync(new ProcessSpec { FileName = "dotnet", Arguments = ["--version"], Quiet = quiet });
        }

        Assert.AreEqual(quiet, File.ReadAllLines(Directory.GetFiles(host.Environment.LogsDirectory).Single()).Length is 1);
    }

    /// <summary>The code of a license link gives its project's license to whoever asks with it.</summary>
    [TestMethod]
    public async Task TheCodeOfALicenseLink_Should_NotBeLogged()
    {
        using var host = new TestHost();

        using (var log = new CliLog(host.Environment.LogsDirectory, "test"))
        {
            Assert.IsNull(await new LicenseServer(host.Services.License, log).ClaimAsync("the-code", CancellationToken.None));
        }

        var logged = File.ReadAllText(Directory.GetFiles(host.Environment.LogsDirectory).Single());
        StringAssert.Contains(logged, "bit Fabric couldn't be reached for https://");
        Assert.DoesNotContain("the-code", logged);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void AnOldLogInUse_Should_NotKeepTheOnesBeforeIt()
    {
        using var host = new TestHost();
        var folder = Directory.CreateDirectory(host.Environment.LogsDirectory).FullName;

        for (var i = 0; i < 33; i++)
        {
            var file = Path.Combine(folder, $"{i:00}.log");
            File.WriteAllText(file, "");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-i));
        }

        using var held = new FileStream(Path.Combine(folder, "30.log"), FileMode.Open, FileAccess.Read, FileShare.Read);
        using var log = new CliLog(folder, "test");
        log.Write("a line");

        Assert.IsTrue(File.Exists(Path.Combine(folder, "30.log")));
        Assert.IsFalse(File.Exists(Path.Combine(folder, "32.log")));
    }
}
