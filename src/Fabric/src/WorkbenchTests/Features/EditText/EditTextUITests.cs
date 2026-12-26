using System.Xml.Linq;
using Bit.Fabric.WorkbenchTests.Features.Inspect;

namespace Bit.Fabric.WorkbenchTests.Features.EditText;

/// <summary>Edit text mode: a click on a text traces it to its entry in the translation files, in every language, to save it or send it to the agent.</summary>
[TestClass, TestCategory("UITest")]
public class EditTextUITests : WorkbenchCodeCopyPageTest
{
    private const string WorkbenchTexts = "Workbench/Resources/WorkbenchStrings.resx";

    private const string ThemeTexts = "Workbench/Components/Pages/Showcases/Theme/ThemeStrings.resx";

    private static readonly string defaultLanguage = CultureInfoManager.SupportedCultures[0].DisplayName;

    private ILocator Panel => Page.Locator(".text-panel");

    private ILocator Key => Panel.Locator(".key");

    private ILocator SaveButton => Panel.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SaveTranslations, Exact = true });

    private ILocator AskButton => Panel.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AskTheAgent, Exact = true });

    private ILocator ModeButton(string name) => Page.Locator(".modes").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator Field(string language) => Panel.GetByLabel(language, new() { Exact = true });

    private ILocator Heading(string text) => View().GetByRole(AriaRole.Heading, new() { Name = text, Exact = true });

    private static string Language(string culture) => CultureInfoManager.SupportedCultures.Single(supported => supported.Culture.Name == culture).DisplayName;

    /// <summary>An entry's text in a file of the copy, or null while the Workbench is still writing it.</summary>
    private static string? Entry(string path, string key)
    {
        try
        {
            return XDocument.Parse(ReadTheCopy(path)).Root?.Elements("data").FirstOrDefault(data => (string?)data.Attribute("name") == key)?.Element("value")?.Value;
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    private async Task EditText(string pageKey = "theme", string query = "")
    {
        await OpenWorkbench(pageKey, query);

        await Press(ModeButton(WorkbenchStrings.ModeText));
        await Expect(View().Locator("html")).ToHaveAttributeAsync("data-wb-mode", "text");
    }

    /// <summary>
    /// Picks a text and waits until the panel shows it with nothing but what isn't a letter around it, like its quotes. Matched here, as
    /// Playwright sends an expression to the browser without the u flag, so a \W there takes a Persian letter for something else.
    /// </summary>
    private async Task Pick(ILocator text, string expected)
    {
        var shown = new Regex($@"^\P{{L}}*{Regex.Escape(expected)}\P{{L}}*$");

        await Press(text);
        await WorkbenchTestReviewer.WaitFor(() => Panel.Locator(".picked").InnerTextAsync(), shown.IsMatch);
    }

    private Task ExpectEntry(string key) => Expect(Key).ToHaveTextAsync(new Regex($@"\b{Regex.Escape(key)}$"));

    [TestMethod]
    public async Task EditText_Should_TakeTheSideColumnUntilATabIsPressed()
    {
        await OpenWorkbench("theme");
        await OpenTab(WorkbenchModes.ChecksColumn);

        await Press(Button(WorkbenchStrings.Tools));
        await Expect(Button(WorkbenchStrings.Tools)).ToHaveAttributeAsync("aria-expanded", "false");

        await Press(ModeButton(WorkbenchStrings.ModeText));

        await Expect(ModeButton(WorkbenchStrings.ModeText)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Button(WorkbenchStrings.Tools)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Panel.GetByText(WorkbenchStrings.EditTextHint)).ToBeVisibleAsync();
        await Expect(Panel.GetByRole(AriaRole.Textbox)).ToHaveCountAsync(0);
        await Expect(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.RunChecks })).ToHaveCountAsync(0);

        await OpenTab(WorkbenchModes.ChecksColumn);

        await Expect(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.RunChecks })).ToBeVisibleAsync();
        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(ModeButton(WorkbenchStrings.ModeBrowse)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", new Regex("."));
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task APickedText_Should_ShowItsEntryInEveryLanguage()
    {
        await EditText("assistant");

        await Pick(Heading(WorkbenchStrings.AssistantNewChat), WorkbenchStrings.AssistantNewChat);

        await ExpectEntry(nameof(WorkbenchStrings.AssistantNewChat));
        await Expect(Panel.GetByRole(AriaRole.Combobox)).ToHaveCountAsync(0);

        foreach (var (displayName, culture) in CultureInfoManager.SupportedCultures)
        {
            await Expect(Field(displayName)).ToHaveValueAsync(InCulture(culture.Name, nameof(WorkbenchStrings.AssistantNewChat)));
        }
    }

    [TestMethod]
    public async Task ATextOfSeveralEntries_Should_OfferAChoiceOfThem()
    {
        await EditText();

        await Pick(Heading(WorkbenchStrings.ThemeHeading).First, WorkbenchStrings.ThemeHeading);

        await Expect(Key).ToHaveTextAsync(new Regex($"(?:{nameof(WorkbenchStrings.ThemeHeading)}|{nameof(WorkbenchStrings.ThemePageTitle)})$"));

        var other = (await Key.InnerTextAsync()).EndsWith(nameof(WorkbenchStrings.ThemeHeading), StringComparison.Ordinal) ? nameof(WorkbenchStrings.ThemePageTitle) : nameof(WorkbenchStrings.ThemeHeading);

        await Press(Panel.GetByRole(AriaRole.Combobox));
        await Press(Page.GetByRole(AriaRole.Option).Filter(new() { HasText = other }));

        await ExpectEntry(other);
    }

    [TestMethod]
    public async Task AFormattedTextAPlaceholderAndAButtonsName_Should_LeadToTheirEntries()
    {
        var shown = string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ThemeMessage, nameof(BitColor.Warning));

        await EditText(query: "?sw-section=notifications");

        await Pick(View().GetByText(shown).First, shown);

        await ExpectEntry(nameof(WorkbenchStrings.ThemeMessage));
        await Expect(Field(defaultLanguage)).ToHaveValueAsync(WorkbenchStrings.ThemeMessage);

        await EditText(query: "?sw-section=inputs");

        await Pick(View().GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.ThemeSearch }).First, WorkbenchStrings.ThemeSearch);

        await EditText(query: "?sw-section=buttons");

        await Pick(View().GetByLabel(WorkbenchStrings.ThemeIconButton, new() { Exact = true }), WorkbenchStrings.ThemeIconButton);
    }

    [TestMethod]
    public async Task AStoreView_Should_LetItsPageAndItsCaptionBePicked()
    {
        await EditText("theme", "?device=store-play-phone&backdrop=ocean&sw-section=buttons");

        var screen = View().FrameLocator("iframe.screen-frame");

        await Expect(screen.Locator("html")).ToHaveAttributeAsync("data-wb-mode", "text");

        await Pick(screen.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeButtons, Exact = true }), WorkbenchStrings.ThemeButtons);
        await ExpectEntry(nameof(WorkbenchStrings.ThemeButtons));

        await Pick(View().Locator("h1.caption"), WorkbenchStrings.ThemePageCaption);
        await ExpectEntry(nameof(WorkbenchStrings.ThemePageCaption));
    }

    [TestMethod]
    public async Task AnotherPage_Should_ForgetThePickedText()
    {
        await EditText(query: "?sw-section=buttons");

        await Pick(Heading(WorkbenchStrings.ThemeButtons), WorkbenchStrings.ThemeButtons);

        await Press(Page.Locator(".navigator-column").GetByRole(AriaRole.Link).Filter(new() { HasText = WorkbenchStrings.AssistantTitle }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));
        await WaitForViews();
        await Expect(View().Locator(".assistant")).ToBeVisibleAsync();
        await Expect(ModeButton(WorkbenchStrings.ModeText)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Panel.GetByText(WorkbenchStrings.EditTextHint)).ToBeVisibleAsync();
        await Expect(Panel.Locator(".picked")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task APress_Should_PickInsteadOfActingOnThePage()
    {
        await EditText(query: "?device=desktop-1536&sw-section=surfaces");

        await Pick(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeOverlayModal, Exact = true }), WorkbenchStrings.ThemeOverlayModal);

        await Expect(View().GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task APickInAView_Should_SelectThatViewAndPutItsLanguageFirstRunningItsOwnWay()
    {
        await OpenWorkbench("assistant", $"?panes={WorkbenchUrls.EncodePanes([new() { Device = "iphone-se" }, new() { Device = "iphone-se", Culture = "fa-IR" }])}");

        var panes = await Page.Locator("iframe[data-pane-id]").EvaluateAllAsync<string[]>("frames => frames.map(f => f.dataset.paneId)");
        var heading = InCulture("fa-IR", nameof(WorkbenchStrings.AssistantNewChat));

        await Press(ModeButton(WorkbenchStrings.ModeText));
        await Expect(View(panes[1]).Locator("html")).ToHaveAttributeAsync("data-wb-mode", "text");

        await Pick(View(panes[1]).GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true }), heading);

        await Expect(Page.Locator(".pane").Nth(1)).ToHaveAttributeAsync("aria-current", "true");
        await Expect(Panel.GetByRole(AriaRole.Textbox).First).ToHaveAccessibleNameAsync(Language("fa-IR"));
        await Expect(Field(Language("fa-IR"))).ToHaveValueAsync(heading);

        Assert.AreEqual("rtl", await Field(Language("fa-IR")).EvaluateAsync<string>("e => getComputedStyle(e).direction"));
        Assert.AreEqual("ltr", await Field(defaultLanguage).EvaluateAsync<string>("e => getComputedStyle(e).direction"));
    }

    [TestMethod]
    public async Task ATextNotInTheTranslationFiles_Should_SaySoAndGoToTheAgent()
    {
        await EditText(query: "?sw-section=typography");

        var text = await View().Locator(".type-name").First.InnerTextAsync();

        await Pick(View().Locator(".type-name").First, text);

        await Expect(Panel.GetByText(WorkbenchStrings.TextNotTranslated)).ToBeVisibleAsync();
        await Expect(Key).ToHaveCountAsync(0);
        await Expect(Panel.GetByRole(AriaRole.Textbox)).ToHaveCountAsync(0);

        var before = (await Server.Agent.GetThreads(CancellationToken.None)).Select(t => t.Id).ToHashSet();

        bool IsTheRequest(WorkbenchReviewThread thread) => before.Contains(thread.Id) is false && thread.Messages[0].Text.Contains(text, StringComparison.Ordinal);

        await Press(AskButton);

        var threads = await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(IsTheRequest));

        Assert.AreEqual("theme", threads.First(IsTheRequest).PageKey);
        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(ModeButton(WorkbenchStrings.ModeComment)).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [TestMethod]
    public async Task AskTheAgent_Should_SendOnlyWhatChangedAsACommentOnTheText()
    {
        await EditText("assistant");

        await Pick(Heading(WorkbenchStrings.AssistantNewChat), WorkbenchStrings.AssistantNewChat);

        await Expect(AskButton).ToBeDisabledAsync();

        var text = $"Start a chat {Guid.NewGuid():N}";

        await Field(defaultLanguage).FillAsync(text);

        await Expect(AskButton).ToBeEnabledAsync();
        await Press(AskButton);

        var threads = await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(t => t.Messages[0].Text.Contains(text, StringComparison.Ordinal)));
        var request = threads.Single(t => t.Messages[0].Text.Contains(text, StringComparison.Ordinal));
        var message = request.Messages[0].Text;

        Assert.AreEqual("assistant", request.PageKey);
        Assert.AreEqual(WorkbenchStrings.AssistantNewChat, request.Anchor.Text);
        Assert.Contains(nameof(WorkbenchStrings.AssistantNewChat), message);
        Assert.Contains(WorkbenchStrings.AssistantNewChat, message);
        Assert.Contains(defaultLanguage, message);
        Assert.DoesNotContain(Language("fa-IR"), message);

        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(ModeButton(WorkbenchStrings.ModeComment)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Tools.GetByText(text)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Save_Should_WriteEachChangedLanguageAndReloadTheViews()
    {
        var projectFile = Path.Combine(ProjectSource, WorkbenchTexts.Replace('/', Path.DirectorySeparatorChar));
        var before = File.ReadAllText(projectFile);
        var german = ReadTheCopy("Workbench/Resources/WorkbenchStrings.de.resx");
        var english = $"Rounded & <corners> {Guid.NewGuid():N}";
        var persian = $"گوشه‌ها {Guid.NewGuid():N}";

        await EditText(query: "?sw-section=shape");

        await Pick(Heading(WorkbenchStrings.ThemeShape), WorkbenchStrings.ThemeShape);

        await Expect(SaveButton).ToBeDisabledAsync();

        await Field(defaultLanguage).FillAsync(english);
        await Field(Language("fa-IR")).FillAsync(persian);

        await Expect(SaveButton).ToBeEnabledAsync();
        await Press(SaveButton);

        await Expect(Heading(english)).ToBeVisibleAsync();
        await WaitForViews();
        await Expect(SaveButton).ToBeDisabledAsync();
        await Expect(Field(defaultLanguage)).ToHaveValueAsync(english);

        Assert.AreEqual(english, Entry(WorkbenchTexts, nameof(WorkbenchStrings.ThemeShape)));
        Assert.AreEqual(persian, Entry("Workbench/Resources/WorkbenchStrings.fa.resx", nameof(WorkbenchStrings.ThemeShape)));
        Assert.AreEqual(german, ReadTheCopy("Workbench/Resources/WorkbenchStrings.de.resx"));
        Assert.AreEqual(before, File.ReadAllText(projectFile));
    }

    [TestMethod]
    public async Task Save_Should_WriteTheAppsOwnTextsIntoTheirFile()
    {
        var text = $"Your details {Guid.NewGuid():N}";

        await EditText(query: "?sw-section=navs");

        await Pick(View().GetByText(AppStrings.ProfileTitle, new() { Exact = true }).First, AppStrings.ProfileTitle);

        await ExpectEntry(nameof(AppStrings.ProfileTitle));

        await Field(defaultLanguage).FillAsync(text);
        await Press(SaveButton);

        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(Entry("Shared/Resources/AppStrings.resx", nameof(AppStrings.ProfileTitle))), value => value == text);
        await Expect(View().GetByText(text, new() { Exact = true }).First).ToBeVisibleAsync();
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task EveryLanguagesField_Should_BeSaved()
    {
        await EditText(query: "?sw-section=navs");

        await Pick(Heading(WorkbenchStrings.ThemeNavigation), WorkbenchStrings.ThemeNavigation);

        foreach (var (displayName, culture) in CultureInfoManager.SupportedCultures)
        {
            var text = $"{culture.Name} {Guid.NewGuid():N}";

            await Field(displayName).FillAsync(text);
            await Press(SaveButton);

            await Expect(Page.GetByText(WorkbenchStrings.SaveTranslationsFailed)).ToHaveCountAsync(0);
            await Expect(SaveButton).ToBeDisabledAsync();
            await Expect(Field(displayName)).ToHaveValueAsync(text);
        }
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task EnglishUK_Should_ShareTheFileOfTheDefaultLanguage()
    {
        var text = $"Forms {Guid.NewGuid():N}";

        await EditText(query: "?sw-section=pickers");

        await Pick(Heading(WorkbenchStrings.ThemePickers), WorkbenchStrings.ThemePickers);

        await Field(Language("en-GB")).FillAsync(text);
        await Press(SaveButton);

        await Expect(SaveButton).ToBeDisabledAsync();
        await Expect(Field(defaultLanguage)).ToHaveValueAsync(text);
        await Expect(Field(Language("en-GB"))).ToHaveValueAsync(text);
        await Expect(Page.GetByText(WorkbenchStrings.SaveTranslationsFailed)).ToHaveCountAsync(0);

        Assert.AreEqual(text, Entry(WorkbenchTexts, nameof(WorkbenchStrings.ThemePickers)));
    }

    [TestMethod]
    public async Task AChangeThatLosesAPlaceholder_Should_BeRefusedWithTheEditKept()
    {
        var shown = string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ThemeTab, 1);

        await EditText(query: "?sw-section=navs");

        await Pick(View().GetByText(shown, new() { Exact = true }).First, shown);

        await ExpectEntry(nameof(WorkbenchStrings.ThemeTab));

        await Field(defaultLanguage).FillAsync("A tab");
        await Press(SaveButton);

        await Expect(Page.GetByText(WorkbenchStrings.TextKeepPlaceholders).First).ToBeVisibleAsync();
        await Expect(Field(defaultLanguage)).ToHaveValueAsync("A tab");
        await Expect(SaveButton).ToBeEnabledAsync();
        Assert.AreEqual(WorkbenchStrings.ThemeTab, Entry(ThemeTexts, nameof(WorkbenchStrings.ThemeTab)));

        var kept = $"{{0}} tab {Guid.NewGuid():N}";

        await Field(defaultLanguage).FillAsync(kept);
        await Press(SaveButton);

        await Expect(View().GetByText(string.Format(CultureInfo.InvariantCulture, kept, 1), new() { Exact = true }).First).ToBeVisibleAsync();
        Assert.AreEqual(kept, Entry(ThemeTexts, nameof(WorkbenchStrings.ThemeTab)));
    }

    [TestMethod]
    public async Task AFileThatIsGone_Should_SayTheTextsWereNotSavedWithTheEditKept()
    {
        await EditText(query: "?sw-section=buttons");

        await Pick(Heading(WorkbenchStrings.ThemeButtons), WorkbenchStrings.ThemeButtons);

        // Once its field shows, as a language without a file isn't offered.
        await Expect(Field(Language("de-DE"))).ToBeVisibleAsync();
        File.Delete(InTheCopy("Workbench/Resources/WorkbenchStrings.de.resx"));

        await Field(Language("de-DE")).FillAsync("Knöpfe");
        await Press(SaveButton);

        await Expect(Page.GetByText(WorkbenchStrings.SaveTranslationsFailed).First).ToBeVisibleAsync();
        await Expect(Field(Language("de-DE"))).ToHaveValueAsync("Knöpfe");
        await Expect(SaveButton).ToBeEnabledAsync();
    }

    [TestMethod]
    public async Task DevModeWithoutTheProject_Should_OnlyAskTheAgent()
    {
        LeaveTheProject();

        await EditText("assistant");

        await Pick(Heading(WorkbenchStrings.AssistantNewChat), WorkbenchStrings.AssistantNewChat);

        await Expect(Field(defaultLanguage)).ToBeEditableAsync();
        await Expect(SaveButton).ToHaveCountAsync(0);
        await Expect(AskButton).ToBeVisibleAsync();
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task WithoutAnAgent_Should_ShowEveryLanguageWithoutLettingItChange(WorkbenchSurface surface)
    {
        await EditText("assistant");

        await Pick(Heading(WorkbenchStrings.AssistantNewChat), WorkbenchStrings.AssistantNewChat);

        await ExpectEntry(nameof(WorkbenchStrings.AssistantNewChat));

        foreach (var (displayName, culture) in CultureInfoManager.SupportedCultures)
        {
            await Expect(Field(displayName)).ToHaveValueAsync(InCulture(culture.Name, nameof(WorkbenchStrings.AssistantNewChat)));
            await Expect(Field(displayName)).Not.ToBeEditableAsync();
        }

        await Expect(Panel.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);

        // A text that isn't in the translation files has nowhere to go either.
        await EditText(query: "?sw-section=typography");

        var text = await View().Locator(".type-name").First.InnerTextAsync();

        await Pick(View().Locator(".type-name").First, text);

        await Expect(Panel.GetByText(WorkbenchStrings.TextNotTranslated)).ToBeVisibleAsync();
        await Expect(Panel.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);

        // A published copy has no project, and shows the texts it was built with.
        LeaveTheProject();

        await EditText("assistant");

        await Pick(Heading(WorkbenchStrings.AssistantNewChat), WorkbenchStrings.AssistantNewChat);

        await Expect(Field(defaultLanguage)).ToHaveValueAsync(WorkbenchStrings.AssistantNewChat);
        await Expect(Field(defaultLanguage)).Not.ToBeEditableAsync();
        await Expect(Panel.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
    }
}
