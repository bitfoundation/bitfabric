using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Bit.Cli.Projects;

/// <summary>
/// Tells why Windows doesn't let a file or folder be deleted, by opening it for deletion, which deletes nothing: File.Delete's
/// "Access is denied" is the same for a file the account has no rights to and for a program that runs.
/// </summary>
[SupportedOSPlatform("windows")]
public static class DeleteProbe
{
    private const uint Delete = 0x00010000;
    private const uint ShareAll = 0x7;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000;
    private const uint OpenReparsePoint = 0x00200000;
    private const int AccessDenied = 5;
    private const int SharingViolation = 32;

    public static FailureCause Check(string path)
    {
        using var handle = CreateFileW(FolderRemover.ExtendedPath(path), Delete, ShareAll, 0, OpenExisting, BackupSemantics | OpenReparsePoint, 0);

        return handle.IsInvalid is false ? FailureCause.Unknown : Marshal.GetLastPInvokeError() switch
        {
            AccessDenied => FailureCause.NoRights,
            SharingViolation => FailureCause.InUse,
            _ => FailureCause.Unknown
        };
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string fileName, uint access, uint share, nint securityAttributes, uint creation, uint flags, nint template);
}
