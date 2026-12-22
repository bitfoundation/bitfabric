namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>The buildings page in a view: the grid that loads more rows as it scrolls, its search, sort and filter row, the map that agrees with it, list or map on a narrow screen, the add, edit and delete flows, the users who may use them, the design options, the switches and the empty state.</summary>
[TestClass, TestCategory("UITest")]
public class BuildingsUITests : ShowcaseUITest
{
    private const string PageKey = "buildings";

    private const string Wide = "?device=desktop-1536";

    private static readonly List<Building> seed = BuildingSeed.Create();

    private static readonly int seedCount = seed.Count;

    private static int InRotterdam => seed.Count(building => building.City == "Rotterdam");

    private ILocator Grid => View().GetByRole(AriaRole.Grid, new() { Name = WorkbenchStrings.BuildingsHeading });

    private ILocator Names => Grid.Locator(".name-cell .name");

    private ILocator Row(string name) => Grid.GetByRole(AriaRole.Row).Filter(new() { Has = View().GetByText(name, new() { Exact = true }) });

    private ILocator MapMarkers => View().Locator(".bit-map-marker-table tbody tr");

    private ILocator MapPane => View().Locator(".map-pane");

    private ILocator ListPane => View().Locator(".list-pane");

    private ILocator MapPins => MapPane.Locator(".leaflet-marker-icon");

    private ILocator MapPin(string name) => MapPane.Locator($".leaflet-marker-icon[alt=\"{name}\"]");

    private ILocator Search => View().GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.BuildingsSearch });

    private ILocator AddBuilding => ViewButton(WorkbenchStrings.BuildingsAdd);

    private ILocator ViewSwitch => View().GetByRole(AriaRole.Group, new() { Name = WorkbenchStrings.BuildingsViewSwitch });

    private ILocator ListButton => ViewSwitch.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsListView, Exact = true });

    private ILocator MapButton => ViewSwitch.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsMapView, Exact = true });

    private ILocator Editor => View().Locator(".bit-mdl-ctn.editor-modal");

    private ILocator Field(string label) => Editor.GetByLabel(label, new() { Exact = true });

    private ILocator Save => Editor.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Save, Exact = true });

    private ILocator Cancel => Editor.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Cancel, Exact = true });

    private ILocator DeleteDialog => View().GetByRole(AriaRole.Alertdialog, new() { Name = WorkbenchStrings.BuildingsDeleteTitle });

    private ILocator Cards => View().GetByRole(AriaRole.List, new() { Name = WorkbenchStrings.BuildingsHeading }).GetByRole(AriaRole.Listitem);

    private ILocator Card(string name) => Cards.Filter(new() { Has = View().GetByText(name, new() { Exact = true }) });

    private ILocator ColumnHeader(string title) => Grid.GetByRole(AriaRole.Button, new() { Name = title, Exact = true });

    private ILocator SortedColumn(string direction) => Grid.Locator($"[role='columnheader'][aria-sort='{direction}']");

    private ILocator FilterOf(string column, AriaRole role) => Grid.GetByRole(role, new() { Name = string.Format(CultureInfo.InvariantCulture, AppStrings.DataGridFilterByFormat, column), Exact = true });

    private static string Saved(string name) => string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.BuildingsSaved, name);

    private static string Deleted(string name) => string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.BuildingsDeleted, name);

    private static string TypeName(BuildingType type) => WorkbenchStrings.ResourceManager.GetString($"BuildingType{type}")!;

    private async Task AddABuilding(string name, string city)
    {
        await Press(AddBuilding);
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToBeVisibleAsync();
        await Field(WorkbenchStrings.BuildingName).FillAsync(name);
        await Field(WorkbenchStrings.BuildingCity).FillAsync(city);
        await Press(Save);
        await Expect(Notice(Saved(name))).ToBeVisibleAsync();
    }

    private async Task OpenEditorOf(ILocator row)
    {
        await Press(row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsEdit, Exact = true }));
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsEditTitle)).ToBeVisibleAsync();
    }

    private async Task AskToDelete(ILocator row)
    {
        await Press(row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsDelete, Exact = true }));
        await Expect(DeleteDialog).ToBeVisibleAsync();
    }

    private ILocator DialogButton(string name) => DeleteDialog.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private async Task OpenTheMapWithFewBuildings()
    {
        await OpenWorkbench(PageKey, IsPhone ? "?sw-amount=few" : $"{Wide}&sw-amount=few");

        if (IsPhone)
        {
            await Press(MapButton);
        }

        await Expect(MapPins.First).ToBeVisibleAsync();
    }

    /// <summary>Where the only marker on the map sits in the map's pane, which only the map's own pan and zoom change.</summary>
    private async Task<(double X, double Y)> PinPlace()
    {
        var place = await MapPins.EvaluateAsync<double[]>("""
            pin => {
                const box = pin.getBoundingClientRect();
                const map = pin.closest('.map-pane').getBoundingClientRect();
                return [box.left - map.left, box.top - map.top];
            }
            """);

        return (place[0], place[1]);
    }

    /// <summary>Waits until the map has stopped moving, as it glides on for a moment after a drag or a zoom.</summary>
    private async Task<(double X, double Y)> SettledPin()
    {
        var (last, reads) = ((double.NaN, double.NaN), 0);

        await WorkbenchTestReviewer.WaitFor(async () =>
        {
            var place = await PinPlace();

            reads = place == last ? reads + 1 : 0;
            last = place;

            return reads;
        }, count => count >= 6);

        return last;
    }

    /// <summary>Drags the map from a spot beside its marker: with the mouse on a desktop and a finger on a phone.</summary>
    private async Task PanTheMap(int byX, int byY)
    {
        var box = (await MapPane.BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width * 0.7, box.Y + box.Height * 0.3);

        if (IsPhone)
        {
            var cdp = await Page.Context.NewCDPSessionAsync(Page);

            await Touch(cdp, "touchStart", x, y);

            for (var step = 1; step <= 8; step++)
            {
                await Touch(cdp, "touchMove", x + byX * step / 8d, y + byY * step / 8d);
            }

            await Touch(cdp, "touchEnd", x + byX, y + byY);
        }
        else
        {
            await Page.Mouse.MoveAsync((float)x, (float)y);
            await Page.Mouse.DownAsync();
            await Page.Mouse.MoveAsync((float)x + byX, (float)y + byY, new() { Steps = 8 });
            await Page.Mouse.UpAsync();
        }
    }

    [TestMethod]
    public async Task TheGrid_Should_LoadMoreRowsAsItScrolls()
    {
        await OpenWorkbench(PageKey, "?sw-amount=many");

        var loaded = await WorkbenchTestReviewer.WaitFor(() => Names.CountAsync(), count => count > 0);

        for (var i = 0; i < 3; i++)
        {
            await Names.Last.ScrollIntoViewIfNeededAsync();
            loaded = await WorkbenchTestReviewer.WaitFor(() => Names.CountAsync(), count => count > loaded);
        }

        Assert.IsLessThan(await MapMarkers.CountAsync(), loaded, "Rows load in batches, not all at once.");
    }

    [TestMethod]
    public async Task AWideView_Should_ShowTheGridAndTheMapSideBySide()
    {
        await OpenWorkbench(PageKey, Wide);

        await Expect(ViewSwitch).ToHaveCountAsync(0);
        await Expect(ListPane).ToBeVisibleAsync();
        await Expect(MapPane).ToBeVisibleAsync();

        var list = (await ListPane.BoundingBoxAsync())!;
        var map = (await MapPane.BoundingBoxAsync())!;

        Assert.AreEqual(list.Y, map.Y, 2);
        Assert.IsGreaterThan(list.X + list.Width - 1, map.X);

        await ExpectNoSidewaysScroll();
    }

    [TestMethod]
    public async Task ANarrowView_Should_ShowTheListOrTheMapAndKeepTheChoiceAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Expect(ListButton).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(ListPane).ToBeVisibleAsync();
        await Expect(MapPane).Not.ToBeVisibleAsync();

        await Press(MapButton);

        await Expect(MapButton).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(MapPane).ToBeVisibleAsync();
        await Expect(ListPane).Not.ToBeVisibleAsync();
        await Expect(MapPins.First).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(MapButton).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(MapPane).ToBeVisibleAsync();
        await Expect(MapPins.First).ToBeVisibleAsync();

        await Press(ListButton);

        await Expect(ListPane).ToBeVisibleAsync();
        await Expect(MapPane).Not.ToBeVisibleAsync();
        await Expect(Names.First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Search_Should_FilterTheGridAndTheMapTogether()
    {
        await OpenWorkbench(PageKey);

        await Expect(MapMarkers).ToHaveCountAsync(seedCount);

        await Search.FillAsync("Rotterdam");

        await Expect(Names).ToHaveCountAsync(InRotterdam);
        await Expect(MapMarkers).ToHaveCountAsync(InRotterdam);

        // A province or a type by the name it is shown with; as each finds as many as the search before it, a building only it finds shows its result.
        await Search.FillAsync(WorkbenchStrings.ProvinceZeeland);

        await Expect(Row("Watersnoodmuseum")).ToBeVisibleAsync();
        await Expect(MapMarkers).ToHaveCountAsync(seed.Count(building => building.Province is DutchProvince.Zeeland));

        await Search.FillAsync(WorkbenchStrings.BuildingTypeStadium);

        await Expect(Row("Philips Stadion")).ToBeVisibleAsync();
        await Expect(MapMarkers).ToHaveCountAsync(seed.Count(building => building.Type is BuildingType.Stadium));

        await Search.FillAsync("Nowhere at all");

        await Expect(Names).ToHaveCountAsync(0);
        await Expect(MapMarkers).ToHaveCountAsync(0);

        await Search.FillAsync(string.Empty);

        await Expect(MapMarkers).ToHaveCountAsync(seedCount);
        await Expect(Names.First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task APressRightAfterASearch_Should_NotGetLost()
    {
        await OpenWorkbench(PageKey);

        await Search.FillAsync("Rotterdam");
        await Expect(Names).ToHaveCountAsync(InRotterdam);

        await Press(Row("Euromast").GetByRole(AriaRole.Rowheader));

        await Expect(Row("Euromast")).ToHaveAttributeAsync("aria-selected", "true");

        await Search.FillAsync("Euromast");
        await Expect(Names).ToHaveCountAsync(1);

        await OpenEditorOf(Row("Euromast"));

        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync("Euromast");
    }

    [TestMethod]
    public async Task TheColumns_Should_SortByNameYearAndTypeAsTheyAreShown()
    {
        var byName = seed.Select(building => building.Name).Order(StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: false)).ToArray();
        var firstTypeShown = seed.Select(building => TypeName(building.Type)).Order(StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: false)).First();

        await OpenWorkbench(PageKey, Wide);

        await Press(ColumnHeader(WorkbenchStrings.BuildingName));

        await Expect(Names.First).ToHaveTextAsync(byName[0]);
        await Expect(SortedColumn("ascending")).ToHaveCountAsync(1);

        await Press(ColumnHeader(WorkbenchStrings.BuildingName));

        await Expect(Names.First).ToHaveTextAsync(byName[^1]);
        await Expect(SortedColumn("descending")).ToHaveCountAsync(1);

        await Press(ColumnHeader(WorkbenchStrings.BuildingYear));

        await Expect(Names.First).ToHaveTextAsync(seed.MinBy(building => building.Year)!.Name);

        await Press(ColumnHeader(WorkbenchStrings.BuildingYear));

        await Expect(Names.First).ToHaveTextAsync(seed.MaxBy(building => building.Year)!.Name);

        // By the type's name as it is shown, not by the order the types are declared in.
        await Press(ColumnHeader(WorkbenchStrings.BuildingType));

        await Expect(SortedColumn("ascending")).ToHaveCountAsync(1);
        await Expect(Row(await Names.First.InnerTextAsync())).ToContainTextAsync(firstTypeShown);
    }

    [TestMethod]
    public async Task TheFilterRow_Should_FilterByNameYearAndType()
    {
        await OpenWorkbench(PageKey, Wide);

        var name = FilterOf(WorkbenchStrings.BuildingName, AriaRole.Textbox);
        var year = FilterOf(WorkbenchStrings.BuildingYear, AriaRole.Textbox);

        await name.FillAsync("toren");

        await Expect(Names).ToHaveCountAsync(seed.Count(building => building.Name.Contains("toren", StringComparison.OrdinalIgnoreCase)));

        await name.FillAsync(string.Empty);
        await year.FillAsync("1885");

        await Expect(Names).ToHaveTextAsync(seed.Where(building => building.Year is 1885).Select(building => building.Name).ToArray());

        await year.FillAsync(string.Empty);
        await FilterOf(WorkbenchStrings.BuildingType, AriaRole.Combobox).SelectOptionAsync(BuildingType.Stadium.ToString());

        await Expect(Names).ToHaveCountAsync(seed.Count(building => building.Type is BuildingType.Stadium));
    }

    [TestMethod]
    public async Task ExportCsv_Should_DownloadTheFilteredBuildings()
    {
        await OpenWorkbench(PageKey);

        await Search.FillAsync("Rotterdam");
        await Expect(Names).ToHaveCountAsync(InRotterdam);

        var download = await Page.RunAndWaitForDownloadAsync(() => Press(ListPane.GetByRole(AriaRole.Button, new() { Name = AppStrings.DataGridExportCsvText, Exact = true })));

        var path = await download.PathAsync();
        var text = await File.ReadAllTextAsync(path);

        Assert.Contains("Euromast", text);
        Assert.DoesNotContain("Rijksmuseum", text);
    }

    [TestMethod]
    public async Task SelectingARow_Should_MarkItAndKeepItAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Press(Row("Westerkerk").GetByRole(AriaRole.Rowheader));

        await Expect(Row("Westerkerk")).ToHaveAttributeAsync("aria-selected", "true");

        await ReloadTheView();

        await Expect(Row("Westerkerk")).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod]
    public async Task SelectingARow_Should_MarkItsMarkerOnTheMapBesideIt()
    {
        await OpenWorkbench(PageKey, Wide);

        // A search leaves it alone in Amsterdam, out of the cluster it sits in over the whole country.
        await Search.FillAsync("Rijksmuseum");
        var unselected = await MapPin("Rijksmuseum").GetAttributeAsync("src");
        await Search.ClearAsync();
        await Expect(MapPin("Rijksmuseum")).ToHaveCountAsync(0);

        await Press(Row("Rijksmuseum").GetByRole(AriaRole.Rowheader));

        await Expect(MapPin("Rijksmuseum")).ToBeVisibleAsync();
        await Expect(MapPin("Rijksmuseum")).Not.ToHaveAttributeAsync("src", unselected!);
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task PressingAMarker_Should_SelectItsRow(WorkbenchSurface surface)
    {
        await OpenWorkbench(PageKey);

        await Search.FillAsync("Euromast");
        await Expect(Names).ToHaveCountAsync(1);

        await Press(MapButton);
        await Expect(MapPins).ToHaveCountAsync(1);

        var unselected = await MapPins.GetAttributeAsync("src");
        var map = await MapPane.BoundingBoxAsync();
        var marker = await MapPins.BoundingBoxAsync();

        // Where it stands on the screen, as nothing scrolls it into place for a person, and a map that doesn't fit on the screen stays put under the press.
        await (IsPhone ? Page.Touchscreen.TapAsync(marker!.X + marker.Width / 2, marker.Y + marker.Height / 2) : Page.Mouse.ClickAsync(marker!.X + marker.Width / 2, marker.Y + marker.Height / 2));

        Assert.AreEqual(map!.Y, (await MapPane.BoundingBoxAsync())!.Y, 1);

        await Expect(MapPins).Not.ToHaveAttributeAsync("src", unselected!);

        await Press(ListButton);

        await Expect(Row("Euromast")).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task DoublePressingAMarker_Should_OpenItsEditor(WorkbenchSurface surface)
    {
        await OpenWorkbench(PageKey, IsPhone ? string.Empty : Wide);

        await Search.FillAsync("Euromast");
        await Expect(Names).ToHaveCountAsync(1);

        if (IsPhone)
        {
            await Press(MapButton);
        }

        await Expect(MapPins).ToHaveCountAsync(1);

        await DoublePress(MapPins);

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsEditTitle)).ToBeVisibleAsync();
        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync("Euromast");
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task DoublePressingTheMap_Should_AddABuildingThereOnlyInsideTheCountry(WorkbenchSurface surface)
    {
        await OpenTheMapWithFewBuildings();

        var box = (await MapPane.BoundingBoxAsync())!;

        await DoublePressAt(box.X + box.Width * 0.95f, box.Y + box.Height * 0.08f);

        await Expect(Notice(WorkbenchStrings.BuildingsOutsideTitle)).ToBeVisibleAsync();
        await Expect(Editor).ToHaveCountAsync(0);

        await DoublePressAt(box.X + box.Width * 0.6f, box.Y + box.Height * 0.4f);

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToBeVisibleAsync();
        await Expect(Field(WorkbenchStrings.BuildingLatitude)).ToHaveValueAsync(new Regex(@"^5[0-3]\.\d+$"));
        await Expect(Field(WorkbenchStrings.BuildingLongitude)).ToHaveValueAsync(new Regex(@"^[3-7]\.\d+$"));
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task TheMapsPanAndZoom_Should_StayAfterAReload(WorkbenchSurface surface)
    {
        await OpenWorkbench(PageKey, IsPhone ? string.Empty : Wide);

        await Search.FillAsync("Euromast");
        await Expect(Names).ToHaveCountAsync(1);

        if (IsPhone)
        {
            await Press(MapButton);
        }

        await Expect(MapPins).ToHaveCountAsync(1);

        var fitted = await SettledPin();

        await Press(MapPane.Locator(".leaflet-control-zoom-in"));
        await WorkbenchTestReviewer.WaitFor(PinPlace, place => place != fitted);

        var zoomed = await SettledPin();

        await PanTheMap(byX: -40, byY: -30);
        await WorkbenchTestReviewer.WaitFor(PinPlace, place => place != zoomed);

        var left = await SettledPin();

        await ReloadTheView();

        await Expect(MapPins).ToHaveCountAsync(1);

        await WorkbenchTestReviewer.WaitFor(PinPlace, place => Math.Abs(place.X - left.X) <= 2 && Math.Abs(place.Y - left.Y) <= 2);
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task TheDeleteQuestion_Should_SpeakTheViewsLanguage()
    {
        await OpenWorkbench(PageKey, "?culture=fa-IR");

        var dialog = View().GetByRole(AriaRole.Alertdialog, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.BuildingsDeleteTitle)) });

        await Press(View().GetByRole(AriaRole.Grid).GetByRole(AriaRole.Button, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.BuildingsDelete)), Exact = true }).First);

        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.Cancel)), Exact = true })).ToBeVisibleAsync();
        await Expect(dialog.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^(Ok|Cancel)$", RegexOptions.IgnoreCase) })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task SwitchingToTheMap_Should_ShowTheBuildingSelectedInTheList()
    {
        await OpenWorkbench(PageKey);

        await Press(Row("Rijksmuseum").GetByRole(AriaRole.Rowheader));
        await Expect(Row("Rijksmuseum")).ToHaveAttributeAsync("aria-selected", "true");

        await Press(MapButton);

        await Expect(MapPin("Rijksmuseum")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AnAdmin_Should_AddABuildingThatShowsInTheGridAndOnTheMapAndStays()
    {
        var name = $"Museum {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey);

        await AddABuilding(name, "Otterlo");

        await Expect(MapMarkers).ToHaveCountAsync(seedCount + 1);

        await Search.FillAsync(name);

        await Expect(Names).ToHaveTextAsync([name]);
        await Expect(Row(name)).ToHaveAttributeAsync("aria-selected", "true");

        await ReloadTheView();

        await Expect(Names).ToHaveTextAsync([name]);
    }

    [TestMethod]
    public async Task TheEditor_Should_KeepEveryFieldOfANewBuilding()
    {
        var name = $"Tower {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey);

        await Press(AddBuilding);

        await Field(WorkbenchStrings.BuildingName).FillAsync(name);
        await Field(WorkbenchStrings.BuildingCity).FillAsync("Maastricht");
        await Pick(Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.BuildingProvince }), WorkbenchStrings.ProvinceLimburg);
        await Pick(Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.BuildingType }), WorkbenchStrings.BuildingTypeTower);

        await Field(WorkbenchStrings.BuildingYear).FillAsync("1999");
        await Field(WorkbenchStrings.BuildingYear).BlurAsync();
        await Field(WorkbenchStrings.BuildingHeight).FillAsync("42.5");
        await Field(WorkbenchStrings.BuildingHeight).BlurAsync();
        await Field(WorkbenchStrings.BuildingFloors).FillAsync("12");
        await Field(WorkbenchStrings.BuildingFloors).BlurAsync();
        await Field(WorkbenchStrings.BuildingLatitude).FillAsync("50.85");
        await Field(WorkbenchStrings.BuildingLatitude).BlurAsync();
        await Field(WorkbenchStrings.BuildingLongitude).FillAsync("5.69");
        await Field(WorkbenchStrings.BuildingLongitude).BlurAsync();

        await Press(Save);

        await Expect(Notice(Saved(name))).ToBeVisibleAsync();
        await Search.FillAsync(name);
        await Expect(Row(name)).ToContainTextAsync("Maastricht");
        await Expect(Row(name)).ToContainTextAsync(WorkbenchStrings.ProvinceLimburg);

        await OpenEditorOf(Row(name));

        await Expect(Field(WorkbenchStrings.BuildingYear)).ToHaveValueAsync("1999");
        await Expect(Field(WorkbenchStrings.BuildingHeight)).ToHaveValueAsync("42.5");
        await Expect(Field(WorkbenchStrings.BuildingFloors)).ToHaveValueAsync("12");
        await Expect(Field(WorkbenchStrings.BuildingLatitude)).ToHaveValueAsync("50.85");
        await Expect(Field(WorkbenchStrings.BuildingLongitude)).ToHaveValueAsync("5.69");
        await Expect(Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.BuildingType })).ToContainTextAsync(WorkbenchStrings.BuildingTypeTower);
        await Expect(Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.BuildingProvince })).ToContainTextAsync(WorkbenchStrings.ProvinceLimburg);
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseABuildingWithoutANameOrACity()
    {
        await OpenWorkbench(PageKey);

        await Press(AddBuilding);
        await Field(WorkbenchStrings.BuildingName).FillAsync("   ");
        await Press(Save);

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsNameRequired)).ToBeVisibleAsync();
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsCityRequired)).ToBeVisibleAsync();
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToBeVisibleAsync();
        await Expect(MapMarkers).ToHaveCountAsync(seedCount);

        await Field(WorkbenchStrings.BuildingName).FillAsync("Named at last");
        await Field(WorkbenchStrings.BuildingName).BlurAsync();

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsNameRequired)).ToHaveCountAsync(0);
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsCityRequired)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseAWrongYearOrAPlaceOutsideTheCountry()
    {
        await OpenWorkbench(PageKey);

        await Press(AddBuilding);
        await Field(WorkbenchStrings.BuildingName).FillAsync("Cologne Cathedral");
        await Field(WorkbenchStrings.BuildingCity).FillAsync("Cologne");
        await Field(WorkbenchStrings.BuildingYear).FillAsync("500");
        await Field(WorkbenchStrings.BuildingYear).BlurAsync();
        await Field(WorkbenchStrings.BuildingLatitude).FillAsync("50.9413");
        await Field(WorkbenchStrings.BuildingLatitude).BlurAsync();
        await Field(WorkbenchStrings.BuildingLongitude).FillAsync("6.9583");
        await Field(WorkbenchStrings.BuildingLongitude).BlurAsync();
        await Press(Save);

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsYearInvalid)).ToBeVisibleAsync();
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsOutsideBody)).ToBeVisibleAsync();
        await Expect(MapMarkers).ToHaveCountAsync(seedCount);

        await Field(WorkbenchStrings.BuildingYear).FillAsync((DateTime.Now.Year + 1).ToString(CultureInfo.InvariantCulture));
        await Field(WorkbenchStrings.BuildingYear).BlurAsync();
        await Press(Save);

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsYearInvalid)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task CancelAndClose_Should_DropTheDraft()
    {
        await OpenWorkbench(PageKey);

        await Press(AddBuilding);
        await Field(WorkbenchStrings.BuildingName).FillAsync("Never saved");
        await Press(Cancel);

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToHaveCountAsync(0);

        await Press(AddBuilding);

        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync(string.Empty);

        await Field(WorkbenchStrings.BuildingName).FillAsync("Never saved either");
        await Press(Editor.Locator(".editor-header").GetByRole(AriaRole.Button));

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToHaveCountAsync(0);
        await Expect(MapMarkers).ToHaveCountAsync(seedCount);

        await ReloadTheView();

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheDraft_Should_ReopenAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Press(AddBuilding);
        await Field(WorkbenchStrings.BuildingName).FillAsync("Half typed");
        await Field(WorkbenchStrings.BuildingName).BlurAsync();

        await ReloadTheView();

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToBeVisibleAsync();
        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync("Half typed");
    }

    [TestMethod]
    public async Task Editing_Should_ChangeTheRowAndStayAfterAReloadButCancelShouldNot()
    {
        var name = $"Rijksmuseum {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey);

        await OpenEditorOf(Row("Rijksmuseum"));

        await Field(WorkbenchStrings.BuildingName).FillAsync("Changed my mind");
        await Press(Cancel);

        await Expect(Names.First).ToHaveTextAsync("Rijksmuseum");

        await OpenEditorOf(Row("Rijksmuseum"));

        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync("Rijksmuseum");

        await Field(WorkbenchStrings.BuildingName).FillAsync(name);
        await Press(Save);

        await Expect(Notice(Saved(name))).ToBeVisibleAsync();
        await Expect(Names.First).ToHaveTextAsync(name);
        await Expect(MapMarkers).ToHaveCountAsync(seedCount);

        await ReloadTheView();

        await Expect(Names.First).ToHaveTextAsync(name);
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task DoublePressingARow_Should_OpenItsEditor(WorkbenchSurface surface)
    {
        await OpenWorkbench(PageKey);

        await DoublePress(Row("Westerkerk").GetByRole(AriaRole.Rowheader));

        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync("Westerkerk");
    }

    [TestMethod]
    public async Task DeletingABuilding_Should_AskFirstAndStayDeletedAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await AskToDelete(Row("Rijksmuseum"));

        await Press(DialogButton(WorkbenchStrings.Cancel));

        await Expect(DeleteDialog).ToHaveCountAsync(0);
        await Expect(Row("Rijksmuseum")).ToHaveCountAsync(1);

        await AskToDelete(Row("Rijksmuseum"));

        await Expect(DeleteDialog).ToContainTextAsync("Rijksmuseum");

        await Press(DialogButton(AppStrings.Delete));

        await Expect(Notice(Deleted("Rijksmuseum"))).ToBeVisibleAsync();
        await Expect(Row("Rijksmuseum")).ToHaveCountAsync(0);
        await Expect(MapMarkers).ToHaveCountAsync(seedCount - 1);

        await ReloadTheView();

        await Expect(MapMarkers).ToHaveCountAsync(seedCount - 1);
        await Expect(Row("Rijksmuseum")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheDeleteKeyOnTheMap_Should_AskToDeleteTheSelectedBuilding()
    {
        await OpenWorkbench(PageKey, Wide);

        await Press(Row("Rijksmuseum").GetByRole(AriaRole.Rowheader));
        await Expect(Row("Rijksmuseum")).ToHaveAttributeAsync("aria-selected", "true");

        await MapPane.Locator(".leaflet-container").FocusAsync();
        await Page.Keyboard.PressAsync("Delete");

        await Expect(DeleteDialog).ToContainTextAsync("Rijksmuseum");

        await Press(DialogButton(AppStrings.Delete));

        await Expect(Notice(Deleted("Rijksmuseum"))).ToBeVisibleAsync();
        await Expect(Row("Rijksmuseum")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ADemoUser_Should_NotBeOfferedToChangeTheBuildingsInAnyWay()
    {
        await OpenWorkbench(PageKey, $"{Wide}&user=2&sw-amount=few");

        await Expect(Names.First).ToBeVisibleAsync();
        await Expect(AddBuilding).ToHaveCountAsync(0);
        await Expect(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsEdit })).ToHaveCountAsync(0);
        await Expect(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsDelete })).ToHaveCountAsync(0);
        await Expect(View().GetByText(WorkbenchStrings.BuildingsMapHint)).ToHaveCountAsync(0);

        await DoublePress(Row("Rijksmuseum").GetByRole(AriaRole.Rowheader));

        await Expect(Row("Rijksmuseum")).ToHaveAttributeAsync("aria-selected", "true");

        var box = (await MapPane.BoundingBoxAsync())!;

        await DoublePressAt(box.X + box.Width * 0.6f, box.Y + box.Height * 0.4f);

        await Press(MapPane.Locator(".leaflet-control-zoom-in"));

        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsEditTitle)).ToHaveCountAsync(0);
        await Expect(Editor.GetByText(WorkbenchStrings.BuildingsAddTitle)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheCardsOption_Should_ListTheBuildingsAsCardsAndTableShouldComeBack()
    {
        await OpenWorkbench(PageKey);

        await UseTheTools(WorkbenchStrings.BuildingsVariantCards);

        await Expect(Page).ToHaveURLAsync(new Regex("variant=cards"));
        await Expect(Cards).ToHaveCountAsync(seedCount);
        await Expect(Grid).ToHaveCountAsync(0);

        await UseTheTools(WorkbenchStrings.BuildingsVariantTable);

        await Expect(Page).Not.ToHaveURLAsync(new Regex("variant=cards"));
        await Expect(Cards).ToHaveCountAsync(0);
        await Expect(Names.First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheCards_Should_SelectSearchEditAndDelete()
    {
        var name = $"Rijksmuseum {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey, "?variant=cards");

        await Press(Card("Westerkerk").Locator(".card-main"));

        await Expect(Card("Westerkerk")).ToHaveClassAsync(new Regex("selected"));

        await Search.FillAsync("Rotterdam");

        await Expect(Cards).ToHaveCountAsync(InRotterdam);

        await Search.FillAsync(string.Empty);

        await Expect(Cards).ToHaveCountAsync(seedCount);

        await OpenEditorOf(Card("Rijksmuseum"));

        await Field(WorkbenchStrings.BuildingName).FillAsync(name);
        await Press(Save);

        await Expect(Card(name)).ToBeVisibleAsync();
        await Expect(Card("Rijksmuseum")).ToHaveCountAsync(0);

        await AskToDelete(Card(name));
        await Press(DialogButton(AppStrings.Delete));

        await Expect(Card(name)).ToHaveCountAsync(0);
        await Expect(Cards).ToHaveCountAsync(seedCount - 1);
    }

    [TestMethod]
    public async Task DoublePressingACard_Should_OpenItsEditor()
    {
        await OpenWorkbench(PageKey, "?variant=cards");

        await DoublePress(Card("Westerkerk").Locator(".card-main"));

        await Expect(Field(WorkbenchStrings.BuildingName)).ToHaveValueAsync("Westerkerk");
    }

    [TestMethod]
    public async Task LongNames_Should_StillFitInTheGridAndOnTheCards()
    {
        await OpenWorkbench(PageKey, "?sw-names=long");

        await Expect(Names.First).ToContainTextAsync("Rijksmuseum");
        await Expect(Names.First).Not.ToHaveTextAsync("Rijksmuseum");

        await ExpectNoSidewaysScroll();

        await OpenWorkbench(PageKey, "?variant=cards&sw-names=long");

        await Expect(Cards.First).ToContainTextAsync(BuildingSeed.Lengthen(seed[0]).Name);

        await ExpectNoSidewaysScroll();
    }

    [TestMethod]
    public async Task AnEditWhileASwitchReshapesTheList_Should_StayOnThePageAndNotBeSaved()
    {
        var name = $"Renamed {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey, "?sw-names=long");

        await OpenEditorOf(Grid.GetByRole(AriaRole.Row).Filter(new() { HasText = "Rijksmuseum" }).First);

        await Field(WorkbenchStrings.BuildingName).FillAsync(name);
        await Press(Save);

        await Expect(Names.First).ToHaveTextAsync(name);

        await ReloadTheView();

        await Expect(Names.First).ToContainTextAsync("Rijksmuseum");
    }

    [TestMethod]
    public async Task Empty_Should_SayThereIsNothingAndStillOfferAdding()
    {
        var name = $"First {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey, "?data=empty");

        await Expect(ListPane).ToContainTextAsync(WorkbenchStrings.BuildingsEmptyTitle);
        await Expect(MapMarkers).ToHaveCountAsync(0);
        await Expect(AddBuilding).ToBeEnabledAsync();

        await AddABuilding(name, "Delft");

        await Expect(Names).ToHaveTextAsync([name]);
        await Expect(ListPane).Not.ToContainTextAsync(WorkbenchStrings.BuildingsEmptyTitle);
    }
}
