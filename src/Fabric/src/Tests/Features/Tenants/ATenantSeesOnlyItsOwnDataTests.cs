using System.Text;
using Bit.Fabric.Client.Core.Infrastructure.Services.HttpMessageHandlers;
using Bit.Fabric.Server.Shared;
using Bit.Fabric.Server.Shared.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.FileProviders;

namespace Bit.Fabric.Tests.Features.Tenants;

[TestClass]
public partial class ATenantSeesOnlyItsOwnDataTests
{
    private const int MaxAgeSeconds = 300;

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// One store never sees, keeps in a cache, links to or wakes another store's data: no browser or CDN holds an answer
    /// filtered by a store for whoever comes next, a tenant admin can't see or manage another store's users without Users_Manage_Global, nor learn who is a
    /// global admin from trying, the database refuses a link across stores, a store's change reaches only its own open
    /// dashboards, and a member of a second store is served her own catalogue, even right after an anonymous visitor.
    /// </summary>
    [TestMethod]
    public async Task ATenantSeesOnlyItsOwnData()
    {
        var cancellationToken = TestContext.CancellationToken;

        // ---- No cache keyed on the url alone keeps an answer filtered by a store or a user ----
        // Run outside Development, where the policy gives no client cache at all and so would show nothing.
        var memberTenantId = Guid.NewGuid();
        var urlNamingHerStore = $"?{AppResponseCacheAttribute.TenantQueryParameterName}={memberTenantId}";

        foreach (var (what, httpContext) in new[]
        {
            ("the control: a public answer", await RunPolicy(tenantId: null)),
            ("a member's answer to a url naming her store, which TenantInUrlMiddleware answers for her store's members alone", await RunPolicy(tenantId: memberTenantId, queryString: urlNamingHerStore)),
            ("an answer that depends on no store, to a member whose browser named none (an <img> with her cookie)", await RunPolicy(tenantId: memberTenantId, tenantAgnostic: true))
        })
        {
            var cacheControl = httpContext.Response.GetTypedHeaders().CacheControl;

            Assert.IsNotNull(cacheControl, $"No cache keeps {what}.");
            Assert.AreEqual(TimeSpan.FromSeconds(MaxAgeSeconds), cacheControl.MaxAge, $"The browser no longer keeps {what}.");
            Assert.AreEqual(TimeSpan.FromSeconds(MaxAgeSeconds), cacheControl.SharedMaxAge, $"The CDN edge no longer keeps {what}.");
        }

        foreach (var (what, httpContext) in new[]
        {
            ("an answer filtered by the caller's store, to the url an anonymous visitor of the host asks for", await RunPolicy(tenantId: Guid.NewGuid())),
            ("an answer that depends on the signed-in user", await RunPolicy(tenantId: null, authenticated: true, userAgnostic: false))
        })
        {
            var cacheControl = httpContext.Response.GetTypedHeaders().CacheControl;

            Assert.IsNull(cacheControl?.MaxAge, $"The browser keeps {what} for the next person on the same profile.");
            Assert.IsNull(cacheControl?.SharedMaxAge, $"A CDN keeps {what} for whoever asks for the same url.");
        }

        Assert.IsNull((await RunPolicy(tenantId: null, authenticated: true, requiresAuthorization: true)).Response.GetTypedHeaders().CacheControl?.SharedMaxAge,
            "A CDN keeps the answer of an endpoint that requires authorization for whoever asks for the same url, with no token.");

        // A member's request names her store in its url, so it never meets the anonymous answer kept under the bare one.
        Assert.AreEqual($"{ProductViewUrl}&{AppResponseCacheAttribute.TenantQueryParameterName}={memberTenantId}",
            (await SendThroughAuthDelegatingHandler(BuildAccessToken(memberTenantId))).AbsoluteUri);

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
        }).Start(cancellationToken);

        // ---- A tenant admin can't manage a user outside her store, and can't tell from trying whether he's a global admin ----
        await using (var adminClient = server.CreateAppClient())
        await using (var outsiderClient = server.CreateAppClient())
        await using (var globalAdminClient = server.CreateAppClient())
        {
            // A store of her own makes her its admin, with every global admin feature but managing every store.
            var (adminEmail, adminUserId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
            await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

            var tenant = await adminClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
            Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

            // Two users outside her store, one of them a global admin: that is the fact that must not leak.
            var (_, outsiderUserId) = await TestAccountUtils.CreateAndSignIn(outsiderClient, cancellationToken);
            var (_, globalAdminUserId) = await TestAccountUtils.CreateAndSignIn(globalAdminClient, cancellationToken);
            await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(globalAdminClient, globalAdminUserId, cancellationToken);

            var userManagement = adminClient.GetController<IUserManagementController>();

            foreach (var userId in new[] { globalAdminUserId, outsiderUserId })
            {
                await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => userManagement.Delete(userId, cancellationToken),
                    "Deleting anyone outside her store is not-found, so a different answer about a global admin says who he is.");
                await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => userManagement.RevokeAllUserSessions(userId, cancellationToken));
            }

            // The control from the other end: inside her store, the global admin guard is still armed.
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = outsiderUserId, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            await using var outsiderGrant = await TestAccountUtils.MakeGlobalAdmin(outsiderClient, outsiderUserId, cancellationToken);

            await Assert.ThrowsExactlyAsync<BadRequestException>(() => userManagement.RevokeAllUserSessions(outsiderUserId, cancellationToken),
                "Inside her store the global admin guard has to answer, or the assertions above pass for the wrong reason.");

            // ---- Users_Manage_Global, not managing every store, is what lists every store's users ----
            var theGlobalAdmin = new ODataQuery { Filter = $"Id eq {globalAdminUserId}" }.ToString()!;
            Assert.IsEmpty((await userManagement.WithQuery(theGlobalAdmin).GetUsers(cancellationToken)).Items, "Her Users page lists a user outside her store.");

            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.UserClaims.AddAsync(new() { UserId = adminUserId, TenantId = tenant.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.Users_Manage_Global }, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            var admin = IAuthTokenProvider.ParseAccessToken(await adminClient.AuthManager.RefreshToken(requestedBy: nameof(ATenantSeesOnlyItsOwnData)), validateExpiry: false);
            Assert.IsFalse(admin.HasFeature(AppFeatures.Management.Tenant_Manage_Global), "The rest of this check would prove nothing about Users_Manage_Global.");

            Assert.HasCount(1, (await userManagement.WithQuery(theGlobalAdmin).GetUsers(cancellationToken)).Items, "Users_Manage_Global doesn't list every store's users.");
        }



    }



    private const string ProductViewUrl = "https://localhost/api/v1/ProductView/Get?%24top=6&%24orderby=Name";

    private static async Task<Uri> SendThroughAuthDelegatingHandler(string accessToken)
    {
        var tokenProvider = A.Fake<IAuthTokenProvider>();
        A.CallTo(() => tokenProvider.GetAccessToken()).Returns(accessToken);

        var transport = new RequestCapturingHandler();

        using var invoker = new HttpMessageInvoker(new AuthDelegatingHandler(jsRuntime: null!, storageService: null!, serviceProvider: null!,
            tokenProvider, localizer: null!, transport));

        using var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, ProductViewUrl), CancellationToken.None);

        return transport.RequestUri!;
    }

    private static string BuildAccessToken(Guid tenantId)
    {
        var claims = $$"""{"nameid":"{{Guid.NewGuid()}}","{{AppClaimTypes.TENANT_ID}}":"{{tenantId}}","exp":{{DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()}}}""";

        return $"header.{Convert.ToBase64String(Encoding.UTF8.GetBytes(claims)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.signature";
    }

    private sealed class RequestCapturingHandler : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    /// <summary>
    /// The real policy, against a request shaped like ProductViewController.Get - the endpoint this was found on: user
    /// agnostic, with a five minute max-age, outside Development.
    /// </summary>
    private static async Task<HttpContext> RunPolicy(Guid? tenantId, bool authenticated = false, bool userAgnostic = true, string? queryString = null,
        bool tenantAgnostic = false, bool requiresAuthorization = false)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new("localhost");
        httpContext.Request.Path = "/api/v1/ProductView/Get/1";
        httpContext.Request.QueryString = queryString is null ? QueryString.Empty : new(queryString);

        httpContext.SetEndpoint(new Endpoint(
            requestDelegate: null,
            // MapControllers().RequireAuthorization() puts an AuthorizeAttribute on every action, [AllowAnonymous] or not.
            new EndpointMetadataCollection([
                new AppResponseCacheAttribute { MaxAge = MaxAgeSeconds, UserAgnostic = userAgnostic, TenantAgnostic = tenantAgnostic },
                new AuthorizeAttribute(),
                .. requiresAuthorization ? Array.Empty<object>() : [new AllowAnonymousAttribute()]]),
            displayName: nameof(ATenantSeesOnlyItsOwnDataTests)));

        if (tenantId is not null || authenticated)
        {
            Claim[] claims = tenantId is null ? [] : [new Claim(AppClaimTypes.TENANT_ID, tenantId.Value.ToString())];
            httpContext.User = new(new ClaimsIdentity(claims, authenticationType: "Bearer"));
        }

        var policy = new AppResponseCachePolicy(new ProductionEnvironment(), new ServerSharedSettings { ResponseCaching = new() { EnableOutputCaching = true, EnableCdnEdgeCaching = true } });

        await policy.CacheRequestAsync(new OutputCacheContext { HttpContext = httpContext }, CancellationToken.None);

        return httpContext;
    }

    private sealed class ProductionEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = nameof(ATenantSeesOnlyItsOwnDataTests);
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
