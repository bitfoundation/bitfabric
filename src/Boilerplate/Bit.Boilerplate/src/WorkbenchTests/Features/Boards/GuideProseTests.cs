using Bunit;
using Boilerplate.Workbench.Components.Boards;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// A guide board's text, rendered in memory: every kind of part in the order it is given, `code` and [a link](...) in a line
/// shown as code and as a link that opens apart, code with its file and the lines that matter lit, and a visual drawn by the
/// guide's own template, or left out by a guide that has none.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class GuideProseTests
{
    private static readonly GuidePart[] parts =
    [
        new GuideText("Run `bit check` first, then read [the guide](https://bitplatform.dev/guide)."),
        new GuideList("A `DbSet<T>` per table", "Nothing else"),
        new GuideCallout(false, "A tip", "Keep `Version` on the DTO."),
        new GuideCallout(true, "A warning", "Never edit a migration."),
        new GuideCode(new("src/Server/AppDbContext.cs", """
            public partial class AppDbContext
            {
                public DbSet<Category> Categories { get; set; } = default!;
            }
            """, [3])),
        new GuideTable(["Property", "Can be null?"], [["`Name`", "No"], ["`Category`", "Yes"]]),
        new GuideVisual("race")
    ];

    [TestMethod]
    public async Task EveryPart_Should_ShowInItsOrder()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<GuideProse>(p => p
            .Add(x => x.Parts, parts)
            .Add(x => x.Visual, kind => $"<div class=\"drawn\">{kind}</div>"));

        var prose = cut.Find(".prose").TextContent;
        var places = new[] { "Run bit check", "A DbSet<T> per table", "A tip", "A warning", "src/Server/AppDbContext.cs", "Can be null?", "race" }.Select(text => prose.IndexOf(text, StringComparison.Ordinal)).ToArray();

        Assert.DoesNotContain(-1, places, "A part is missing.");
        Assert.AreSequenceEqual(places.Order().ToArray(), places, "The parts aren't in the order they were given.");

        // A line's `code` and [link].
        var text = cut.Find("p.prose-text");

        Assert.AreEqual("Run bit check first, then read the guide.", text.TextContent);
        Assert.AreEqual("bit check", text.QuerySelector("code.prose-code")!.TextContent);
        var link = text.QuerySelector("a")!;
        Assert.AreEqual("the guide", link.TextContent);
        Assert.AreEqual("https://bitplatform.dev/guide", link.GetAttribute("href"));
        Assert.AreEqual("_blank", link.GetAttribute("target"));
        Assert.AreEqual("noopener", link.GetAttribute("rel"));

        var items = cut.FindAll("ul.prose-list li");
        Assert.AreSequenceEqual(new[] { "A DbSet<T> per table", "Nothing else" }, items.Select(item => item.TextContent).ToArray());
        Assert.AreEqual("DbSet<T>", items[0].QuerySelector("code.prose-code")!.TextContent);

        // A tip and a warning, each with its title.
        Assert.AreEqual("A tip", cut.Find("aside.prose-callout.tip .prose-callout-title").TextContent);
        Assert.AreEqual("Version", cut.Find("aside.prose-callout.tip .prose-callout-text code.prose-code").TextContent);
        Assert.AreEqual("A warning", cut.Find("aside.prose-callout.warning .prose-callout-title").TextContent);
        Assert.AreEqual("Never edit a migration.", cut.Find("aside.prose-callout.warning .prose-callout-text").TextContent);

        // Code: its file, and the line that matters lit while the rest fade.
        Assert.AreEqual("src/Server/AppDbContext.cs", cut.Find("figure.code .code-file").TextContent.Trim());
        Assert.HasCount(4, cut.FindAll("figure.code .line"));
        Assert.AreEqual("    public DbSet<Category> Categories { get; set; } = default!;", cut.Find("figure.code .line.on").TextContent.TrimEnd('\n'));
        Assert.HasCount(3, cut.FindAll("figure.code .line.dim"));

        Assert.AreSequenceEqual(new[] { "Property", "Can be null?" }, cut.FindAll(".prose-table th").Select(head => head.TextContent).ToArray());
        Assert.AreSequenceEqual(new[] { "Name", "No", "Category", "Yes" }, cut.FindAll(".prose-table td").Select(cell => cell.TextContent).ToArray());
        Assert.AreEqual("Name", cut.Find(".prose-table td code.prose-code").TextContent);

        Assert.AreEqual("race", cut.Find(".drawn").TextContent);
    }

    [TestMethod]
    public async Task AVisual_Should_BeLeftOutByAGuideWithNone()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<GuideProse>(p => p.Add(x => x.Parts, parts));

        // The visual is the last part, so the table before it ends the guide when nothing stands in the visual's place.
        Assert.Contains("Can be null?", cut.Find(".prose").LastElementChild!.TextContent);
    }
}
