using Boilerplate.Client.Core.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Urls;

[TestClass]
public class ODataFiltersCombineSafelyTests
{
    /// <summary>
    /// A grid narrows its filter clause by clause, and OData binds <c>and</c> tighter than <c>or</c>: combined without
    /// parentheses, <c>A or B</c> narrowed by <c>C</c> reads <c>A or (B and C)</c>, and the grid shows rows the user filtered
    /// out, without an error. A filter box left empty changes nothing, rather than sending <c>(X) and ()</c>, which the
    /// server refuses.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void ODataFiltersCombineSafely()
    {
        var narrowed = new ODataQuery { Filter = "contains(Name,'a') or contains(Code,'a')" };
        narrowed.AndFilter = "IsActive eq true";
        Assert.AreEqual("(contains(Name,'a') or contains(Code,'a')) and (IsActive eq true)", narrowed.Filter, "Narrowing a filter that has an or widens it instead.");

        var widened = new ODataQuery { Filter = "IsActive eq true" };
        widened.OrFilter = "IsPinned eq true";
        Assert.AreEqual("(IsActive eq true) or (IsPinned eq true)", widened.Filter);

        var withEmptyBoxes = new ODataQuery { Filter = "IsActive eq true" };
        withEmptyBoxes.AndFilter = "";
        withEmptyBoxes.OrFilter = "";
        withEmptyBoxes.AndFilter = null!;
        Assert.AreEqual("IsActive eq true", withEmptyBoxes.Filter, "An empty filter box breaks the grid's query.");

        Assert.IsNull(new ODataQuery { AndFilter = "" }.Filter, "An empty filter box alone sends an empty filter.");
        Assert.AreEqual("IsActive eq true", new ODataQuery { AndFilter = "IsActive eq true" }.Filter, "The first filter isn't sent as written.");
        Assert.AreEqual("IsActive eq true", new ODataQuery { Filter = "", AndFilter = "IsActive eq true" }.Filter, "A filter after an empty one starts with a dangling and.");
    }
}
