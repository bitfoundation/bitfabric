namespace Bit.Fabric.Workbench.Infrastructure.Services;

/// <summary>The inline style a preview's root element gets for the view's look, such as a larger text size.</summary>
public static class WorkbenchPreviewLook
{
    public static string GetRootStyle(WorkbenchScenario scenario)
    {
        var style = string.Empty;

        if (scenario.TextScale != 100)
        {
            // An iPhone's or an iPad's text size reaches the app up to 23pt where 17 is the usual (See textSize.ts).
            var textScale = scenario.DevicePreset is { IsHandheld: true, IsAndroid: false } ? Math.Min(scenario.TextScale, 23 * 100d / 17) : scenario.TextScale;

            style += FormattableString.Invariant($"font-size:{textScale:0.##}%;");
        }

        return style;
    }
}
