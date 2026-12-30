using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Pages.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class ASearchFindsATenantByItsNameTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("Shop 7")]
    [DataRow("contoso-7")]
    public async Task ASearch_Should_FindATenantByItsTitleOrItsName(string typed)
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var list = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<TenantSwitchList>(switchList => switchList
                .Add(p => p.Tenants, [.. Enumerable.Range(1, 9).Select(n => new TenantDto { Id = Guid.NewGuid(), Name = $"contoso-{n}", Title = $"Shop {n}", CurrentUserMembershipStatus = TenantMembershipStatus.Member })])
                .Add(p => p.OnSwitch, _ => Task.CompletedTask)));

        list.Find("input").Input(typed);

        list.WaitForAssertion(() => Assert.AreEqual("Shop 7", list.FindAll(".tenant-name").Single().TextContent.Trim()));
    }
}
