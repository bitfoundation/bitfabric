using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class CliLogTests
{
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void TheLogs_Should_BeTheUsersAlone()
    {
        using var host = new TestHost();
        Directory.CreateDirectory(host.Environment.LogsDirectory);

        using var log = new CliLog(host.Environment.LogsDirectory, "test");
        log.Write("a line");

        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(host.Environment.LogsDirectory));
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
