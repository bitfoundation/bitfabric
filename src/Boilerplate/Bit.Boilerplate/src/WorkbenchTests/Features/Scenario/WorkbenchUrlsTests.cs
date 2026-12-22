using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;

namespace Boilerplate.WorkbenchTests.Features.Scenario;

[TestClass, TestCategory("UnitTest")]
public class WorkbenchUrlsTests
{
    [TestMethod]
    public void APreview_Should_CarryTheScenarioThePaneAndTheSnapshot()
    {
        var scenario = new WorkbenchScenario { Theme = WorkbenchThemeMode.Dark };
        var url = new Uri($"http://localhost{WorkbenchUrls.Preview("buildings", scenario, "2", "abc")}");

        Assert.AreEqual("/preview/buildings", url.AbsolutePath);
        Assert.AreEqual(scenario, WorkbenchScenario.Parse(url.Query));
        Assert.AreEqual("2", WorkbenchUrls.ReadQuery(url.ToString(), WorkbenchUrls.PaneQueryKey));
        Assert.AreEqual("abc", WorkbenchUrls.ReadQuery(url.ToString(), WorkbenchUrls.SnapshotQueryKey));
    }

    [TestMethod]
    [TestCategory("Localization")]
    public void Panes_Should_RoundTripThroughOneQueryValue()
    {
        WorkbenchScenario[] scenarios =
        [
            new(),
            new() { Device = "ipad-pro-11", Theme = WorkbenchThemeMode.Dark },
            new WorkbenchScenario { Culture = "fa-IR", Variant = "cards" }.WithSwitch("amount", "few")
        ];

        var value = WorkbenchUrls.EncodePanes(scenarios);

        Assert.DoesNotMatchRegex(new Regex("[+/=?&]"), value, "The value must be safe in a query string without escaping.");
        Assert.AreSequenceEqual(scenarios, WorkbenchUrls.DecodePanes(value));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("not base64 at all!")]
    public void AnInvalidPanesValue_Should_DecodeToNoViews(string? value)
    {
        Assert.IsEmpty(WorkbenchUrls.DecodePanes(value));
        Assert.IsEmpty(WorkbenchUrls.DecodeShots(value));
    }

    [TestMethod]
    [DataRow(new[] { "http://+:6000" }, "http://localhost:6000/")]
    [DataRow(new[] { "http://0.0.0.0:6000" }, "http://localhost:6000/")]
    [DataRow(new[] { "http://[::]:6000" }, "http://localhost:6000/")]
    [DataRow(new[] { "https://localhost:7000", "http://localhost:6000" }, "http://localhost:6000/")]
    [DataRow(new[] { "http://192.168.1.20:6000", "http://127.0.0.1:6001" }, "http://127.0.0.1:6001/")]
    [DataRow(new string[0], "http://localhost:5000/")]
    public void TheLocalBaseAddress_Should_PreferLoopbackThenHttp(string[] addresses, string expected)
    {
        var server = A.Fake<IServer>();
        var features = new FeatureCollection();
        var addressesFeature = new ServerAddressesFeature();

        foreach (var address in addresses)
        {
            addressesFeature.Addresses.Add(address);
        }

        features.Set<IServerAddressesFeature>(addressesFeature);
        A.CallTo(() => server.Features).Returns(features);

        Assert.AreEqual(expected, WorkbenchUrls.LocalBaseAddress(server).ToString());
    }
}
