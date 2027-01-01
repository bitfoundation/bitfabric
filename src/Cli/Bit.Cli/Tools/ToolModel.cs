using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Cli.Infrastructure;
using Bit.Cli.Templates;

namespace Bit.Cli.Tools;

public enum ToolState
{
    Installed,
    Missing,
    Outdated,
    NotRunning,
    NeedsRepair
}

public sealed record ToolStatus(ToolState State, string? Version = null, string? Detail = null)
{
    public bool IsSatisfied => State is ToolState.Installed;

    /// <summary>What the check found for the repair to act on, such as the name of Podman's machine. It isn't shown.</summary>
    public string? Target { get; init; }

    public static ToolStatus Missing(string? detail = null) => new(ToolState.Missing, null, detail);

    public static ToolStatus Installed(string? version = null) => new(ToolState.Installed, version);
}

public sealed record SdkRequirement(string Version, string? RollForward = null, bool? AllowPrerelease = null)
{
    public bool Preview => Version.Contains('-');

    public bool Pinned => string.Equals(RollForward, "disable", StringComparison.OrdinalIgnoreCase);

    public string Channel => string.Join('.', Version.Split('.').Take(2));

    public string GlobalJson
    {
        get
        {
            var sdk = new JsonObject { ["version"] = Version };

            if (RollForward is not null)
            {
                sdk["rollForward"] = RollForward;
            }

            if (AllowPrerelease is not null)
            {
                sdk["allowPrerelease"] = AllowPrerelease;
            }

            return new JsonObject { ["sdk"] = sdk }.ToJsonString();
        }
    }

    public static SdkRequirement? FromGlobalJson(string? json)
    {
        if (json is null)
            return null;

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            if (document.RootElement.TryGetProperty("sdk", out var sdk) is false || sdk.TryGetProperty("version", out var version) is false || version.GetString() is not { } text || ToolCatalog.SdkVersionRegex().IsMatch(text) is false)
                return null;

            var rollForward = sdk.TryGetProperty("rollForward", out var roll) && roll.ValueKind is JsonValueKind.String ? roll.GetString() : null;
            bool? allowPrerelease = sdk.TryGetProperty("allowPrerelease", out var allow) && allow.ValueKind is JsonValueKind.True or JsonValueKind.False ? allow.GetBoolean() : null;

            return new(text, rollForward, allowPrerelease);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record ToolNeeds
{
    public bool Aspire { get; init; }

    public IReadOnlyList<string> Containers { get; init; } = [];

    public bool ContainersRequired { get; init; }

    public bool NativeWebAssembly { get; init; }

    public bool GitHubRepo { get; init; }

    /// <summary>bit setup clones the project first, so git is needed for that rather than for a new project's history.</summary>
    public bool ClonesProject { get; init; }

    /// <summary>The project is cloned from github.com over HTTPS, where the GitHub CLI signs in to a private repository.</summary>
    public bool CloneFromGitHub { get; init; }

    /// <summary>bit codespace runs the project in a GitHub codespace, through the GitHub CLI.</summary>
    public bool Codespaces { get; init; }

    public IReadOnlySet<Platform> Platforms { get; init; } = new HashSet<Platform> { Platform.Web };

    public string? Ide { get; init; }

    public SdkRequirement? Sdk { get; init; }

    public int? NodeMajor { get; init; }

    public Version? AspireVersion { get; init; }

    public bool NeedsMaui => Templates.Platforms.BuildsSolution(Platforms);
}

public enum Elevation
{
    None,
    Admin,
    Sudo
}

public sealed record ToolAction
{
    public required string ToolId { get; init; }

    public required string Title { get; init; }

    public required IReadOnlyList<ProcessSpec> Commands { get; init; }

    /// <summary>
    /// Installs a tool bit downloads itself into its tools folder, such as cloudflared, in place of <see cref="Commands"/>: it's given
    /// what sends the requests and a callback for the download's progress.
    /// </summary>
    public Func<HttpMessageHandler, Action<string>, CancellationToken, Task>? Download { get; init; }

    public IReadOnlyList<ProcessSpec> Fallback { get; init; } = [];

    /// <summary>The commands for someone who runs them with sudo themselves: the fallback does all the work on its own.</summary>
    public IReadOnlyList<ProcessSpec> ByHand => Elevation is Elevation.Sudo && Fallback.Count > 0 ? Fallback : Commands;

    public Elevation Elevation { get; init; }

    public bool Interactive { get; init; }

    /// <summary>What bit says just before the system opens a prompt of its own for this.</summary>
    public string? PromptNotice { get; init; }

    public string? AfterInstall { get; init; }

    /// <summary>A line shown with the step once it has succeeded, such as what it kept.</summary>
    public string? Note { get; init; }

    public IReadOnlyList<int> SuccessExitCodes { get; init; } = [0];

    public bool Optional { get; init; }

    public PartialSuccess? Partial { get; init; }

    public ProcessSpec? PathProbe { get; init; }

    public IReadOnlyList<string> InstalledExecutables { get; init; } = [];
}

public sealed record PartialSuccess(int ExitCode, string Detail, string Hint, StepStatus Status = StepStatus.Succeeded);

public sealed record AdministratorRun(bool Declined, IReadOnlyDictionary<string, int> ExitCodes, string Log);

public sealed class ToolContext(CliEnvironment environment, IProcessRunner runner, ToolNeeds needs, PackageManagers packageManagers)
{
    public CliEnvironment Environment { get; } = environment;

    public IProcessRunner Runner { get; } = runner;

    public ToolNeeds Needs { get; } = needs;

    public PackageManagers PackageManagers { get; } = packageManagers;

    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken, TimeSpan? timeout = null, IReadOnlyDictionary<string, string?>? environment = null)
    {
        return await Runner.RunAsync(new ProcessSpec
        {
            FileName = fileName,
            Arguments = arguments,
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
            Environment = environment
        }, cancellationToken);
    }
}

public abstract class Tool
{
    public abstract string Id { get; }

    public abstract string Name { get; }

    public virtual bool AppliesTo(ToolContext context) => true;

    public virtual bool AppliesInCi(ToolContext context) => true;

    public abstract string Why(ToolContext context);

    public virtual bool IsNeeded(ToolContext context) => false;

    /// <summary>Whether the project can't be built and run without it, rather than bit installing it for something that is done later.</summary>
    public virtual bool IsRequired(ToolContext context) => IsNeeded(context);

    public abstract Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken);

    public abstract ToolAction? PlanInstall(ToolContext context, ToolStatus status);

    public virtual string? ManualInstructions(ToolContext context) => null;

    public virtual string? ManualInstructions(ToolContext context, ToolStatus status) => ManualInstructions(context);

    /// <summary>The tool's own telemetry, such as "the GitHub CLI's telemetry"; null when it sends none that bit turns off.</summary>
    public virtual string? Telemetry => null;

    /// <summary>
    /// Turns <see cref="Telemetry"/> off in the copy bit has just installed, and returns null, or why it was left as it was. bit never
    /// calls it for a tool that was on the machine before, whose setting stays its user's.
    /// </summary>
    public virtual Task<string?> TurnOffTelemetryAsync(ToolContext context, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}

public sealed record ToolCheck(Tool Tool, ToolStatus Status, bool Needed, string Why, ToolAction? Action, string? Manual)
{
    public bool CanInstall => Action is not null;

    public bool Required { get; init; } = Needed;

    public bool AfterHomebrew { get; init; }
}
