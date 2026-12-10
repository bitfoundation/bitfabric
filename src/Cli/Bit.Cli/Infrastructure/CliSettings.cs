using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bit.Cli.Infrastructure;

public sealed class CliSettings
{
    private readonly string path;
    private readonly JsonObject root;

    private CliSettings(string path, JsonObject root)
    {
        this.path = path;
        this.root = root;
    }

    public static CliSettings Load(CliEnvironment environment)
    {
        var path = Path.Combine(environment.BitDirectory, "settings.json");

        try
        {
            if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is JsonObject existing)
                return new CliSettings(path, existing);
        }
        catch (Exception exp) when (exp is JsonException or IOException or UnauthorizedAccessException)
        {
        }

        return new CliSettings(path, []);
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

    public bool UsageQuestionAsked
    {
        get => root["usageQuestionAsked"]?.GetValueKind() is JsonValueKind.True;
        set => root["usageQuestionAsked"] = value;
    }

    /// <summary>
    /// Whether bit set DOTNET_CLI_TELEMETRY_OPTOUT itself, to turn off the telemetry of a .NET SDK it installed. Set that way, the variable
    /// says nothing about bit's own telemetry (TelemetryDecision).
    /// </summary>
    public bool DotnetTelemetryOptOutByBit
    {
        get => root["dotnetTelemetryOptOutByBit"]?.GetValueKind() is JsonValueKind.True;
        set => root["dotnetTelemetryOptOutByBit"] = value;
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
