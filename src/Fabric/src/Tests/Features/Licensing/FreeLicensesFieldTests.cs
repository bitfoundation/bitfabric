using Bit.Fabric.Client.Core.Components.Pages.Licensing;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bunit;

namespace Bit.Fabric.Tests.Features.Licensing;

/// <summary>
/// An account's free licenses on the Users page, for a global admin (bitfabric-internal/specs/product.md, Some accounts get
/// more free licenses), rendered in memory against a stand-in of the api.
/// </summary>
[TestClass, TestCategory("UITest")]
public class FreeLicensesFieldTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>The account's default and how many it used, then three given to it, with Save shown only while there is something to save.</summary>
    [TestMethod]
    public async Task AGlobalAdmin_Should_SeeAnAccountsFreeLicenses_AndGiveItThree()
    {
        var userId = Guid.NewGuid();
        var freeLicenses = A.Fake<IFreeLicenseController>();
        A.CallTo(() => freeLicenses.Get(userId, A<CancellationToken>._)).Returns(new FreeLicensesDto { UserId = userId, Default = 1, Used = 1, Version = 0 });
        A.CallTo(() => freeLicenses.Set(A<FreeLicensesDto>._, A<CancellationToken>._))
            .ReturnsLazily((FreeLicensesDto request, CancellationToken _) => new FreeLicensesDto { UserId = userId, Licenses = request.Licenses, Default = 1, Used = 1, Version = 7 });

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(freeLicenses))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<FreeLicensesField>(parameters => parameters.Add(field => field.UserId, userId));

        cut.WaitForAssertion(() => Assert.Contains("1 used; every account gets 1", cut.Markup));
        Assert.AreEqual("1", cut.Find("input").GetAttribute("placeholder"), "Empty is the default.");
        Assert.IsEmpty(cut.FindAll("button").Where(button => button.TextContent.Contains("Save")), "Nothing to save yet.");

        await cut.InvokeAsync(() => cut.Find("input").Change("3"));
        await cut.InvokeAsync(() => cut.FindAll("button").Single(button => button.TextContent.Contains("Save")).Click());

        cut.WaitForAssertion(() => A.CallTo(() => freeLicenses.Set(A<FreeLicensesDto>.That.Matches(request => request.UserId == userId && request.Licenses == 3 && request.Version == 0), A<CancellationToken>._))
            .MustHaveHappenedOnceExactly());
        cut.WaitForAssertion(() => Assert.IsEmpty(cut.FindAll("button").Where(button => button.TextContent.Contains("Save")), "Saved."));
    }
}
