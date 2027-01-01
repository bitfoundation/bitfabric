using Bit.BlazorUI;
using Bunit;
using Boilerplate.Client.Core.Components.Pages.Tenants;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>Closing a tenant deletes it for everyone in it, so one tap is never enough.</summary>
[TestClass]
public class ClosingATenantAsksForItsNameTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task TheButton_Should_WaitForTheTenantsName()
    {
        List<CloseTenantRequestDto> closed = [];
        TenantDto tenant = new() { Id = Guid.NewGuid(), Name = "contoso", Title = "Contoso", ClosingDays = 30 };

        var tenants = A.Fake<ITenantController>();
        A.CallTo(() => tenants.Close(A<CloseTenantRequestDto>._, A<CancellationToken>._)).ReturnsLazily((CloseTenantRequestDto request, CancellationToken _) =>
        {
            closed.Add(request);
            return Task.FromResult(tenant);
        });

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(tenants));
        await ctx.Services.GetRequiredService<IStorageService>().SetItem("access_token", DeactivatingATenantAsksFirstTests.VerifiedSession());

        var page = ctx.Render<CascadingAuthenticationState>(root => root.AddChildContent<BitModalContainer>().AddChildContent<CloseTenantModal>());
        var modal = page.FindComponent<CloseTenantModal>();
        await modal.InvokeAsync(() => modal.Instance.Show(tenant));

        Assert.Contains("30", page.WaitForElement("[role=dialog]").TextContent);
        Assert.AreEqual("true", Button().GetAttribute("aria-disabled"));

        await page.Find("[role=dialog] input").InputAsync(new() { Value = "conto" });
        Assert.AreEqual("true", Button().GetAttribute("aria-disabled"));

        await page.Find("[role=dialog] input").InputAsync(new() { Value = "contoso " });
        Assert.AreNotEqual("true", Button().GetAttribute("aria-disabled"));

        await page.Find("[role=dialog] form").SubmitAsync();
        await page.WaitForAssertionAsync(() => Assert.AreEqual(tenant.Id, closed.Single().Id));

        AngleSharp.Dom.IElement Button() => page.Find("[role=dialog] button[type=submit]");
    }
}
