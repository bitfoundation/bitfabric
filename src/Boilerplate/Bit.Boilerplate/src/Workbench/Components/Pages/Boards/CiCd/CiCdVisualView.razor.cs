//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.CiCd;

/// <summary>A visual among the CI/CD guide's text (<see cref="CiCdVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class CiCdVisualView
{
    [AutoInject] private CiCdBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    // A job's name breaks only after an underscore, never mid-word.
    private static string JobName(string name) => name.Replace("_", "_\u200B");

    private CiCdLane[] ShownLanes => Kind switch
    {
        //#if (aspire == true)
        CiCdVisuals.Required => CiCdFacts.RequiredLanes,
        //#endif
        _ => CiCdFacts.Lanes
    };
    //#if (aspire == true)

    private int Picked => Math.Clamp(store.Setting, 0, CiCdFacts.Settings.Length - 1);

    private CiCdSetting Setting => CiCdFacts.Settings[Picked];

    private string[] NameParts => Setting.Name.Split("__");

    private string Command => Setting.IsSecret
        ? $"gh secret set {Setting.Name} --env Production"
        : $"gh variable set {Setting.Name} --env Production --body {Setting.Value}";

    private static string ChipLabel(CiCdSetting setting) => $"{setting.App}: {setting.Key}";

    private static string ServingLabel(CiCdServing serving) => serving switch
    {
        CiCdServing.Old => "the old version",
        CiCdServing.OldThenNew => "the old version, then the new",
        _ => "the new version"
    };
    //#endif

    protected override void OnInitialized()
    {
        Subscribe(store);
        base.OnInitialized();
    }
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class CiCdVisuals
{
    /// <summary>The jobs of a deployment, from the tag that starts it to what it builds and deploys.</summary>
    public const string Pipeline = "pipeline";

    /// <summary>The two ways a change reaches an environment: a test- tag, and a version tag on main.</summary>
    public const string Lanes = "lanes";

    /// <summary>The server's deployment step by step, with the version users reach meanwhile.</summary>
    public const string Deploy = "deploy";

    /// <summary>A new required column, in one release and in two, while the old version still serves.</summary>
    public const string Required = "required";

    /// <summary>How a setting's key becomes the name of its secret or variable, to try on the guide's examples.</summary>
    public const string Setting = "setting";
}
