namespace Boilerplate.Workbench.Components.Pages.Boards.ForceUpdate;

/// <summary>A visual among the force update guide's text (<see cref="ForceUpdateVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ForceUpdateVisualView
{
    [AutoInject] private ForceUpdateBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private static readonly Version serverVersion = Version.Parse(ForceUpdateFacts.RuleServerVersion);

    private string? SetMinimum => ForceUpdateFacts.RuleMinimums[Math.Clamp(store.Minimum, 0, ForceUpdateFacts.RuleMinimums.Length - 1)];

    private string ClientVersion => ForceUpdateFacts.RuleClients[Math.Clamp(store.Client, 0, ForceUpdateFacts.RuleClients.Length - 1)];

    // The same rule as ServerApiSettings.GetMinimumSupportedAppVersion and ForceUpdateMiddleware.
    private Version Minimum => SetMinimum is null ? new Version(serverVersion.Major, 0) : Version.Parse(SetMinimum);

    private bool Refused => Version.Parse(ClientVersion) < Minimum;

    private string MinimumWhy => SetMinimum is null
        ? $"none is set, so it's the start of the server's major version, {serverVersion.Major}"
        : "the platform's own minimum wins";

    private string Verdict => Refused
        ? $"{ClientVersion} is below {Minimum}: refused, the update message shows"
        : $"{ClientVersion} is at or above {Minimum}: the request goes on";

    protected override void OnInitialized()
    {
        Subscribe(store);
        base.OnInitialized();
    }
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ForceUpdateVisuals
{
    /// <summary>The five parts a refused request travels, from the app's headers to its update.</summary>
    public const string Chain = "chain";

    /// <summary>The guide's scenario, checked on every request beside checked only at startup.</summary>
    public const string Timeline = "timeline";

    /// <summary>The minimum rule, to try: the platform's minimum and the app's version, and the verdict.</summary>
    public const string Rule = "rule";

    /// <summary>How each platform updates.</summary>
    public const string Platforms = "platforms";
}
