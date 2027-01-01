using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bit.Cli.Infrastructure;

public sealed class CliSettings
{
    private readonly string path;
    private readonly JsonObject root;

    private CliSettings(string path)
    {
        this.path = path;
        var read = Read(path);
        IsUnread = read is null;
        root = read ?? [];
    }

    /// <summary>Whether the file is there and couldn't be read: nothing it says is known, and <see cref="Save"/> leaves it as it is.</summary>
    public bool IsUnread { get; }

    public static CliSettings Load(CliEnvironment environment)
    {
        return new CliSettings(PathOf(environment));
    }

    public static string PathOf(CliEnvironment environment) => Path.Combine(environment.BitDirectory, "settings.json");

    /// <summary>A settings file people may edit by hand, with its comments and trailing commas; empty when there is none, null when it can't be read.</summary>
    public static JsonObject? Read(string path)
    {
        try
        {
            if (File.Exists(path) is false || File.ReadAllText(path) is not { } text || string.IsNullOrWhiteSpace(text))
                return [];

            return JsonNode.Parse(text, documentOptions: new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false }) as JsonObject;
        }
        catch (Exception exp) when (exp is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public string? Telemetry
    {
        get => GetString("telemetry");
        set
        {
            if (value is null)
            {
                root.Remove("telemetry");
            }
            else
            {
                root["telemetry"] = value;
            }
        }
    }

    /// <summary>The AI the user works with, picked in bit's VS Code extension: its key in the extension's list, such as claude.</summary>
    public string? Ai
    {
        get => GetString("ai");
        set
        {
            if (value is null)
            {
                root.Remove("ai");
            }
            else
            {
                root["ai"] = value;
            }
        }
    }

    /// <summary>The language the user picked for bit's VS Code extension, such as fa; unset, it follows VS Code and the computer (ExtensionLanguage).</summary>
    public string? Language
    {
        get => GetString("language");
        set
        {
            if (value is null)
            {
                root.Remove("language");
            }
            else
            {
                root["language"] = value;
            }
        }
    }

    /// <summary>The user ticked "Don't show this again" on the note that a stopped Workbench's board or page name was copied for their AI.</summary>
    public bool WorkbenchCopyNoteHidden
    {
        get => root["workbenchCopyNoteHidden"]?.GetValueKind() is JsonValueKind.True;
        set => root["workbenchCopyNoteHidden"] = value;
    }

    public int TelemetryNoticeVersion
    {
        get => root["telemetryNoticeVersion"]?.GetValueKind() is JsonValueKind.Number ? root["telemetryNoticeVersion"]!.GetValue<int>() : 0;
        set => root["telemetryNoticeVersion"] = value;
    }

    /// <summary>
    /// Whether VS Code's own telemetry setting was below all when bit's extension last saw it: then every bit run on this computer,
    /// a terminal's too, sends only a failed run's error report (TelemetryDecision).
    /// </summary>
    public bool VsCodeTelemetryOff
    {
        get => root["vsCodeTelemetryOff"]?.GetValueKind() is JsonValueKind.True;
        set => root["vsCodeTelemetryOff"] = value;
    }

    /// <summary>
    /// Keeps <see cref="VsCodeTelemetryOff"/> as VS Code says it is now, saved over the file as it is on disk, so a setting another
    /// bit saved while this one ran stays.
    /// </summary>
    public void FollowVsCodeTelemetry(bool off)
    {
        VsCodeTelemetryOff = off;

        var saved = new CliSettings(path);

        if (saved.VsCodeTelemetryOff != off)
        {
            saved.VsCodeTelemetryOff = off;
            saved.Save();
        }
    }

    public bool IsFirstRun { get; private set; }

    public string InstallId
    {
        get
        {
            if (GetString("installId") is { Length: > 0 } existing)
                return existing;

            IsFirstRun = true;
            var created = Guid.NewGuid().ToString("N");
            root["installId"] = created;
            return created;
        }
    }

    public bool Save()
    {
        if (IsUnread)
            return false;

        try
        {
            AtomicFile.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string? GetString(string key)
    {
        return root[key]?.GetValueKind() is JsonValueKind.String ? root[key]!.GetValue<string>() : null;
    }
}
