namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// "Upgrades are yours to take or leave", the line under the band on what happens if bit Fabric stops, on the home page and
/// /trust. Its figure, the improvements a month, links to bit platform's monthly Pulse, where they are counted (2026-12-01),
/// as it does among the numbers under the hero.
/// </summary>
public partial class AppHomeUpgradesLine
{
    /// <summary>The line's words around its figure, in the page's language.</summary>
    private string[] Parts => Localizer[nameof(LandingStrings.AppHomeUpgradesAreYours)].Value.Split("{0}");
}
