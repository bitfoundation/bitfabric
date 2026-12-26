namespace Boilerplate.WorkbenchTests.Features.EditText;

/// <summary>
/// Edit text mode traces a text on the page back to its resource entry and saves a new text into the translation files,
/// as long as the page can still show it.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchTextTests
{
    private static WorkbenchTextEdits TextEdits(bool isLocal = true)
    {
        var services = new ServiceCollection();

        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("DOTNET_WATCH", "1")]).Build());
        services.AddSingleton<IHttpContextAccessor>(new FixedHttpContextAccessor(isLocal));
        services.AddSingleton<WorkbenchTextEdits>();

        return services.BuildServiceProvider().GetRequiredService<WorkbenchTextEdits>();
    }

    [TestMethod]
    [DataRow(nameof(WorkbenchStrings.ThemeTab), "{0} was saved", true)]
    [DataRow(nameof(WorkbenchStrings.ThemeTab), "{0}, {0} again", true)]
    [DataRow(nameof(WorkbenchStrings.ThemeTab), "Saved", false)]
    [DataRow(nameof(WorkbenchStrings.ThemeTab), "{1} was saved", false)]
    [DataRow(nameof(WorkbenchStrings.ThemeTab), "{0} was {saved", false)]
    [DataRow(nameof(WorkbenchStrings.Save), "Store", true)]
    [DataRow(nameof(WorkbenchStrings.Save), "Store {0}", false)]
    public void ANewText_Should_KeepThePlaceholdersOfTheOriginal(string key, string text, bool keeps)
    {
        Assert.AreEqual(keeps, TextEdits().KeepsPlaceholders(nameof(WorkbenchStrings), key, text));
    }

    [TestMethod, DoNotParallelize]
    [DataRow(nameof(AppStrings), "Shared", "Features/Todo/TodoStrings")]
    [DataRow(nameof(WorkbenchStrings), "Workbench", "Components/Pages/Todo/TodoStrings")]
    [DataRow(nameof(LandingStrings), "LandingPage/Boilerplate.LandingPage.Client", "Components/Common/TodoStrings")]
    public async Task AText_Should_BeSavedIntoTheFileItIsIn(string resource, string project, string part)
    {
        var src = Directory.CreateTempSubdirectory("bit-workbench-texts-").FullName;

        try
        {
            WriteTexts($"{project}/Resources/{resource}", "SharedText");
            WriteTexts($"{project}/{part}", "TodoText");
            WriteTexts($"{project}/obj/Debug/Strings/{resource}", "TodoText");
            WriteTexts($"LandingPage/Boilerplate.LandingPage.Client/Components/Pages/Minimal/{nameof(MinimalStrings)}", "SharedText");
            WorkbenchFolders.Project = Path.Combine(src, "Workbench");

            Assert.IsTrue(await TextEdits().Save(resource, "TodoText", "fa-IR", "کارها"));
            Assert.IsTrue(await TextEdits().Save(resource, "SharedText", "fa-IR", "مشترک"));
            Assert.IsTrue(await TextEdits().Save(resource, "NewText", CultureInfoManager.DefaultCulture.Name, "New"));

            Assert.Contains("کارها", File.ReadAllText(Path.Combine(src, $"{project}/{part}.fa.resx")));
            Assert.DoesNotContain("TodoText", File.ReadAllText(Path.Combine(src, $"{project}/Resources/{resource}.fa.resx")));
            Assert.DoesNotContain("کارها", File.ReadAllText(Path.Combine(src, $"{project}/obj/Debug/Strings/{resource}.fa.resx")));
            Assert.Contains("مشترک", File.ReadAllText(Path.Combine(src, $"{project}/Resources/{resource}.fa.resx")), "A sample's file has a class of its own, so it doesn't get the text.");
            Assert.Contains("NewText", File.ReadAllText(Path.Combine(src, $"{project}/Resources/{resource}.resx")));
        }
        finally
        {
            WorkbenchFolders.Project = null;
            Directory.Delete(src, recursive: true);
        }

        void WriteTexts(string file, string key)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(src, file))!);

            foreach (var language in new[] { "", ".fa" })
            {
                File.WriteAllText(Path.Combine(src, $"{file}{language}.resx"), $"""
                    <?xml version="1.0" encoding="utf-8"?>
                    <root>
                      <data name="{key}" xml:space="preserve">
                        <value>{key}</value>
                      </data>
                    </root>
                    """);
            }
        }
    }

    [TestMethod]
    public void APickedText_Should_LeadBackToItsEntry()
    {
        var recorder = new WorkbenchTextRecorder();
        var culture = CultureInfo.CurrentUICulture.Name;

        recorder.Record(nameof(WorkbenchStrings), nameof(WorkbenchStrings.ThemeTab), "Tab {0}", "Tab 1");
        recorder.Record(nameof(WorkbenchStrings), nameof(WorkbenchStrings.Save), "Save", "Save");

        Assert.AreEqual(nameof(WorkbenchStrings.ThemeTab), recorder.Find("Tab 1", culture).Single().Key);
        Assert.AreEqual(nameof(WorkbenchStrings.ThemeTab), recorder.Find("Tab 7", culture).Single().Key, "A format matches with any value.");
        Assert.AreEqual(nameof(WorkbenchStrings.Save), recorder.Find("  Save \n", culture).Single().Key, "Whitespace doesn't count.");
        Assert.AreEqual(nameof(WorkbenchStrings.Save), recorder.Find("Save changes", culture).Single().Key, "A text that contains an entry's leads to it.");
        Assert.IsEmpty(recorder.Find("Tab 1", "xx-XX"));
        Assert.IsEmpty(recorder.Find("   ", culture));
    }
}
