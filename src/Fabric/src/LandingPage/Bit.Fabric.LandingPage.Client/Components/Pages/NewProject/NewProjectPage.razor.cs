using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;

/// <summary>
/// bitfabric.co's new project page: the questions a semi-technical founder can answer, a sketch of their product that follows
/// the answers, and the one line that creates it on their computer. It needs no account and no
/// assistant, and every question has a recommended answer and a help panel. It asks one step at a time, the design
/// picked in the Workbench. The answers live in the page's address, so a reload, a copied link or one sent
/// to a computer opens it as it was.
/// </summary>
public partial class NewProjectPage
{
    [AutoInject] private UserAgent userAgent = default!;
    [AutoInject] private History history = default!;

    private readonly NewProjectState state = new();

    /// <summary>This page's own path, which its answers are written after.</summary>
    private string path = default!;

    /// <summary>The steps this visit reached, each counted once (See LandingMetrics.NewProjectStepReached).</summary>
    private readonly HashSet<int> reachedSteps = [];

    private NewProjectState Store => state;

    private NewProjectAnswers Answers => state.Answers;

    private static bool IsRtl => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;

    private void OpenHelp(string topic) => state.OpenHelp(topic);

    private string[] StepTitles =>
    [
        Localizer[nameof(LandingStrings.NewProjectStepProduct)],
        Localizer[nameof(LandingStrings.NewProjectStepWhatItDoes)],
        Localizer[nameof(LandingStrings.NewProjectStepOptions)],
        Localizer[nameof(LandingStrings.NewProjectStepDevices)],
        Localizer[nameof(LandingStrings.NewProjectStepGetIt)]
    ];

    // The arrow points the way the text reads.
    private static string BackIcon => IsRtl ? BitIconName.Forward : BitIconName.Back;

    /// <summary>The step shown; the first while the name is invalid, so no line is made from a name that can't name the project.</summary>
    private int CurrentStep => Answers.IsNameValid ? Math.Clamp(Store.Step, 0, StepTitles.Length - 1) : 0;

    protected override async Task OnInitAsync()
    {
        var query = new Uri(NavigationManager.Uri).Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .GroupBy(pair => Uri.UnescapeDataString(pair[0]), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First() is [_, var value] ? Uri.UnescapeDataString(value.Replace('+', ' ')) : string.Empty, StringComparer.OrdinalIgnoreCase);
        state.Restore(key => query.GetValueOrDefault(key));
        state.Changed += Render;

        await base.OnInitAsync();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        path = new Uri(NavigationManager.Uri).AbsolutePath;
        NavigationManager.LocationChanged += KeepAddress;
        state.Changed += WriteAddress;
        state.Changed += CountStep;
        CountStep();

        // The visitor's operating system, so the computer is guessed for them; a phone or tablet leaves it to them.
        var browser = await userAgent.Extract();
        state.ReadBrowser(browser.OsName);
    }

    /// <summary>
    /// Keeps the answers, the computer picked and the step in the address, without a history entry for each and without the
    /// router: the page stays as it is, and a reload or a copied address opens it the same way.
    /// </summary>
    private void WriteAddress() => _ = InvokeAsync(async () =>
    {
        var step = CurrentStep is 0 ? null : $"step={CurrentStep.ToString(CultureInfo.InvariantCulture)}";

        await history.ReplaceState(null, $"{path}{state.QueryOf(Answers.ShareLink, step)}");
    });

    /// <summary>A link to this page, such as the header's "Get started", takes the answers out of the address, and the page still has them.</summary>
    private void KeepAddress(object? sender, LocationChangedEventArgs args)
    {
        if (new Uri(args.Location).AbsolutePath == path)
        {
            WriteAddress();
        }
    }

    private void Render() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Counts the step shown the first time this visit reaches it, once the page is interactive, so a crawler counts none.</summary>
    private void CountStep()
    {
        if (reachedSteps.Add(CurrentStep))
        {
            LandingMetrics.NewProjectStepReached(CurrentStep);
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        state.Changed -= Render;
        state.Changed -= WriteAddress;
        NavigationManager.LocationChanged -= KeepAddress;
        state.Changed -= CountStep;

        await base.DisposeAsync(disposing);
    }
}
