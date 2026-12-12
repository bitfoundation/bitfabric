using System.Text.RegularExpressions;

namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorHybrid;

/// <summary>A visual among the .NET MAUI and Blazor Hybrid guide's text (<see cref="BlazorHybridVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class BlazorHybridVisualView
{
    [AutoInject] private BlazorHybridBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    // Four cards to a row leave a project's name too narrow for one line: it wraps after a dot, not mid-word.
    private static IEnumerable<string> AtDots(string name)
    {
        var parts = name.Split('.');
        return parts.Select((part, index) => index < parts.Length - 1 ? $"{part}." : part);
    }

    private BlazorHybridVersionSample Sample => BlazorHybridFacts.VersionSamples[Math.Clamp(store.Version, 0, BlazorHybridFacts.VersionSamples.Length - 1)];

    // The same checks and formula as the BeforeBuildTasks target and ApplicationVersion in Boilerplate.Client.Maui.csproj.
    private static (long? Code, string Why) Encode(string version)
    {
        if (Regex.IsMatch(version, @"^\d+\.\d{1,3}(\.\d{1,3})?$") is false)
        {
            return (null, version.Contains('-')
                ? "The build stops: the suffix would be dropped, so it would ship as the same number as 1.0.0."
                : version.Split('.').Length > 3
                    ? "The build stops: the fourth part would be dropped, so it would ship as the same number as 1.0.0."
                    : "The build stops: minor and patch have three digits each, so 1.1000.0 would ship as the same number as 2.0.0.");
        }

        var parts = version.Split('.').Select(int.Parse).ToArray();
        var patch = parts.Length > 2 ? parts[2] : 0;
        var code = parts[0] * 1_000_000L + parts[1] * 1_000L + patch;

        return code is < 1 or > 2_100_000_000
            ? (null, $"The build stops: {code} is outside the 1 to 2,100,000,000 Google Play takes.")
            : (code, $"{parts[0]} x 1,000,000 + {parts[1]} x 1,000 + {patch}");
    }

    protected override void OnInitialized()
    {
        Subscribe(store);
        base.OnInitialized();
    }
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class BlazorHybridVisuals
{
    /// <summary>Client.Core's components, and the apps that host them in a web view.</summary>
    public const string Hosts = "hosts";

    /// <summary>A link to the web app opening the app, step by step on Android and iOS.</summary>
    public const string Links = "links";

    /// <summary>A Version to pick, and the ApplicationVersion the build works out from it, or why it stops.</summary>
    public const string Versions = "versions";
}
