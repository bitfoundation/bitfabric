//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Tenants;
//#if (signalR == true)
using Boilerplate.Server.Api.Features.AppSettings;
using Boilerplate.Server.Api.Infrastructure.Data;
//#endif
using Boilerplate.Server.Api.Features.Identity.Services;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>A closed or mistyped tenant's sub domain shows that nothing is there, not another tenant, while the app's own addresses keep the fallback tenant.</summary>
[TestClass]
public class ASubDomainOfNoTenantHasNothingTests : AppPageTest
{
    [TestMethod]
    [DataRow("https://summit.example.com", "summit")]
    [DataRow("https://nobody.example.com", null)]
    [DataRow("https://shop.example.com", "fallback", DisplayName = "The app's own address")]
    [DataRow("https://www.example.com", "fallback", DisplayName = "A name no tenant can take")]
    public async Task AnAddress_Should_ShowItsOwnTenantOnly(string address, string? tenant)
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["TrustedOrigins:0"] = "https://shop.example.com";
            configuration["TrustedOrigins:1"] = "https://*.example.com";
        }).Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };
        visitor.DefaultRequestHeaders.Add("X-Origin", address);
        using var answer = await visitor.GetAsync("api/v1/Tenant/GetProfile", TestContext.CancellationToken);

        if (tenant is null)
        {
            Assert.AreEqual(HttpStatusCode.NotFound, answer.StatusCode);
            return;
        }

        var profile = await answer.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>(TestContext.CancellationToken);
        Assert.AreEqual(tenant is "summit" ? TenantConfiguration.SummitTenantId : TenantConfiguration.FallbackTenantId, profile.GetProperty("id").GetGuid());
    }

    //#if (signalR == true)
    [TestMethod]
    public async Task WhatNeedsNoTenant_Should_AnswerThere_AfterATenantSavesItsOwnSetting()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["TrustedOrigins:0"] = "https://*.example.com").Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<AppSettingsStore>();
        AppSetting setting = new() { TenantId = TenantConfiguration.SummitTenantId, Key = nameof(SharedSettings.AssistantName), Value = "Sam" };
        await dbContext.AppSettings.AddAsync(setting, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        try
        {
            await store.Reload(TestContext.CancellationToken);
            Assert.IsTrue(store.HasTenantValues);

            using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };
            visitor.DefaultRequestHeaders.Add("X-Origin", "https://nobody.example.com");
            using var answer = await visitor.GetAsync("api/v1/Identity/GetSupportedExternalAuthSchemes", TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode);
        }
        finally
        {
            dbContext.AppSettings.Remove(setting);
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    //#endif
    [TestMethod, TestCategory("UITest"), Retry(2)]
    [DataRow(true)]
    [DataRow(false)]
    public async Task APageOfNoTenant_Should_SayThatNothingIsThere(bool prerender)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = prerender ? "true" : "false").Start(TestContext.CancellationToken);

        await Page.GotoAsync($"http://nobody.dev.localhost:{server.WebAppAddress.Port}/");
        await Page.WaitForBlazorInteractive();
        await Expect(Page.GetByText(AppStrings.NotFoundText)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ASearchEngine_Should_GetA404()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true").Start(TestContext.CancellationToken);

        using var crawler = new HttpClient { BaseAddress = server.WebAppAddress };
        crawler.DefaultRequestHeaders.Host = $"nobody.dev.localhost:{server.WebAppAddress.Port}";
        crawler.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");
        using var answer = await crawler.GetAsync("/", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NotFound, answer.StatusCode);
        Assert.Contains("404.svg", await answer.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }
}
