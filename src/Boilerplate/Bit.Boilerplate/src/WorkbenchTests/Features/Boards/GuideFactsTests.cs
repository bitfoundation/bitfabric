using System.Collections;
using System.Reflection;
using Boilerplate.Workbench.Components.Boards;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// Every guide board's stops, as GuideStore keeps a reader's place and answers by them: a stop's key and its check's id
/// are its own within the guide, and each check has one right option among options of their own, each saying why.
/// And no board's facts miss a part, which would break the page only once a reader gets to it.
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
        Assert.IsNotEmpty(Guides, "No guide was found to check.");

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

    /// <summary>A static field that reads one declared below it gets null.</summary>
    [TestMethod]
    public void NoFact_Should_BeMissing()
    {
        NullabilityInfoContext nullability = new();
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        List<string> missing = [];

        foreach (var field in typeof(GuideStop).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("Facts", StringComparison.Ordinal) && type.ContainsGenericParameters is false)
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)))
        {
            Look(field.GetValue(null), $"{field.DeclaringType!.Name}.{field.Name}");
        }

        Assert.IsNotEmpty(seen, "No fact was found to check.");
        Assert.IsEmpty(missing, $"Missing: {string.Join(", ", missing)}.");

        void Look(object? fact, string path)
        {
            if (fact is null or string || seen.Add(fact) is false) return;

            if (fact is IEnumerable items)
            {
                var index = 0;

                foreach (var item in items)
                {
                    Look(item, $"{path}[{index++}]");
                }
            }
            else if (fact.GetType().Assembly == typeof(GuideStop).Assembly)
            {
                foreach (var property in fact.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetIndexParameters().Length is 0))
                {
                    var value = property.GetValue(fact);

                    if (value is null && nullability.Create(property).ReadState is NullabilityState.NotNull)
                    {
                        missing.Add($"{path}.{property.Name}");
                    }

                    Look(value, $"{path}.{property.Name}");
                }
            }
        }
    }
}
