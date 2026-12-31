//+:cnd:noEmit
using System.IdentityModel.Tokens.Jwt;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>What a person's groups in Keycloak make of them in the app.</summary>
[TestClass, TestCategory("FastTest")]
public class KeycloakGroupsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AGroupInKeycloak_Should_BeAGroupInTheApp_UnlessItNamesATenantsAdmin()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["KEYCLOAK_HTTP"] = "http://localhost:9").Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        string[] groups = ["g-admin", "t-admin", "support"];
        var keycloakToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: groups.Select(group => new Claim("role", group))));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // A Keycloak token that lasts isn't renewed, so nothing here calls Keycloak.
            await dbContext.UserTokens.AddRangeAsync(
            [
                new() { UserId = userId, LoginProvider = "Keycloak", Name = "access_token", Value = keycloakToken },
                new() { UserId = userId, LoginProvider = "Keycloak", Name = "refresh_token", Value = "unused" },
                new() { UserId = userId, LoginProvider = "Keycloak", Name = "expires_at", Value = DateTimeOffset.UtcNow.AddHours(1).ToString("O") }
            ], cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await client.AuthManager.RefreshToken(requestedBy: nameof(KeycloakGroupsTests));
        var user = (await client.AuthManager.GetAuthenticationStateAsync()).User;

        Assert.IsTrue(user.IsInRole(AppRoles.GlobalAdmin));
        Assert.IsTrue(user.IsInRole("support"));
        //#if (multitenant == true)
        Assert.AreEqual(AppQuotas.UNLIMITED, user.GetQuota(AppQuotas.MaxTenants), "The group's features came without its quotas.");
        //#endif
        //#if (signalR == true)
        Assert.AreEqual(client.Services.GetRequiredService<SharedSettings>().MaxVoiceCallMinutes, user.GetQuota(AppQuotas.MaxVoiceCallMinutes), "The group's features came without its quotas.");
        //#endif
        //#if (multitenant == true)
        Assert.IsFalse(user.IsInRole(AppRoles.TenantAdmin), "Keycloak's groups name no tenant, so this one would make an admin of every tenant.");
        //#endif
    }
}
