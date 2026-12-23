using System.Diagnostics;
using System.Runtime.Versioning;
using Bit.Cli.Projects;

namespace Bit.Cli.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
[SupportedOSPlatform("windows")]
public class FolderHoldersTests
{
    [TestMethod]
    public void ParentOf_Should_FindTheProcessThatStartedIt()
    {
        using var child = StartTerminal();

        try
        {
            Assert.AreEqual(Environment.ProcessId, FolderHolders.ParentOf(child.Id));
        }
        finally
        {
            child.Kill();
        }
    }

    [TestMethod]
    [DataRow(1L, true, DisplayName = "the parent is older")]
    [DataRow(null, true, DisplayName = "the parent has exited")]
    [DataRow(3L, false, DisplayName = "the id is a newer process's now")]
    public void ParentOf_Should_LeaveOutANewerProcessWithTheParentsId(long? parentStart, bool isParent)
    {
        using var child = StartTerminal();

        try
        {
            Assert.AreEqual(isParent ? Environment.ProcessId : null, FolderHolders.ParentOf(child.Id, id => id == child.Id ? 2 : parentStart));
        }
        finally
        {
            child.Kill();
        }
    }

    private static Process StartTerminal()
    {
        return Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
    }
}
