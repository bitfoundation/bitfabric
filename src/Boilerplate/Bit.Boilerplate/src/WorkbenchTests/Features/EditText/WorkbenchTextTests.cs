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
    [DataRow(nameof(WorkbenchStrings.BuildingsSaved), "{0} was saved", true)]
    [DataRow(nameof(WorkbenchStrings.BuildingsSaved), "{0}, {0} again", true)]
    [DataRow(nameof(WorkbenchStrings.BuildingsSaved), "Saved", false)]
    [DataRow(nameof(WorkbenchStrings.BuildingsSaved), "{1} was saved", false)]
    [DataRow(nameof(WorkbenchStrings.BuildingsSaved), "{0} was {saved", false)]
    [DataRow(nameof(WorkbenchStrings.Save), "Store", true)]
    [DataRow(nameof(WorkbenchStrings.Save), "Store {0}", false)]
    public void ANewText_Should_KeepThePlaceholdersOfTheOriginal(string key, string text, bool keeps)
    {
        Assert.AreEqual(keeps, TextEdits().KeepsPlaceholders(nameof(WorkbenchStrings), key, text));
    }

    [TestMethod]
    public async Task SavingWithoutTheProject_Should_BeRefused()
    {
        // The tests run from their own output, where no project with translation files is above them.
        Assert.IsFalse(TextEdits().CanWriteFiles);
        Assert.IsFalse(await TextEdits().Save(nameof(WorkbenchStrings), nameof(WorkbenchStrings.Save), CultureInfoManager.DefaultCulture.Name, "Store"));
        Assert.IsFalse(await TextEdits().Save(nameof(WorkbenchStrings), nameof(WorkbenchStrings.BuildingsSaved), CultureInfoManager.DefaultCulture.Name, "Saved"));
    }

    [TestMethod, DoNotParallelize]
    public async Task AnAppText_Should_BeSavedIntoTheFileItIsIn()
    {
        var src = Directory.CreateTempSubdirectory("bit-workbench-texts-").FullName;

        try
        {
            WriteTexts("Shared/Resources/AppStrings", "SharedText");
            WriteTexts("Shared/Features/Todo/TodoStrings", "TodoText");
            WriteTexts("Shared/obj/Debug/Strings/AppStrings", "TodoText");
            WorkbenchFolders.Project = Path.Combine(src, "Workbench");

            Assert.IsTrue(await TextEdits().Save(nameof(AppStrings), "TodoText", "fa-IR", "کارها"));
            Assert.IsTrue(await TextEdits().Save(nameof(AppStrings), "NewText", CultureInfoManager.DefaultCulture.Name, "New"));

            Assert.Contains("کارها", File.ReadAllText(Path.Combine(src, "Shared/Features/Todo/TodoStrings.fa.resx")));
            Assert.DoesNotContain("TodoText", File.ReadAllText(Path.Combine(src, "Shared/Resources/AppStrings.fa.resx")));
            Assert.DoesNotContain("کارها", File.ReadAllText(Path.Combine(src, "Shared/obj/Debug/Strings/AppStrings.fa.resx")));
            Assert.Contains("NewText", File.ReadAllText(Path.Combine(src, "Shared/Resources/AppStrings.resx")));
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
    [TestCategory("Localization")]
    public void Translations_Should_ListTheTextInEveryLanguage()
    {
        var translations = TextEdits().Translations(nameof(WorkbenchStrings), nameof(WorkbenchStrings.Save));

        Assert.HasCount(CultureInfoManager.SupportedCultures.Length, translations);
        Assert.AreEqual(WorkbenchStrings.Save, translations.Single(t => t.Culture == CultureInfoManager.DefaultCulture.Name).Value);
        Assert.IsEmpty(TextEdits().Translations("NoSuchStrings", nameof(WorkbenchStrings.Save)));
    }

    [TestMethod]
    public void APickedText_Should_LeadBackToItsEntry()
    {
        var recorder = new WorkbenchTextRecorder();
        var culture = CultureInfo.CurrentUICulture.Name;

        recorder.Record(nameof(WorkbenchStrings), nameof(WorkbenchStrings.BuildingsSaved), "{0} is saved", "Rijksmuseum is saved");
        recorder.Record(nameof(WorkbenchStrings), nameof(WorkbenchStrings.Save), "Save", "Save");

        Assert.AreEqual(nameof(WorkbenchStrings.BuildingsSaved), recorder.Find("Rijksmuseum is saved", culture).Single().Key);
        Assert.AreEqual(nameof(WorkbenchStrings.BuildingsSaved), recorder.Find("Euromast is saved", culture).Single().Key, "A format matches with any value.");
        Assert.AreEqual(nameof(WorkbenchStrings.Save), recorder.Find("  Save \n", culture).Single().Key, "Whitespace doesn't count.");
        Assert.AreEqual(nameof(WorkbenchStrings.Save), recorder.Find("Save changes", culture).Single().Key, "A text that contains an entry's leads to it.");
        Assert.IsEmpty(recorder.Find("Rijksmuseum is saved", "xx-XX"));
        Assert.IsEmpty(recorder.Find("   ", culture));
    }
}
