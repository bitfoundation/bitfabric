namespace Bit.Cli.Infrastructure;

/// <summary>
/// Until Apple's developer tools are installed, macOS' own git and xcodebuild are only stand-ins: running one opens a window that
/// offers to install the tools. bit takes them as missing instead.
/// </summary>
public static class AppleDeveloperTools
{
    private static readonly string[] standIns = ["/usr/bin/git", "/usr/bin/xcodebuild"];

    private static readonly string[] folders = ["/var/db/xcode_select_link", "/Applications/Xcode.app/Contents/Developer", "/Library/Developer/CommandLineTools"];

    public static bool IsStandIn(string executable, string? developerDirectory, Func<string, bool> folderExists)
        => standIns.Contains(executable, StringComparer.Ordinal) && string.IsNullOrEmpty(developerDirectory) && folders.Any(folderExists) is false;
}
