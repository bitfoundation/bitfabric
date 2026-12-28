namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>The inline style a preview's root element gets for the view's look, such as a larger text size.</summary>
public static class WorkbenchPreviewLook
{
    public static string GetRootStyle(WorkbenchScenario scenario)
    {
        var style = string.Empty;

        if (scenario.TextScale != 100)
        {
            // Glass follows an iPhone's or an iPad's text size in its letters alone, up to 23pt where 17 is the usual (See glass.ts).
            style += scenario.DesignSystem.Key is "glass" && scenario.DevicePreset is { IsHandheld: true, IsAndroid: false }
                ? FormattableString.Invariant($"--glass-text-scale:{Math.Min(scenario.TextScale / 100d, 23 / 17d)};")
                : FormattableString.Invariant($"font-size:{scenario.TextScale}%;");
        }

        return style;
    }
}
