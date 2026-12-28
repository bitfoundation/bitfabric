//+:cnd:noEmit
using System.Resources;
using System.Xml.Linq;
using Boilerplate.Workbench.Components.Pages.LandingPages;
using Boilerplate.WorkbenchTests.Features.Inspect;
using Microsoft.AspNetCore.Components.Routing;

namespace Boilerplate.WorkbenchTests.Features.Catalog;

/// <summary>
/// A page is added to the Workbench through its catalog entry, so every entry must name texts that exist and design
/// options and switches that survive a link.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchPageCatalogTests
{
    private static readonly ResourceManager strings = new(typeof(WorkbenchStrings));

    private static readonly Regex token = new("^[a-z0-9-]{1,32}$");

    [TestMethod]
    public void EveryPage_Should_HaveAKeyOfItsOwnThatALinkCanCarry()
    {
        var keys = WorkbenchPageCatalog.Pages.Select(p => p.Key).ToArray();

        Assert.AreAllDistinct(keys);

        foreach (var key in keys)
        {
            Assert.MatchesRegex(token, key);
            var found = WorkbenchPageCatalog.Find(key.ToUpperInvariant());

            Assert.IsNotNull(found);
            Assert.AreEqual(key, found.Key);
        }

        Assert.IsNull(WorkbenchPageCatalog.Find("missing"));
        Assert.IsNull(WorkbenchPageCatalog.Find(null));
    }

    [TestMethod]
    public void AfterAHotReload_TheCatalog_Should_BeBuiltAgain()
    {
        // A page added while the Workbench runs shows up because hot reload clears the list and the next read builds it
        // from the edited code; an initializer would need a restart.
        var before = WorkbenchPageCatalog.Pages;

        Assert.AreSame(before, WorkbenchPageCatalog.Pages);

        WorkbenchPageCatalog.ClearCache(null);
        var after = WorkbenchPageCatalog.Pages;

        Assert.AreNotSame(before, after);
        Assert.AreSequenceEqual(before.Select(p => p.Key), after.Select(p => p.Key));
    }

    [TestMethod]
    [DataRow("two-factor", "settings")]
    [DataRow("google", "sign-in")]
    [DataRow("maintenance", "theme")]
    //#if (multitenant == true)
    [DataRow("only an invitation", "my-tenants")]
    [DataRow("confirm", "my-tenants")]
    [DataRow("confirm", "all-tenants")]
    //#endif
    public async Task ASearchForWhatASwitchShows_Should_FindItsPage(string search, string expectedPage)
    {
        await using var view = WorkbenchBunit.Create();

        var found = SectionLists.Pages(view.Services.GetRequiredService<IStringLocalizer<WorkbenchStrings>>(), _ => null)
            .SelectMany(group => group.Items)
            .Where(item => item.SearchText?.Contains(search, StringComparison.OrdinalIgnoreCase) is true);

        Assert.Contains(expectedPage, found.Select(item => item.Key));
    }

    [TestMethod]
    public void EveryText_Should_ExistInTheWorkbenchStrings()
    {
        foreach (var page in WorkbenchPageCatalog.Pages)
        {
            string?[] keys = [page.TitleKey, page.DescriptionKey, page.CategoryKey, page.CaptionKey,
                              .. page.Variants.Select(v => v.NameKey),
                              .. page.Switches.Select(s => s.NameKey),
                              // The landing page's samples go by their own names, which are the same in every language
                              .. page.Switches.Where(s => s.Key is not LandingSampleHost.SampleSwitch).SelectMany(s => s.Options).Select(o => o.TextKey)];

            foreach (var key in keys.OfType<string>())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(strings.GetString(key, CultureInfoManager.DefaultCulture)), $"{page.Key} names {key}, which WorkbenchStrings lacks.");
            }
        }
    }

    /// <summary>bit's VS Code extension names the boards and pages of a branch nobody runs from this one file of the branch.</summary>
    [TestMethod]
    public void EveryTextTheCatalogsName_Should_BeInTheFileTheExtensionReads()
    {
        var file = Path.Combine(WorkbenchCodeCopyPageTest.ProjectSource, "Workbench", "Resources", "WorkbenchStrings.resx");
        var texts = XDocument.Load(file).Root!.Elements("data").Select(data => (string)data.Attribute("name")!).ToHashSet();

        string?[] keys = [.. WorkbenchPageCatalog.Pages.SelectMany(page => new[] { page.TitleKey, page.CategoryKey }),
                          .. WorkbenchBoardCatalog.Boards.SelectMany(board => new[] { board.TitleKey, board.SummaryKey, board.Version?.NoteKey, WorkbenchBoardCatalog.TitleKeyOf(board.Kind) })];

        // An entry may carry its text as it is, which is no key.
        var elsewhere = keys.OfType<string>().Distinct().Where(key => strings.GetString(key, CultureInfoManager.DefaultCulture) is not null && texts.Contains(key) is false).ToArray();

        Assert.IsEmpty(elsewhere, $"Move these texts into Resources/WorkbenchStrings.resx: {string.Join(", ", elsewhere)}.");
    }

    [TestMethod]
    public void EveryDesignOptionAndSwitch_Should_SurviveALink()
    {
        foreach (var page in WorkbenchPageCatalog.Pages)
        {
            foreach (var variant in page.Variants)
            {
                Assert.AreEqual(variant.Key, WorkbenchScenario.Parse($"?variant={variant.Key}").Variant, $"{page.Key}'s {variant.Key} design option is dropped from links.");
            }

            Assert.AreAllDistinct(page.Switches.Select(s => s.Key).ToArray());

            foreach (var pageSwitch in page.Switches)
            {
                Assert.AreAllDistinct(pageSwitch.Options.Select(o => o.Value).ToArray());

                foreach (var option in pageSwitch.Options)
                {
                    var scenario = WorkbenchScenario.Parse($"?sw-{pageSwitch.Key}={option.Value}");

                    Assert.AreEqual(option, pageSwitch.Resolve(scenario), $"{page.Key}'s {pageSwitch.Key}={option.Value} is dropped from links.");
                }
            }
        }
    }

    [TestMethod]
    public void AnUnknownDesignOptionOrSwitchValue_Should_ShowThePageAsALinkWithoutOne()
    {
        foreach (var page in WorkbenchPageCatalog.Pages)
        {
            Assert.AreEqual(page.ResolveVariant(new()), page.ResolveVariant(new() { Variant = "unknown" }), page.Key);

            foreach (var pageSwitch in page.Switches)
            {
                Assert.AreEqual(pageSwitch.Resolve(new()), pageSwitch.Resolve(new WorkbenchScenario().WithSwitch(pageSwitch.Key, "unknown")), $"{page.Key}'s {pageSwitch.Key}");
            }
        }
    }

    [TestMethod]
    public void EveryPage_Should_BeAComponentWithoutARouteOfItsOwn()
    {
        foreach (var page in WorkbenchPageCatalog.Pages)
        {
            Assert.IsTrue(typeof(IComponent).IsAssignableFrom(page.ComponentType), $"{page.Key} isn't a component.");
            Assert.IsGreaterThan(0, page.Showcases.Length);

            // The app's own pages keep their routes, which the Workbench's router never sees: it reads only the Workbench.
            if (page.IsAppPage)
                continue;

            Assert.IsEmpty(page.ComponentType.GetCustomAttributes(typeof(RouteAttribute), inherit: false), $"{page.Key} has a route; pages are shown through /preview.");
        }
    }

    [TestMethod]
    public void EveryPageOfTheApp_Should_BeInTheCatalog()
    {
        var shown = WorkbenchPageCatalog.Pages.Select(page => page.AppPageType).OfType<Type>().ToHashSet();

        var missing = typeof(Boilerplate.Client.Core.Components.AppComponentBase).Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(RouteAttribute), inherit: false))
            .Where(type => shown.Contains(type) is false)
            .Select(type => type.Name)
            .ToArray();

        Assert.IsEmpty(missing, $"Add these pages of the app to WorkbenchPageCatalog: {string.Join(", ", missing)}.");
    }
}
