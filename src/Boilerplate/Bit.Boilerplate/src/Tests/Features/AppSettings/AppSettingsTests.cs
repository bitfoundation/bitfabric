//+:cnd:noEmit
using Microsoft.AspNetCore.Identity;
using Boilerplate.Server.Api.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings.Dtos;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.AppSettings;

[TestClass]
public class AppSettingsTests
{
    private const string PasswordLength = "Identity:Password:RequiredLength";
    private const string LlmsTxtSummary = "LlmsTxt:Summary";
    private const string BlazorMode = "WebAppRender:BlazorMode";
    private const string PrivilegedDevices = "Identity:MaxPrivilegedSessionsCount";
    //#if (signalR == true)
    private const string MaxVoiceCallMinutes = "MaxVoiceCallMinutes";
    //#endif

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A global admin changes the whole app's business settings: a value the property's attributes refuse is refused, a
    /// saved one changes how the server and Server.Web work at once and reaches the clients without the server's own,
    /// a stale one is refused, and a reset goes back to appsettings.json. A technical setting never takes a saved value.
    /// </summary>
    // DoNotParallelize: the whole app's values reach every server the tests start meanwhile, in the same database.
    [TestMethod, DoNotParallelize]
    public async Task AGlobalAdminChangesTheWholeApp()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var appSettings = adminClient.GetController<IAppSettingsController>();
        var configured = server.ApiApp.Services.GetRequiredService<IConfiguration>();
        var configuredLength = configured[PasswordLength];

        try
        {
            var passwordLength = (await appSettings.GetSettings(cancellationToken)).Settings.Single(s => s.Key == PasswordLength);
            Assert.AreEqual(configuredLength, passwordLength.DefaultValue, "The default isn't appsettings.json's value.");

            // ---- The property's attributes refuse a value, on the server too ----
            await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => appSettings.Save(new() { Key = PasswordLength, Value = "5" }, cancellationToken), "Below its range.");
            await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => appSettings.Save(new() { Key = PasswordLength, Value = "twelve" }, cancellationToken), "Not a number.");

            // ---- A saved value changes how the server works, at once ----
            var saved = await appSettings.Save(new() { Key = PasswordLength, Value = "12" }, cancellationToken);
            Assert.AreEqual(12, await ReadRequiredPasswordLength(server));

            saved = await appSettings.Save(new() { Key = PasswordLength, Value = "14", Version = saved.Version }, cancellationToken);
            Assert.AreEqual(14, await ReadRequiredPasswordLength(server));

            await Assert.ThrowsExactlyAsync<ConflictException>(() => appSettings.Save(new() { Key = PasswordLength, Value = "16", Version = saved.Version - 1 }, cancellationToken), "A stale value was saved.");

            // ---- Server.Web's settings too, and the clients get them without the server's own ----
            var summary = $"Rents bikes by the hour, {Guid.NewGuid():N}.";
            await appSettings.Save(new() { Key = LlmsTxtSummary, Value = summary }, cancellationToken);
            //#if (signalR == true)
            await appSettings.Save(new() { Key = MaxVoiceCallMinutes, Value = "45" }, cancellationToken);
            //#endif

            await using var anonymousClient = server.CreateAppClient();
            var clientValues = await anonymousClient.GetController<IAppSettingsController>().GetClientValues(cancellationToken);
            Assert.AreEqual(summary, clientValues[LlmsTxtSummary]);
            Assert.IsFalse(clientValues.ContainsKey(PasswordLength), "A setting only the server reads went to the clients.");
            //#if (api == "Standalone")

            // Server.Web stands apart from the api and fetches the values as it starts (See ServerWebAppSettingsRefresher).
            await server.RestartWebApp(cancellationToken);
            //#endif

            using var httpClient = new HttpClient { BaseAddress = server.WebAppAddress };
            Assert.Contains(summary, await httpClient.GetStringAsync("llms.txt", cancellationToken), "llms.txt still shows the cached or the old summary.");
            //#if (signalR == true)

            // The web app reads a setting of its own from the page that starts it, without waiting for its next start.
            var page = await httpClient.GetStringAsync("", cancellationToken);
            Assert.Contains($"localStorage.setItem('{SavedAppSettingsService.StorageKey}', '", page, "The page doesn't store the values for the web app's start.");
            Assert.Contains(System.Text.Encodings.Web.JavaScriptEncoder.Default.Encode($"\"{MaxVoiceCallMinutes}\":\"45\""), page, "The page doesn't carry the value.");
            //#endif

            // ---- A technical setting never takes a saved value ----
            var configuredBlazorMode = configured[BlazorMode];
            await appSettings.Save(new() { Key = BlazorMode, Value = "Invented" }, cancellationToken);
            Assert.AreEqual(configuredBlazorMode, configured[BlazorMode]);

            // ---- A reset goes back to appsettings.json ----
            await appSettings.Reset(saved, cancellationToken);
            Assert.AreEqual(int.Parse(configuredLength!, CultureInfo.InvariantCulture), await ReadRequiredPasswordLength(server));
            Assert.DoesNotContain(row => row.Key == PasswordLength, (await appSettings.GetSettings(cancellationToken)).Rows);
        }
        finally
        {
            await DeleteWholeAppValues(server, PasswordLength, LlmsTxtSummary, BlazorMode
                //#if (signalR == true)
                , MaxVoiceCallMinutes
                //#endif
                );
        }
    }

    /// <summary>Changing the app's settings is a feature of its own, which a new account doesn't have.</summary>
    [TestMethod]
    public async Task OnlyThoseGivenTheFeatureSeeTheSettings()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var memberClient = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);

        var appSettings = memberClient.GetController<IAppSettingsController>();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => appSettings.GetSettings(cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => appSettings.Save(new() { Key = PasswordLength, Value = "12" }, cancellationToken));
    }
    //#if (multitenant == true)

    /// <summary>
    /// A tenant's admin sees and changes the settings a tenant may have its own value of, for her tenant alone, and none of
    /// the whole app's: the other tenants keep theirs, and a reset goes back to the whole app's value.
    /// </summary>
    [TestMethod]
    public async Task ATenantAdminChangesHerTenantAlone()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, _) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        var tenant = await adminClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        var appSettings = adminClient.GetController<IAppSettingsController>();
        var store = server.ApiApp.Services.GetRequiredService<AppSettingsStore>();
        var wholeAppValue = store.GetSettings(TenantConfiguration.FallbackTenantId).Identity.MaxPrivilegedSessionsCount;

        var settings = (await appSettings.GetSettings(cancellationToken)).Settings;
        Assert.Contains(s => s.Key == PrivilegedDevices, settings);
        Assert.IsTrue(settings.All(s => s.Scope is AppSettingScope.Tenant), "A tenant's admin sees a setting of the whole app's alone.");

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => appSettings.Save(new() { Key = PrivilegedDevices, Value = "3" }, cancellationToken), "She changed the whole app's value.");
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => appSettings.Save(new() { Key = PasswordLength, Value = "12", IsTenantValue = true }, cancellationToken), "A tenant got a value of a setting the whole app has one of.");

        var saved = await appSettings.Save(new() { Key = PrivilegedDevices, Value = "3", IsTenantValue = true }, cancellationToken);
        Assert.IsTrue(saved.IsTenantValue);
        Assert.AreEqual(3, store.GetSettings(tenant.Id).Identity.MaxPrivilegedSessionsCount);
        Assert.AreEqual(wholeAppValue, store.GetSettings(TenantConfiguration.FallbackTenantId).Identity.MaxPrivilegedSessionsCount, "Another tenant got her value.");

        await appSettings.Reset(saved, cancellationToken);
        Assert.AreEqual(wholeAppValue, store.GetSettings(tenant.Id).Identity.MaxPrivilegedSessionsCount);
    }

    /// <summary>
    /// Server.Web and the clients read the whole app's values alone, so a setting they read can't have a tenant's value:
    /// it would be saved and never applied.
    /// </summary>
    [TestMethod]
    public void OnlyTheServersOwnSettingsHaveTenantValues()
    {
        var tenantSettings = AppSettingsCatalog.Describe(typeof(Server.Web.ServerWebSettings))
            .Where(setting => setting.Attribute.Scope is AppSettingScope.Tenant)
            .Select(setting => setting.Key);

        Assert.IsEmpty(tenantSettings);
    }
    //#endif

    /// <summary>The rule every new password of the app's users is checked against, as a new request's services see it.</summary>
    private static async Task<int> ReadRequiredPasswordLength(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return scope.ServiceProvider.GetRequiredService<UserManager<User>>().Options.Password.RequiredLength;
    }

    private async Task DeleteWholeAppValues(AppTestServer server, params string[] keys)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.AppSettings
            //#if (multitenant == true)
            .Where(row => row.TenantId == null)
            //#endif
            .Where(row => keys.Contains(row.Key))
            .ExecuteDeleteAsync(TestContext.CancellationToken);

        await scope.ServiceProvider.GetRequiredService<AppSettingsStore>().Reload(TestContext.CancellationToken);
    }
}
