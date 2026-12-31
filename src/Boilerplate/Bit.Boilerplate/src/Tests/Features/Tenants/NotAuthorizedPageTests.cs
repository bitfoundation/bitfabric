using Bunit;
using Boilerplate.Tests.Features.Identity;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Client.Core.Components.Pages.Management;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>What a page that can't open says to someone it is a tenant's matter for, and what it leaves them to do.</summary>
[TestClass, TestCategory("FastTest")]
public class NotAuthorizedPageTests
{
    /// <summary>One of their other tenants may open the page, which isn't known while the list can't be read.</summary>
    [TestMethod]
    public async Task WhenTheirTenantsCantBeRead_Should_OfferToTryAgain()
    {
        await using var pages = await ManagementPagesContext.SignedIn();
        A.CallTo(() => pages.Account.GetTenants(A<CancellationToken>._)).ThrowsAsync(new TransientException("offline"));

        var page = Open(pages);
        await page.WaitForAssertionAsync(() => page.Find("h2"));

        Assert.AreEqual(AppStrings.NotAuthorizedAccessTitle, page.Find("h2").TextContent.Trim());
        Assert.IsNotNull(page.Button(AppStrings.TryAgain), "Nothing offers to read the list again.");

        // Read this time, the list offers the other tenant.
        A.CallTo(() => pages.Account.GetTenants(A<CancellationToken>._)).Returns(Task.FromResult<List<TenantDto>>([new() { Id = Guid.NewGuid(), Name = "fabrikam", Title = "Fabrikam", CurrentUserMembershipStatus = TenantMembershipStatus.Member }]));
        await page.Button(AppStrings.TryAgain)!.ClickAsync(new());

        Assert.Contains("Fabrikam", page.Text);
    }

    /// <summary>The request can take a while, and what it answers isn't known until then.</summary>
    [TestMethod]
    public async Task WhileTheirTenantsAreReadAgain_Should_NotBeToldTheyHaveNone()
    {
        await using var pages = await ManagementPagesContext.SignedIn();
        A.CallTo(() => pages.Account.GetTenants(A<CancellationToken>._)).ThrowsAsync(new TransientException("offline"));

        var page = Open(pages);
        await page.WaitForAssertionAsync(() => page.Find("h2"));

        TaskCompletionSource<List<TenantDto>> reading = new();
        A.CallTo(() => pages.Account.GetTenants(A<CancellationToken>._)).Returns(reading.Task);
        var trying = page.Button(AppStrings.TryAgain)!.ClickAsync(new());

        Assert.Contains(AppStrings.LoadFailed, page.Text);

        await page.InvokeAsync(() => reading.SetResult([new() { Id = Guid.NewGuid(), Name = "fabrikam", Title = "Fabrikam", CurrentUserMembershipStatus = TenantMembershipStatus.Member }]));
        await trying;

        Assert.Contains("Fabrikam", page.Text);
    }

    /// <summary>They may open the page, so its title doesn't say that they may not.</summary>
    [TestMethod]
    public async Task WhoOnlyHasToConfirmItsThem_Should_ReadThatAsTheTitle()
    {
        await using var pages = await ManagementPagesContext.SignedInUnverified(AppFeatures.Management.Users_View);

        var page = Open(pages);
        await page.WaitForAssertionAsync(() => page.Find("h2"));

        Assert.AreEqual(AppStrings.ElevatedAccessTitle, page.FindComponent<AppPageData>().Instance.Title);
        Assert.AreEqual(AppStrings.ElevatedAccessTitle, page.Find("[aria-live=polite] h2").TextContent.Trim(), "A screen reader isn't told of the next step.");
    }

    /// <summary>The page in place of the Users page, once a new token didn't help.</summary>
    private static IRenderedComponent<CascadingAuthenticationState> Open(ManagementPagesContext pages)
    {
        pages.Services.GetRequiredService<NavigationManager>().NavigateTo("?try_refreshing_token=false");

        return pages.Render<NotAuthorizedPage>(parameters => parameters.Add(p => p.PageType, typeof(UsersPage)));
    }
}
