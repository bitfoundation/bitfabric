using Bit.BlazorUI;
using Bunit;
using Boilerplate.Client.Core.Components.Pages.Tenants;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>A new name or domain ends the present address as it is saved, and the links people already have with it.</summary>
[TestClass]
public class AnAddressThatWorksIsChangedOnlyOnceAskedTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task ANewNameOrVerifiedDomain_Should_BeAskedAboutBeforeItIsSaved()
    {
        List<TenantDto> saved = [];
        var tenants = A.Fake<ITenantController>();
        A.CallTo(() => tenants.Update(A<TenantDto>._, A<CancellationToken>._)).ReturnsLazily((TenantDto tenant, CancellationToken _) =>
        {
            saved.Add(tenant);
            return Task.FromResult(tenant);
        });

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(tenants));
        await ctx.Services.GetRequiredService<IStorageService>().SetItem("access_token", DeactivatingATenantAsksFirstTests.VerifiedSession());

        TenantDto current = new() { Id = Guid.NewGuid(), Name = "willow", Title = "Willow", Domain = "willow.example.com", DomainVerifiedOn = DateTimeOffset.UtcNow };
        var page = ctx.Render<CascadingAuthenticationState>(root => root.AddChildContent<BitModalContainer>()
            .AddChildContent<TenantAddressSettings>(settings => settings.Add(s => s.Tenant, current)));

        await Fill(1, "Willow & Co");
        await Save();
        Assert.IsNull(Question(), "A title is no address, so nothing stops working.");
        Assert.HasCount(1, saved);

        await Fill(0, "willow-shop");
        var saving = Save();
        await page.WaitForAssertionAsync(() => Assert.IsNotNull(Question()));
        Assert.Contains("willow", Question()!.TextContent);
        Assert.DoesNotContain("willow.example.com", Question()!.TextContent);
        await Answer(AppStrings.Cancel);
        await saving;
        Assert.HasCount(1, saved, "The name changed though the admin kept it.");

        saving = Save();
        await page.WaitForAssertionAsync(() => Assert.IsNotNull(Question()));
        await Answer(AppStrings.ChangeTenantAddress);
        await saving;
        Assert.AreEqual("willow-shop", saved.Last().Name);

        Task Fill(int field, string value) => page.FindAll("input")[field].ChangeAsync(new() { Value = value });
        Task Save() => page.Find("form").SubmitAsync();
        AngleSharp.Dom.IElement? Question() => page.FindAll("[role=dialog],[role=alertdialog]").SingleOrDefault();
        Task Answer(string text) => Question()!.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == text).ClickAsync(new());
    }
}
