using Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>
/// The table of how complete each component is in each design system, which each design system's step keeps true: every
/// cell has its reference, and each row opens a tab of the Theme page.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class DesignSystemCompletenessTests
{
    private static IEnumerable<(DesignSystemComponent Row, DesignSystemColumn Column, DesignSystemCell Cell)> Cells =>
        DesignSystemCompleteness.Components.SelectMany(row => DesignSystemCompleteness.Columns.Select(column => (row, column, row[column.Key])));

    [TestMethod]
    public void EveryDesignSystemWithALayer_Should_HaveAColumn()
    {
        var keys = DesignSystemCompleteness.Columns.Select(column => column.Key).ToArray();

        Assert.AreAllDistinct(keys);
        Assert.DoesNotContain(AppDesignSystems.Basic.Key, keys);

        foreach (var designSystem in AppDesignSystems.All.Where(designSystem => designSystem != AppDesignSystems.Basic))
        {
            Assert.Contains(designSystem.Key, keys);
        }
    }

    [TestMethod]
    public void EveryRow_Should_BeAUniqueBitComponentOnATabOfTheThemePage()
    {
        var tabs = WorkbenchPageCatalog.Find("theme")!.Switches.Single(s => s.Key == "section").Options.Select(option => option.Value).ToArray();

        Assert.IsNotEmpty(DesignSystemCompleteness.Components);
        Assert.AreAllDistinct(DesignSystemCompleteness.Components.Select(row => row.Name).ToArray());

        foreach (var row in DesignSystemCompleteness.Components)
        {
            Assert.MatchesRegex("^Bit[A-Z][A-Za-z]+$", row.Name);
            Assert.Contains(row.Section, tabs, row.Name);
            Assert.AreNotEqual("design-systems", row.Section, row.Name);
        }
    }

    [TestMethod]
    public void EveryLink_Should_BeAnAbsoluteHttpsAddressOnItsDesignSystemsOwnSites()
    {
        foreach (var column in DesignSystemCompleteness.Columns)
        {
            AssertHttps(column.Reference, column.Name);
        }

        foreach (var (row, column, cell) in Cells)
        {
            var where = $"{row.Name} in {column.Name}";

            AssertHttps(cell.Reference, where);

            if (cell.Code is not null)
            {
                AssertHttps(cell.Code, where);
                Assert.IsNotNull(column.CodeName, where);
            }

            // A component its guidelines have no page for is checked against its official implementation's.
            string[] hosts = [new Uri(column.Reference).Host, .. Cells.Where(c => c.Column == column && c.Cell.Code is not null).Select(c => new Uri(c.Cell.Code!).Host)];

            Assert.Contains(new Uri(cell.Reference).Host, hosts, where);
        }
    }

    [TestMethod]
    public void AWorkaround_Should_LinkTheUpstreamIssueItWaitsOn()
    {
        foreach (var (row, column, cell) in Cells)
        {
            var where = $"{row.Name} in {column.Name}";

            if (cell.Status is DesignSystemStatus.Workaround)
            {
                Assert.IsNotNull(cell.Issue, where);
                Assert.MatchesRegex(@"^https://github\.com/bitfoundation/bitplatform/issues/\d+$", cell.Issue, where);
            }
            else
            {
                Assert.IsNull(cell.Issue, where);
            }
        }
    }

    [TestMethod]
    public void ARowsIndexer_Should_GiveEachColumnsCell()
    {
        var row = DesignSystemCompleteness.Components[0];

        Assert.AreSame(row.Fluent2, row[DesignSystemCompleteness.Fluent2Key]);
        Assert.AreSame(row.Material, row[DesignSystemCompleteness.MaterialKey]);
        Assert.AreSame(row.Glass, row[DesignSystemCompleteness.GlassKey]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => row["no-such-design"]);
    }

    private static void AssertHttps(string address, string where)
    {
        Assert.IsTrue(Uri.TryCreate(address, UriKind.Absolute, out var uri), where);
        Assert.AreEqual(Uri.UriSchemeHttps, uri.Scheme, where);
    }
}
