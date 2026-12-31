//+:cnd:noEmit
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Boilerplate.Tests.Features.Configuration;

[TestClass]
public class WrongSettingsStopTheStartTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A server whose settings can't work stops as it starts and says which ones, all at once, so nobody deploys once per
    /// mistake or learns of one from a user.
    /// </summary>
    [TestMethod]
    public async Task WrongSettings_Should_StopTheStart_AllByName()
    {
        Dictionary<string, string> wrongSettings = new()
        {
            ["Identity:BearerTokenExpiration"] = "00:00:00",
            ["Identity:RefreshTokenExpiration"] = "00:00:00",
            ["Identity:ElevatedAccessExpiration"] = "00:00:00",
            ["Identity:UnconfirmedUsersRetention"] = "00:00:00",
            ["Hangfire:JobExpiration"] = "00:00:00",
            ["OAuth:AuthorizationCodeLifetime"] = "00:00:00",
            ["OAuth:Clients:9:RedirectUris:0"] = "https://client.example/callback", // Without its ClientId
            //#if (signalR == true)
            ["AI:OpenAI:RealtimeMaxCallDuration"] = "00:00:01",
            //#endif
            //#if (notification == true)
            ["AdsPushVapid:Subject"] = "",
            //#endif
            ["TrustedOrigins:0"] = "shop.example.com"
        };

        var error = await Assert.ThrowsExactlyAsync<OptionsValidationException>(() => Start(wrongSettings));

        foreach (var (key, _) in wrongSettings)
        {
            var name = key switch
            {
                "OAuth:Clients:9:RedirectUris:0" => "ClientId",
                "TrustedOrigins:0" => "shop.example.com",
                _ => key.Split(':')[^1]
            };

            Assert.Contains(name, error.Message, $"The start doesn't name {key}.");
        }
    }

    /// <summary>
    /// What the server reads before its settings are validated is refused by name too.
    /// </summary>
    [TestMethod]
    [DataRow("Authentication:Google:ClientId", "a-client", "Authentication:Google:ClientSecret")]
    [DataRow("Authentication:Apple:ClientId", "a-client", "Authentication:Apple:KeyId and Authentication:Apple:TeamId")]
    [DataRow("Authentication:AzureAD:ClientId", "a-client", "Authentication:AzureAD:TenantId")]
    [DataRow("ConnectionStrings:smtp", "Host=mail.example.com", "Endpoint")]
    [DataRow("ConnectionStrings:smtp", "Endpoint=smtp://mail.example.com:465;UserName=a;Password=b", "587")]
    [DataRow("ConnectionStrings:smtp", "Endpoint=smtp://mail.example.com:587;UserName=a", "Password")]
    [DataRow("ForwardedHeaders:KnownProxies:0", "a-proxy", "ForwardedHeaders:KnownProxies")]
    [DataRow("ForwardedHeaders:KnownIPNetworks:0", "a-network", "ForwardedHeaders:KnownIPNetworks")]
    public async Task AWrongSetting_Should_StopTheStart_ByName(string key, string value, string named)
    {
        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Start(new() { [key] = value }));

        Assert.Contains(named, error.Message);
    }

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    /// <summary>
    /// Outside Development, Server.Web asks for the api's signing keys over https alone, so an http address of the api would
    /// fail every request.
    /// </summary>
    [TestMethod]
    public async Task AnHttpServerAddress_Should_StopTheStart_OutsideDevelopment()
    {
        await using var server = new AppTestServer();

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => server.Build(configureTestWebAppServices: services =>
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => options.RequireHttpsMetadata = true)).Start(TestContext.CancellationToken));

        Assert.Contains("ServerAddress", error.Message);
    }
    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#endif

    private async Task Start(Dictionary<string, string> settings)
    {
        await using var server = new AppTestServer();

        await server.Build(configureTestConfiguration: configuration =>
        {
            foreach (var (key, value) in settings)
            {
                configuration[key] = value;
            }
        }).Start(TestContext.CancellationToken);
    }
}
