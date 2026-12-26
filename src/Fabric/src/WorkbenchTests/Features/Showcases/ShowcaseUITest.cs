namespace Bit.Fabric.WorkbenchTests.Features.Showcases;

/// <summary>What the tests of the showcase pages share: a reload of the view, the tools and the view's own controls.</summary>
public abstract class ShowcaseUITest : WorkbenchPageTest
{
    /// <summary>A button of the view by its exact name.</summary>
    protected ILocator ViewButton(string name) => View().GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Comes back to the page by reloading the shell and its view, once the view's stores have finished saving in the browser.</summary>
    protected async Task ReloadTheView()
    {
        await View().Locator("body").EvaluateAsync("""
            async () => {
                const read = () => new Promise(resolve => {
                    const opening = indexedDB.open('bit-workbench');
                    opening.onerror = () => resolve('');
                    // Looking before the app has made the database doesn't make an empty one in its place.
                    opening.onupgradeneeded = () => opening.transaction.abort();
                    opening.onsuccess = () => {
                        const database = opening.result;
                        if (database.objectStoreNames.contains('state') === false) { database.close(); resolve(''); return; }
                        const reading = database.transaction('state').objectStore('state').getAll();
                        reading.onsuccess = () => { database.close(); resolve(JSON.stringify(reading.result)); };
                        reading.onerror = () => { database.close(); resolve(''); };
                    };
                });
                let last = await read();
                let lastChange = performance.now();
                while (performance.now() - lastChange < 300) {
                    await new Promise(resolve => setTimeout(resolve, 50));
                    const now = await read();
                    if (now !== last) { last = now; lastChange = performance.now(); }
                }
            }
            """);

        await Page.ReloadAsync();
        await WaitForViews();
    }

    /// <summary>Presses a button of the selected view's settings, which reloads the view.</summary>
    protected async Task UseTheTools(string button)
    {
        var address = Page.Frames.First(frame => frame.Url.Contains("/preview/", StringComparison.Ordinal)).Url;

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }));
        await CloseTools();
        await WaitForTheViewToReload(url => url != address);
    }

    /// <summary>Picks an option from a dropdown of the view, in its list or its phone panel.</summary>
    protected async Task Pick(ILocator dropdown, string option)
    {
        await Press(dropdown);
        await Press(VisibleOption(option));
    }

    /// <summary>The dropdowns, calendars and clocks that are open, which the components move out to the end of the page.</summary>
    protected ILocator OpenPopups => View().Locator("[data-bit-callout-wrapper]");

    /// <summary>An option of the dropdown that is open.</summary>
    protected ILocator VisibleOption(string option) => OpenPopups.GetByRole(AriaRole.Option, new() { Name = option, Exact = true });

    /// <summary>Checks that the view's page fits the screen, with nothing to scroll sideways to.</summary>
    protected async Task ExpectNoSidewaysScroll()
    {
        var overflow = await View().Locator("html").EvaluateAsync<int>("html => html.scrollWidth - html.clientWidth");

        Assert.IsLessThanOrEqualTo(1, overflow, "The page scrolls sideways.");
    }
}
