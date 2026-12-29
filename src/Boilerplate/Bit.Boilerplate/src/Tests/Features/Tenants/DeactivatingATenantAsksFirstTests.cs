using Bit.BlazorUI;
using Bunit;
using Boilerplate.Client.Core.Components.Pages.Tenants;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>Turning a tenant off signs out everyone in it, and on a phone its switch is right beside Edit.</summary>
[TestClass]
public class DeactivatingATenantAsksFirstTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task TheSwitch_Should_AskBeforeItTurnsATenantOff()
    {
        List<bool> saved = [];
        var isActive = true;

        var tenants = A.Fake<ITenantManagementController>();
        A.CallTo(() => tenants.GetTenants(A<CancellationToken>._)).ReturnsLazily(() =>
            Task.FromResult(new PagedResponse<TenantDto>([new() { Id = Guid.NewGuid(), Name = "contoso", Title = "Contoso", IsActive = isActive }], 1)));
        A.CallTo(() => tenants.Update(A<TenantDto>._, A<CancellationToken>._)).ReturnsLazily((TenantDto tenant, CancellationToken _) =>
        {
            saved.Add(isActive = tenant.IsActive);
            return Task.FromResult(tenant);
        });

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(tenants));
        await ctx.Services.GetRequiredService<IStorageService>().SetItem("access_token", VerifiedSession());

        var page = ctx.Render<CascadingAuthenticationState>(root => root.AddChildContent<BitModalContainer>().AddChildContent<ManageAllTenantsPage>());

        await Switch().ClickAsync(new());
        Assert.IsEmpty(saved, "One tap turned the tenant off.");
        Assert.Contains("Contoso", Question()!.TextContent);

        await Answer(AppStrings.Cancel);
        Assert.IsEmpty(saved);
        Assert.AreEqual("true", Switch().GetAttribute("aria-checked"), "The switch shows a tenant that is still active as off.");

        await Switch().ClickAsync(new());
        await Answer(AppStrings.DeactivateTenant);
        await page.WaitForAssertionAsync(() => Assert.AreEqual("false", Switch().GetAttribute("aria-checked")));

        await Switch().ClickAsync(new());
        Assert.IsNull(Question(), "Turning a tenant on takes nothing from anyone.");
        Assert.AreSequenceEqual([false, true], saved);

        AngleSharp.Dom.IElement Switch() => page.WaitForElement($"[role=switch][aria-label='{AppStrings.Active}: contoso']");
        AngleSharp.Dom.IElement? Question() => page.FindAll("[role=dialog],[role=alertdialog]").SingleOrDefault();
        Task Answer(string text) => Question()!.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == text).ClickAsync(new());
    }

    /// <summary>The client reads a token's claims without checking its signature, so an unsigned one is enough.</summary>
    internal static string VerifiedSession()
    {
        var expiresOn = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
        var claims = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["nameid"] = Guid.NewGuid(),
            ["exp"] = expiresOn,
            [AppClaimTypes.SESSION_ID] = Guid.NewGuid(),
            [AppClaimTypes.PRIVILEGED_SESSION] = "true",
            [AppClaimTypes.ELEVATED_SESSION] = expiresOn,
            [AppClaimTypes.FEATURES] = new[] { AppFeatures.Management.Tenant_Manage_Global }
        });

        return $"e30.{Convert.ToBase64String(claims).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.";
    }
}
