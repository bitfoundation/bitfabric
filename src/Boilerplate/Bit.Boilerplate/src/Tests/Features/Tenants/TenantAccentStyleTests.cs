using System.Text.RegularExpressions;
using Bit.BlazorUI;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>The primary color a tenant's accent color gives the app (See <see cref="TenantAccentStyle"/>).</summary>
[TestClass]
public class TenantAccentStyleTests
{
    /// <summary>The style goes into the page as it is, so nothing but a hex color may reach it.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("red")]
    [DataRow("#12345")]
    [DataRow("#123456;}</style><script>alert(1)</script>")]
    public void OnlyAHexColorReachesThePage(string? accentColor)
    {
        Assert.IsNull(TenantAccentStyle.Build(accentColor));
    }

    /// <summary>Whichever color an admin picks, light, dark or grey, the text on it and it as text stay readable in every design system.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("#ffffff")]
    [DataRow("#000000")]
    [DataRow("#ffd600")]
    [DataRow("#0a1f44")]
    [DataRow("#808080")]
    [DataRow("#e11d48")]
    public void AnyColorStaysReadable(string accentColor)
    {
        Assert.Contains("--bit-clr-pri:", TenantAccentStyle.Build(accentColor)!.Value.Value);

        foreach (var designSystem in AppDesignSystems.All)
        {
            foreach (var isDark in new[] { false, true })
            {
                var theme = isDark ? BitThemeFactory.CreateDarkTheme(accentColor) : BitThemeFactory.CreateLightTheme(accentColor);
                AssertReads(theme.Color.Primary.Text!, theme.Color.Primary.Main!);

                var variables = designSystem.CreateAccentVariables(theme, accentColor, isDark);

                if (variables.TryGetValue("--glass-tint", out var tint))
                {
                    AssertReads("#FFFFFF", variables["--glass-tint-fill"]);
                    // As text on the page, and under the text a checked control draws on it.
                    AssertReads(tint, isDark ? "#1C1C1E" : "#F2F2F7");
                    AssertReads(isDark ? "#000000" : "#FFFFFF", tint);
                }

                void AssertReads(string text, string background) => Assert.IsGreaterThanOrEqualTo(4.5, BitThemeColorContrast.GetContrastRatio(text, background),
                    $"{designSystem.Name}, {(isDark ? "dark" : "light")}: {text} on {background}.");
            }
        }
    }

    /// <summary>
    /// The variables a design system adds are written in C# and read in its styles, and no build notices one of the two
    /// renamed: the tenant's color would just stop showing.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void EveryVariableIsOneTheDesignSystemsStylesRead()
    {
        const string color = "#e11d48";

        foreach (var designSystem in AppDesignSystems.All)
        {
            var variables = designSystem.CreateAccentVariables(BitThemeFactory.CreateLightTheme(color), color, false);
            if (variables.Count is 0) continue;

            var styles = string.Join('\n', Directory.EnumerateFiles(DesignSystemFolder(designSystem.Name), "*.scss").Select(File.ReadAllText));

            foreach (var variable in variables.Keys)
            {
                Assert.MatchesRegex(new Regex($@"\b{variable.TrimStart('-')}(?![\w-])"), styles, $"{designSystem.Name}'s styles don't know {variable}.");
            }
        }
    }

    /// <summary>The app's menu offers a blue beside a tenant's color, unless the tenant's color is one.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("#c2541d", true)]
    [DataRow("#6750a4", true)]
    [DataRow("#808080", true)]
    [DataRow("#1276c6", false)]
    [DataRow("#2563eb", false)]
    [DataRow("#0a1f44", false)]
    public void TheMenuOffersABlueBesideAnotherColor(string accentColor, bool offersBlue)
    {
        var accents = TenantAccentStyle.GetAccents(accentColor);

        Assert.AreSame(BitAccentColorSwitcher.DefaultAccents[0], accents[0], "The first one no longer clears the picked color.");
        Assert.AreEqual(offersBlue, accents[1].Name is "Blue");
        Assert.HasCount(BitAccentColorSwitcher.DefaultAccents.Count + (offersBlue ? 1 : 0), accents);
    }

    private static string DesignSystemFolder(string name)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var designSystem = Path.Combine(folder.FullName, "Client", "Boilerplate.Client.Core", "DesignSystems", name.Replace(" ", ""));
            if (Directory.Exists(designSystem))
                return designSystem;
        }

        throw new DirectoryNotFoundException($"The styles of {name} weren't found above the test binaries.");
    }
}
