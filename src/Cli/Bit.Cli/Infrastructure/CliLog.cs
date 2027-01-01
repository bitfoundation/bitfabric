using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Bit.Cli.Infrastructure;

public sealed partial class CliLog : IDisposable
{
    private const int KeptLogFiles = 30;

    private readonly Lock gate = new();
    private readonly string? directory;
    private readonly string name;
    private StreamWriter? writer;

    public CliLog(string? directory, string name)
    {
        this.directory = directory;
        this.name = name;
    }

    public static CliLog None { get; } = new(null, "none");

    public string? FilePath { get; private set; }

    public void Write(string line)
    {
        if (directory is null)
            return;

        line = WithoutSecrets(line);

        lock (gate)
        {
            try
            {
                writer ??= Open();
                writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {line}");
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            writer?.Dispose();
            writer = null;
        }
    }

    /// <summary>The line without what is known to be a secret by its shape: who signs in to an address, such as https://user:token@github.com, a password in a connection string, and a GitHub token.</summary>
    public static string WithoutSecrets(string line) => SecretRegex().Replace(line, "***");

    [GeneratedRegex(@"(?<=://)[^/\s@""']+(?=@)|(?<=(?:password|pwd|secret|token|accountkey|accesskey|apikey)=)[^;\s""']+|\b(?:gh[opsur]|github_pat)_\w+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretRegex();

    private StreamWriter Open()
    {
        Directory.CreateDirectory(directory!);

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            File.SetUnixFileMode(directory!, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        RemoveOldLogs();

        var file = Path.Combine(directory!, string.Create(CultureInfo.InvariantCulture, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}.log"));
        var log = new StreamWriter(new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
        FilePath = file;
        return log;
    }

    private void RemoveOldLogs()
    {
        foreach (var oldLog in new DirectoryInfo(directory!).GetFiles("*.log").OrderByDescending(f => f.LastWriteTimeUtc).Skip(KeptLogFiles))
        {
            try
            {
                oldLog.Delete();
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
