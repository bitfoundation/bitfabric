using System.Reflection;
using Boilerplate.Workbench.Components.Boards;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// Every guide board's stops, as GuideStore keeps a reader's place and answers by them: a stop's key and its check's id
/// are its own within the guide, and each check has one right option among options of their own, each saying why.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class GuideFactsTests
{
    /// <summary>Each guide's whole tour, by the facts class that holds it.</summary>
    private static IEnumerable<(string Guide, GuideStop[] Stops)> Guides =>
        typeof(GuideStop).Assembly.GetTypes()
            .Select(type => (type.Name, Field: type.GetField("Stops", BindingFlags.Public | BindingFlags.Static)))
            .Where(guide => guide.Field?.FieldType == typeof(GuideStop[]))
            .Select(guide => (guide.Name, (GuideStop[])guide.Field!.GetValue(null)!));

    private static string[] Repeated(IEnumerable<string> ids) => [.. ids.GroupBy(id => id).Where(id => id.Count() > 1).Select(id => id.Key)];

    [TestMethod]
    public void EveryGuide_Should_KeepItsStopsAndChecksApart()
    {
        Assert.IsGreaterThanOrEqualTo(25, Guides.Count(), "Every project has a guide board for each of its guides.");

        foreach (var (guide, stops) in Guides)
        {
            Assert.IsNotEmpty(stops, $"{guide} has no stop.");

            var keys = Repeated(stops.Select(stop => stop.Key));
            var checks = Repeated(stops.Select(stop => stop.Check.Id));

            Assert.IsEmpty(keys, $"{guide} has more than one stop {string.Join(", ", keys)}.");
            Assert.IsEmpty(checks, $"{guide} has more than one check {string.Join(", ", checks)}, so answering one answers the others.");

            foreach (var check in stops.Select(stop => stop.Check))
            {
                var options = Repeated(check.Options.Select(option => option.Id));

                Assert.HasCount(1, check.Options.Where(option => option.IsRight), $"{guide}'s check {check.Id} doesn't have one right option.");
                Assert.IsEmpty(options, $"{guide}'s check {check.Id} has more than one option {string.Join(", ", options)}.");
                Assert.DoesNotContain(option => string.IsNullOrWhiteSpace(option.Why), check.Options, $"An option of {guide}'s check {check.Id} doesn't say why.");
            }
        }
    }
}
