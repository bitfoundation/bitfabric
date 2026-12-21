using Boilerplate.Workbench.Components.Pages.Showcases.Shifts.Data;

namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>The shift planner in a view: the week summary, its modes, views and dates, the staff and role filters, adding, editing, moving and deleting a shift with the editor's checks, the empty state, and all of it after a reload.</summary>
[TestClass, TestCategory("UITest")]
public class ShiftsUITests : ShowcaseUITest
{
    private const string PageKey = "shifts";

    private static readonly DateTime today = DateTime.Today;

    /// <summary>Which day of its week today is, the position in each person's pattern.</summary>
    private static int TodayIndex => (today - ShiftsService.WeekStart(today)).Days;

    private static string NameOf(ShiftStaff member) => WorkbenchStrings.ResourceManager.GetString(member.NameKey)!;

    private static string RoleName(ShiftRole role) => WorkbenchStrings.ResourceManager.GetString($"ShiftsRole{role}")!;

    private static ShiftStaff FreeToday => ShiftsService.Staff.First(member => member.Pattern[TodayIndex] == '-');

    private static ShiftStaff WorkingToday => ShiftsService.Staff.First(member => member.Pattern[TodayIndex] != '-');

    private static int ShiftsToday => ShiftsService.Staff.Count(member => member.Pattern[TodayIndex] != '-');

    /// <summary>A person's sample shift today: its title and hours, as the seed gives them.</summary>
    private static (string Title, int Start, int End) TodaysShiftOf(ShiftStaff member) => member.Pattern[TodayIndex] switch
    {
        'O' => (WorkbenchStrings.ShiftsOpening, 7, 15),
        'M' => (WorkbenchStrings.ShiftsMidday, 10, 18),
        'B' => (WorkbenchStrings.ShiftsBakery, 7, 13),
        _ => (WorkbenchStrings.ShiftsClosing, 11, 19)
    };

    private static readonly Regex summary = new(Regex.Escape(WorkbenchStrings.ShiftsSummary).Replace(@"\{0}", @"(\d+)").Replace(@"\{1}", @"([\d.]+)"));

    private ILocator Calendar => View().Locator(".calendar");

    private ILocator Events => Calendar.Locator("[data-bit-bfc-event]");

    private ILocator Rows => Calendar.Locator(".staff");

    private ILocator Heading => Calendar.Locator(".bit-bfc-header-title");

    private ILocator AddEvent => ViewButton(WorkbenchStrings.CalendarAddEventButton);

    private ILocator Filters => View().Locator(".filters");

    private ILocator StaffFilter => Filters.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsStaffLabel });

    private ILocator RoleFilter => Filters.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsRoleLabel });

    private ILocator Editor => View().Locator(".bit-mdl-ctn.editor-modal");

    private ILocator ShiftName => Editor.GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.ShiftsNameLabel });

    private ILocator StaffField => Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsStaffLabel });

    private ILocator RoleField => Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsRoleLabel });

    private ILocator DayField => Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsDayLabel });

    private ILocator Starts => Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsStartsLabel });

    private ILocator Ends => Editor.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ShiftsEndsLabel });

    private ILocator Save => Editor.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Save, Exact = true });

    private ILocator Cancel => Editor.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Cancel, Exact = true });

    private ILocator Delete => Editor.GetByRole(AriaRole.Button, new() { Name = AppStrings.Delete, Exact = true });

    private ILocator NewShiftTitle => Editor.GetByText(WorkbenchStrings.ShiftsAddTitle);

    private ILocator EditShiftTitle => Editor.GetByText(WorkbenchStrings.ShiftsEditTitle);

    private ILocator Tab(string name) => Calendar.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private ILocator Panel(string mode, string view) => Calendar.GetByRole(AriaRole.Tabpanel, new() { Name = $"{mode} {view}", Exact = true });

    private ILocator Slot(ShiftStaff member, string time) => Calendar.GetByRole(AriaRole.Button, new() { Name = $"{WorkbenchStrings.CalendarAddEventHoverHint}, {NameOf(member)}, {time}", Exact = true });

    /// <summary>The shift with this title and hours on the timeline.</summary>
    private ILocator ShiftAt(string title, int start, int end) => Calendar.GetByRole(AriaRole.Button, new() { Name = $"{title}, {start:00}:00 - {end:00}:00", Exact = true });

    private ILocator ShiftsNamed(string title) => Calendar.GetByRole(AriaRole.Button, new() { NameRegex = new Regex($"^{Regex.Escape(title)},") });

    /// <summary>A person's sample shift today, by the id the seed gives it.</summary>
    private ILocator SampleShiftToday(ShiftStaff member) => Calendar.Locator($"[data-bit-bfc-event='s{21 + TodayIndex}-{ShiftsService.Staff.ToList().IndexOf(member)}']");

    private ILocator Summary(int shifts, double hours) => View().GetByText(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ShiftsSummary, shifts, hours.ToString("0.#", CultureInfo.CurrentCulture)));

    /// <summary>The shifts and hours the week summary counts once today's shifts show.</summary>
    private async Task<(int Shifts, double Hours)> WeekSummary()
    {
        await Expect(Events.First).ToBeAttachedAsync();

        var match = summary.Match(await View().GetByText(summary).InnerTextAsync());

        return (int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(match.Groups[2].Value, CultureInfo.CurrentCulture));
    }

    private static string Short(DateTime date) => date.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);

    /// <summary>Closes a dropdown's panel by pressing the page beside it.</summary>
    private async Task PressBesideThePanel()
    {
        var overlay = View().Locator(".bit-drp-ovl").Locator("visible=true");
        var beside = new Position { X = 8, Y = 300 };

        await (IsPhone ? overlay.TapAsync(new() { Position = beside }) : overlay.ClickAsync(new() { Position = beside }));
    }

    /// <summary>Changes a filter's choices in its panel, then closes the panel.</summary>
    private async Task ToggleInFilter(ILocator filter, params string[] options)
    {
        await Press(filter);

        foreach (var option in options)
        {
            var item = VisibleOption(option);
            var wasSelected = await item.GetAttributeAsync("aria-selected");

            await Press(item);
            await Expect(item).Not.ToHaveAttributeAsync("aria-selected", wasSelected!);
        }

        await PressBesideThePanel();
    }

    private async Task PickInEditor(ILocator field, string option)
    {
        await Press(field);
        await Press(VisibleOption(option));
    }

    /// <summary>Sets the hour of a time field in its clock, then closes the clock by pressing beside it.</summary>
    private async Task SetHour(ILocator field, int hour)
    {
        await Press(field);
        await Expect(field).ToHaveAttributeAsync("aria-expanded", "true");
        await OpenPopups.Last.GetByRole(AriaRole.Spinbutton).First.FillAsync(hour.ToString(CultureInfo.InvariantCulture));
        await Press(View().Locator(".bit-tpc-ovl").Locator("visible=true"));
        await Expect(field).ToHaveValueAsync($"{hour:00}:00");
    }

    /// <summary>Picks a day in the day field's calendar, in this month or the next.</summary>
    private async Task PickDay(DateTime day)
    {
        await Press(DayField);

        if (day.Month != today.Month)
        {
            // The month button is on the top edge of the date picker's panel. Its box stays the same from one frame to the next,
            // yet Playwright's click and tap never find it stable there, so the click goes to the button itself. This branch
            // only runs in the last days of a month, which is why it went unnoticed.
            var nextMonth = OpenPopups.Last.GetByRole(AriaRole.Button, new() { Name = "Go to next month", Exact = true });
            await Expect(nextMonth).ToBeVisibleAsync();
            await nextMonth.DispatchEventAsync("click");
        }

        await Press(OpenPopups.Last.GetByRole(AriaRole.Gridcell, new() { Name = day.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture), Exact = true }));
    }

    /// <summary>Adds a shift by pressing a free person's empty slot at 10:00, which makes it four hours long.</summary>
    private async Task AddAtTen(string name)
    {
        await Press(Slot(FreeToday, "10:00"));
        await Expect(NewShiftTitle).ToBeVisibleAsync();
        await ShiftName.FillAsync(name);
        await Press(Save);
        await Expect(ShiftAt(name, 10, 14)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheWeekSummary_Should_CountTheWeekShown()
    {
        await OpenWorkbench(PageKey);

        var (shifts, hours) = await WeekSummary();

        await Press(Tab(WorkbenchStrings.CalendarViewWeek));
        await Press(ViewButton(WorkbenchStrings.CalendarNextButtonTitle));

        // Next week has the stocktake and a day off.
        await Expect(View().GetByText(summary)).ToBeVisibleAsync();
        await Expect(Summary(shifts, hours)).ToHaveCountAsync(0);

        await Press(ViewButton(WorkbenchStrings.CalendarTodayButton));

        await Expect(Summary(shifts, hours)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheViewsAndModes_Should_SwitchAndStayAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Expect(Tab(WorkbenchStrings.CalendarViewAgenda)).ToHaveCountAsync(0);

        await Press(Tab(WorkbenchStrings.CalendarViewWeek));

        await Expect(Panel(WorkbenchStrings.CalendarModeTimeline, WorkbenchStrings.CalendarViewWeek)).ToBeVisibleAsync();

        await Press(Tab(WorkbenchStrings.CalendarViewMonth));

        await Expect(Panel(WorkbenchStrings.CalendarModeTimeline, WorkbenchStrings.CalendarViewMonth)).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(Tab(WorkbenchStrings.CalendarViewMonth)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Panel(WorkbenchStrings.CalendarModeTimeline, WorkbenchStrings.CalendarViewMonth)).ToBeVisibleAsync();

        await Press(Tab(WorkbenchStrings.CalendarModeEvent));
        await Press(Tab(WorkbenchStrings.CalendarViewAgenda));

        var agenda = Panel(WorkbenchStrings.CalendarModeEvent, WorkbenchStrings.CalendarViewAgenda);

        await Expect(agenda).ToBeVisibleAsync();
        await Expect(agenda.GetByRole(AriaRole.Heading).First).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(agenda).ToBeVisibleAsync();

        await Press(Tab(WorkbenchStrings.CalendarModeTimeline));

        await Expect(Tab(WorkbenchStrings.CalendarViewAgenda)).ToHaveCountAsync(0);
        await Expect(Rows).ToHaveCountAsync(ShiftsService.Staff.Count);
    }

    [TestMethod]
    public async Task AShiftFoundInTheAgenda_Should_OpenItsEditor()
    {
        await OpenWorkbench(PageKey);

        await Press(Tab(WorkbenchStrings.CalendarModeEvent));
        await Press(Tab(WorkbenchStrings.CalendarViewAgenda));

        var agenda = Panel(WorkbenchStrings.CalendarModeEvent, WorkbenchStrings.CalendarViewAgenda);

        await agenda.GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.CalendarSearchEventsPlaceholder }).FillAsync(WorkbenchStrings.ShiftsBakery);

        await Expect(agenda.GetByRole(AriaRole.Button).First).ToContainTextAsync(WorkbenchStrings.ShiftsBakery);
        await Expect(agenda.GetByRole(AriaRole.Button).Filter(new() { HasText = WorkbenchStrings.ShiftsOpening })).ToHaveCountAsync(0);

        await Press(agenda.GetByRole(AriaRole.Button).Filter(new() { HasText = WorkbenchStrings.ShiftsBakery }).First);

        await Expect(EditShiftTitle).ToBeVisibleAsync();
        await Expect(ShiftName).ToHaveValueAsync(WorkbenchStrings.ShiftsBakery);
    }

    [TestMethod]
    public async Task TheDateButtons_Should_MoveAndComeBackAndKeepTheDateAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Press(ViewButton(WorkbenchStrings.CalendarNextButtonTitle));

        await Expect(Heading).ToHaveTextAsync(Short(today.AddDays(1)));

        await ReloadTheView();

        await Expect(Heading).ToHaveTextAsync(Short(today.AddDays(1)));

        await Press(ViewButton(WorkbenchStrings.CalendarPreviousButtonTitle));
        await Press(ViewButton(WorkbenchStrings.CalendarPreviousButtonTitle));

        await Expect(Heading).ToHaveTextAsync(Short(today.AddDays(-1)));

        await Press(ViewButton(WorkbenchStrings.CalendarTodayButton));

        await Expect(Heading).ToHaveTextAsync(Short(today));
        await Expect(Events).ToHaveCountAsync(ShiftsToday);
    }

    [TestMethod]
    public async Task TheStaffFilter_Should_HideSomeonesRowAndStayAfterAReload()
    {
        await OpenWorkbench(PageKey);

        var hidden = WorkingToday;

        await Expect(StaffFilter).ToContainTextAsync(WorkbenchStrings.ShiftsAllStaff);

        await ToggleInFilter(StaffFilter, NameOf(hidden));

        await Expect(Rows).ToHaveCountAsync(ShiftsService.Staff.Count - 1);
        await Expect(Calendar.GetByText(NameOf(hidden), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Events).ToHaveCountAsync(ShiftsToday - 1);
        await Expect(StaffFilter).Not.ToContainTextAsync(WorkbenchStrings.ShiftsAllStaff);
        await Expect(StaffFilter).Not.ToContainTextAsync(NameOf(hidden));

        await ReloadTheView();

        await Expect(Rows).ToHaveCountAsync(ShiftsService.Staff.Count - 1);

        await ToggleInFilter(StaffFilter, NameOf(hidden));

        await Expect(Rows).ToHaveCountAsync(ShiftsService.Staff.Count);
        await Expect(StaffFilter).ToContainTextAsync(WorkbenchStrings.ShiftsAllStaff);
    }

    [TestMethod]
    public async Task TheRoleFilter_Should_HideThatRolesShiftsButNotThePeople()
    {
        await OpenWorkbench(PageKey);

        await Press(Tab(WorkbenchStrings.CalendarViewMonth));

        await Expect(ShiftsNamed(WorkbenchStrings.ShiftsBakery).First).ToBeAttachedAsync();
        await Expect(RoleFilter).ToContainTextAsync(WorkbenchStrings.ShiftsAllRoles);

        await ToggleInFilter(RoleFilter, WorkbenchStrings.ShiftsRoleBaker);

        await Expect(ShiftsNamed(WorkbenchStrings.ShiftsBakery)).ToHaveCountAsync(0);
        await Expect(ShiftsNamed(WorkbenchStrings.ShiftsOpening).First).ToBeAttachedAsync();
        await Expect(Rows).ToHaveCountAsync(ShiftsService.Staff.Count);
        await Expect(RoleFilter).Not.ToContainTextAsync(WorkbenchStrings.ShiftsRoleBaker);

        await ReloadTheView();

        await Expect(ShiftsNamed(WorkbenchStrings.ShiftsBakery)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AddingAShiftInAnEmptySlot_Should_ShowItCountItAndKeepItAfterAReload()
    {
        var name = $"Stocking {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey);

        var (shifts, hours) = await WeekSummary();

        await Press(Slot(FreeToday, "10:00"));

        // The slot's person, their role, its day and an hour from it.
        await Expect(NewShiftTitle).ToBeVisibleAsync();
        await Expect(StaffField).ToContainTextAsync(NameOf(FreeToday));
        await Expect(RoleField).ToContainTextAsync(RoleName(FreeToday.Role));
        await Expect(DayField).ToHaveValueAsync(today.ToString("M/d/yyyy", CultureInfo.CurrentCulture));
        await Expect(Starts).ToHaveValueAsync("10:00");
        await Expect(Delete).ToHaveCountAsync(0);

        await ShiftName.FillAsync(name);
        await Press(Save);

        await Expect(ShiftAt(name, 10, 14)).ToBeVisibleAsync();
        await Expect(Notice(WorkbenchStrings.ShiftsSaved)).ToBeVisibleAsync();
        await Expect(Summary(shifts + 1, hours + 4)).ToBeVisibleAsync();
        await Expect(Editor).Not.ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(ShiftAt(name, 10, 14)).ToBeVisibleAsync();
        await Expect(Summary(shifts + 1, hours + 4)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheAddButton_Should_OpenTheEditorAndCancelShouldAddNothing()
    {
        var baker = ShiftsService.Staff.First(member => member.Role is ShiftRole.Baker);

        await OpenWorkbench(PageKey);

        var (shifts, hours) = await WeekSummary();

        await Press(AddEvent);

        await Expect(NewShiftTitle).ToBeVisibleAsync();

        // Someone picked brings their usual role, which can still be changed.
        await PickInEditor(StaffField, NameOf(baker));

        await Expect(RoleField).ToContainTextAsync(RoleName(ShiftRole.Baker));

        await PickInEditor(RoleField, RoleName(ShiftRole.Cashier));

        await Expect(RoleField).ToContainTextAsync(RoleName(ShiftRole.Cashier));

        await Press(Cancel);

        await Expect(NewShiftTitle).ToHaveCountAsync(0);

        await Press(AddEvent);
        await Press(Editor.Locator(".editor-header").GetByRole(AriaRole.Button));

        await Expect(NewShiftTitle).ToHaveCountAsync(0);
        await Expect(Summary(shifts, hours)).ToBeVisibleAsync();
        await Expect(Events).ToHaveCountAsync(ShiftsToday);
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseAShiftThatEndsBeforeItStartsUntilItIsFixed()
    {
        await OpenWorkbench(PageKey);

        var (shifts, hours) = await WeekSummary();

        await Press(Slot(FreeToday, "10:00"));

        await SetHour(Ends, 9);
        await Press(Save);

        await Expect(Editor).ToContainTextAsync(WorkbenchStrings.ShiftsEndBeforeStart);
        await Expect(NewShiftTitle).ToBeVisibleAsync();

        await SetHour(Ends, 12);

        await Expect(Editor).Not.ToContainTextAsync(WorkbenchStrings.ShiftsEndBeforeStart);

        await Press(Save);

        await Expect(NewShiftTitle).ToHaveCountAsync(0);
        await Expect(Summary(shifts + 1, hours + 2)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseAShiftOutsideOpeningHours()
    {
        await OpenWorkbench(PageKey);

        await Press(Slot(FreeToday, "10:00"));

        await SetHour(Starts, 6);
        await Press(Save);

        await Expect(Editor).ToContainTextAsync(WorkbenchStrings.CalendarOutsideBusinessHoursMessage);
        await Expect(NewShiftTitle).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseAShiftOverSomeonesOtherShift()
    {
        await OpenWorkbench(PageKey);

        await Press(Slot(FreeToday, "11:00"));

        await PickInEditor(StaffField, NameOf(WorkingToday));
        await SetHour(Ends, 13);
        await Press(Save);

        await Expect(Editor).ToContainTextAsync(WorkbenchStrings.CalendarEventOverlapMessage);
        await Expect(NewShiftTitle).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseAShiftOverTheShiftOfSomeoneFilteredOut()
    {
        await OpenWorkbench(PageKey);

        await ToggleInFilter(StaffFilter, NameOf(WorkingToday));
        await Press(Slot(FreeToday, "11:00"));

        await PickInEditor(StaffField, NameOf(WorkingToday));
        await SetHour(Ends, 13);
        await Press(Save);

        await Expect(Editor).ToContainTextAsync(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ShiftsOverlap, NameOf(WorkingToday)));
    }

    [TestMethod]
    public async Task TheEditor_Should_RefuseAShiftDuringTheStocktake()
    {
        await OpenWorkbench(PageKey);

        await Press(AddEvent);

        await PickDay(ShiftsService.StocktakeDay);
        await SetHour(Starts, 15);
        await SetHour(Ends, 18);
        await Press(Save);

        await Expect(Editor).ToContainTextAsync(WorkbenchStrings.CalendarBlockedMessage);
    }

    [TestMethod]
    public async Task EditingAShift_Should_ChangeItAndKeepItAfterAReloadButCancelShouldNot()
    {
        var (title, start, end) = TodaysShiftOf(WorkingToday);
        var name = $"Renamed {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey);

        await Press(SampleShiftToday(WorkingToday));

        await Expect(EditShiftTitle).ToBeVisibleAsync();
        await Expect(ShiftName).ToHaveValueAsync(title);
        await Expect(StaffField).ToContainTextAsync(NameOf(WorkingToday));
        await Expect(Starts).ToHaveValueAsync($"{start:00}:00");
        await Expect(Ends).ToHaveValueAsync($"{end:00}:00");

        await ShiftName.FillAsync("Changed my mind");
        await Press(Cancel);

        await Expect(EditShiftTitle).ToHaveCountAsync(0);
        await Expect(Calendar.GetByRole(AriaRole.Button, new() { Name = "Changed my mind" })).ToHaveCountAsync(0);

        await Press(SampleShiftToday(WorkingToday));
        await ShiftName.FillAsync(name);
        await Press(Save);

        await Expect(ShiftAt(name, start, end)).ToBeVisibleAsync();
        await Expect(Notice(WorkbenchStrings.ShiftsSaved)).ToBeVisibleAsync();
        await Expect(Events).ToHaveCountAsync(ShiftsToday);

        await ReloadTheView();

        await Expect(ShiftAt(name, start, end)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheEditor_Should_MoveAShiftToAnotherTimeAndDay()
    {
        var name = $"Moved {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey);

        await AddAtTen(name);

        await Press(ShiftAt(name, 10, 14));
        await SetHour(Starts, 12);
        await SetHour(Ends, 16);
        await Press(Save);

        await Expect(ShiftAt(name, 12, 16)).ToBeVisibleAsync();
        await Expect(ShiftAt(name, 10, 14)).ToHaveCountAsync(0);

        await ReloadTheView();

        await Expect(ShiftAt(name, 12, 16)).ToBeVisibleAsync();

        await Press(ShiftAt(name, 12, 16));
        await PickDay(today.AddDays(7));
        await Press(Save);

        await Expect(ShiftAt(name, 12, 16)).ToHaveCountAsync(0);

        await Press(Tab(WorkbenchStrings.CalendarViewWeek));
        await Press(ViewButton(WorkbenchStrings.CalendarNextButtonTitle));

        await Expect(ShiftsNamed(name)).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task DraggingAShift_Should_MoveItAndKeepItAfterAReload()
    {
        var (title, _, _) = TodaysShiftOf(WorkingToday);

        await OpenWorkbench(PageKey, "?device=desktop-1536");

        await Press(Tab(WorkbenchStrings.CalendarViewDay));

        await Expect(Panel(WorkbenchStrings.CalendarModeTimeline, WorkbenchStrings.CalendarViewDay)).ToBeVisibleAsync();
        await Expect(Events).ToHaveCountAsync(ShiftsToday);

        await Drag(SampleShiftToday(WorkingToday), Slot(FreeToday, "09:00"), toX: 0.1);

        await Expect(Events).ToHaveCountAsync(ShiftsToday);

        await Press(SampleShiftToday(WorkingToday));

        await Expect(StaffField).ToContainTextAsync(NameOf(FreeToday));

        await Press(Cancel);
        await ReloadTheView();
        await Press(SampleShiftToday(WorkingToday));

        await Expect(StaffField).ToContainTextAsync(NameOf(FreeToday));
        await Expect(ShiftName).ToHaveValueAsync(title);
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task DraggingAShiftsEnd_Should_ResizeIt(WorkbenchSurface surface)
    {
        var (title, start, end) = TodaysShiftOf(WorkingToday);

        await OpenWorkbench(PageKey);

        var (shifts, hours) = await WeekSummary();

        await Drag(SampleShiftToday(WorkingToday).Locator(".bit-bfc-resize-handle-end"), Slot(WorkingToday, $"{end - 1:00}:00"), toX: 0);

        await Expect(ShiftAt(title, start, end - 1)).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(ShiftAt(title, start, end - 1)).ToBeVisibleAsync();
        await Expect(Summary(shifts, hours - 1)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task DeletingAShift_Should_TakeItAwayAndStayDeletedAfterAReload()
    {
        var (_, start, end) = TodaysShiftOf(WorkingToday);

        await OpenWorkbench(PageKey);

        var (shifts, hours) = await WeekSummary();

        await Press(SampleShiftToday(WorkingToday));
        await Press(Delete);

        await Expect(EditShiftTitle).ToHaveCountAsync(0);
        await Expect(Notice(WorkbenchStrings.ShiftsDeleted)).ToBeVisibleAsync();
        await Expect(SampleShiftToday(WorkingToday)).ToHaveCountAsync(0);
        await Expect(Summary(shifts - 1, hours - (end - start))).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(SampleShiftToday(WorkingToday)).ToHaveCountAsync(0);
        await Expect(Events).ToHaveCountAsync(ShiftsToday - 1);
    }

    [TestMethod]
    public async Task TheDraft_Should_ReopenAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Press(Slot(FreeToday, "10:00"));
        await ShiftName.FillAsync("Half typed");
        await ShiftName.BlurAsync();

        await ReloadTheView();

        await Expect(NewShiftTitle).ToBeVisibleAsync();
        await Expect(ShiftName).ToHaveValueAsync("Half typed");
        await Expect(Starts).ToHaveValueAsync("10:00");
        await Expect(StaffField).ToContainTextAsync(NameOf(FreeToday));
    }

    [TestMethod]
    public async Task Empty_Should_SaySoAndKeepWhatIsAddedOnThePageOnly()
    {
        var name = $"First {Guid.NewGuid():N}";

        await OpenWorkbench(PageKey, "?data=empty");

        await Expect(View().GetByText(WorkbenchStrings.ShiftsEmpty)).ToBeVisibleAsync();
        await Expect(Events).ToHaveCountAsync(0);

        await AddAtTen(name);

        await Expect(View().GetByText(WorkbenchStrings.ShiftsEmpty)).ToHaveCountAsync(0);

        await ReloadTheView();

        await Expect(View().GetByText(WorkbenchStrings.ShiftsEmpty)).ToBeVisibleAsync();
        await Expect(Events).ToHaveCountAsync(0);
    }
}
