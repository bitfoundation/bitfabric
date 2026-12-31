//+:cnd:noEmit
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.FileProviders;
using Boilerplate.Server.Shared;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Server.Shared.Infrastructure.Services;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Features.Categories;
//#endif
//#if (module == "Sales")
using Boilerplate.Shared.Features.Products;
using Boilerplate.Client.Core.Components.Pages.Home;
//#endif
//#if (signalR == true && module == "Admin")
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Http.Connections;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Shared.Infrastructure.Services;
//#endif

namespace Boilerplate.Tests.Features.Tenants;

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
            //#if (module == "Sales")
            // On, so a member's catalogue is asked for right after an anonymous visitor's answer was stored.
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            //#endif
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

        //#if (module == "Admin" || module == "Sales")
        // ---- The database refuses a product in one store linked to another store's category ----
        var otherTenant = new Tenant { Id = Guid.CreateVersion7(), Name = $"cross-tenant-{Guid.NewGuid():N}" };
        var otherTenantsCategory = new Category { Id = Guid.CreateVersion7(), Name = $"cross-tenant-{Guid.NewGuid():N}", TenantId = otherTenant.Id };

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.AddRangeAsync([otherTenant, otherTenantsCategory], cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.Products.AddAsync(new Product
            {
                Id = Guid.CreateVersion7(),
                ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
                Name = $"cross-tenant-{Guid.NewGuid():N}",
                Price = 1,
                CategoryId = otherTenantsCategory.Id,
                TenantId = TenantConfiguration.FallbackTenantId
            }, cancellationToken);

            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => dbContext.SaveChangesAsync(cancellationToken));
        }
        //#endif

        //#if (signalR == true && module == "Admin")
        // ---- A store's catalog change makes only its own open dashboards reload ----
        await AssertACatalogChangeWakesOnlyItsOwnTenant(server);
        //#endif

        //#if (module == "Sales")
        // ---- A member of a second store is served its catalogue, also on the urls the home page asks right after a visitor ----
        await AssertAMemberSeesOnlyHerStoresCatalogue(server);
        //#endif
    }

    //#if (module == "Sales")
    private async Task AssertAMemberSeesOnlyHerStoresCatalogue(AppTestServer server)
    {
        var cancellationToken = TestContext.CancellationToken;
        const string password = "P@ssw0rdP@ssw0rd";

        var email = $"store-{Guid.NewGuid():N}@bitfabric.co";
        var productName = $"Clay teapot {Guid.NewGuid():N}"[..20];
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = $"t{Guid.NewGuid():N}", Title = "Second store" };
        var category = new Category { Id = Guid.NewGuid(), Name = $"Tea {Guid.NewGuid():N}"[..20], Color = "#D32F2F", TenantId = tenant.Id };
        var product = new Product { Id = Guid.NewGuid(), ShortId = Random.Shared.Next(1_000_000, int.MaxValue), Name = productName, Price = 42M, CategoryId = category.Id, TenantId = tenant.Id };

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.AddRangeAsync([tenant, category, product], cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            var member = new User { Email = email, UserName = email, EmailConfirmed = true };
            var created = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(member, password);
            Assert.IsTrue(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Description)));

            // Accepted, so signing in selects her store.
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = member.Id, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await using var memberClient = server.CreateAppClient();
        await memberClient.AuthManager.SignIn(new() { Email = email, Password = password, RememberMe = true }, cancellationToken);

        var seenByTheMember = await memberClient.GetController<IProductViewController>().Get(cancellationToken);

        Assert.AreEqual(productName, string.Join(", ", seenByTheMember.Select(p => p.Name)), "The member of a store is served that store's catalogue.");

        // FeaturedProducts's query and ProductsSection's first page and categories, asked by an anonymous visitor first:
        // answered with the main store's catalogue, and stored.
        ODataQuery[] homeQueries =
        [
            new() { Top = 5, OrderBy = $"{nameof(ProductDto.IsFeatured)} desc,{nameof(ProductDto.CreatedOn)} desc" },
            new() { Top = ProductsSection.PageSize, Skip = 0, OrderBy = $"{nameof(ProductDto.CreatedOn)} desc,{nameof(ProductDto.ShortId)}" }
        ];

        await using (var anonymousClient = server.CreateAppClient())
        {
            foreach (var query in homeQueries)
            {
                await anonymousClient.GetController<IProductViewController>().WithQuery(query.ToString()).Get(cancellationToken);
            }

            await anonymousClient.GetController<IProductViewController>().GetCategories(cancellationToken);
        }

        foreach (var query in homeQueries)
        {
            var seenOnHome = await memberClient.GetController<IProductViewController>().WithQuery(query.ToString()).Get(cancellationToken);

            Assert.AreEqual(productName, string.Join(", ", seenOnHome.Select(p => p.Name)), $"'{query}' answered the member with the answer stored for the anonymous visitor.");
        }

        var categoriesSeenOnHome = await memberClient.GetController<IProductViewController>().GetCategories(cancellationToken);

        Assert.AreEqual(category.Name, string.Join(", ", categoriesSeenOnHome.Select(c => c.Name)), "The home page's categories answered the member with the answer stored for the anonymous visitor.");

        // The sitemap is anonymous, so it is the host's store's, and advertises nothing of hers.
        using var httpClient = new HttpClient { BaseAddress = server.WebAppAddress };
        var productsXml = await httpClient.GetStringAsync("products.xml", cancellationToken);

        Assert.Contains($"{PageUrls.Product}/", productsXml, "products.xml lists no product at all, so its silence about the second store proves nothing.");
        Assert.DoesNotContain($"{PageUrls.Product}/{product.ShortId}", productsXml);
    }
    //#endif

    //#if (signalR == true && module == "Admin")
    /// <summary>
    /// DASHBOARD_DATA_CHANGED makes every receiver re-query the dashboard, so publishing it to every client woke every
    /// store. Real hub connections, since the fix has two halves - joining the store's group and publishing to it.
    /// </summary>
    private async Task AssertACatalogChangeWakesOnlyItsOwnTenant(AppTestServer server)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var storeClient = server.CreateAppClient();
        await using var otherClient = server.CreateAppClient();

        // The seeded store's seeded admin, who holds ProductCatalog_Manage (See UserConfiguration).
        Assert.IsFalse(await storeClient.AuthManager.SignIn(new() { Email = "willow-admin@bitfabric.co", Password = "12345678" }, cancellationToken),
            "The seeded store admin is not expected to have two-factor on.");

        // A store of the test's own, whose creator is its admin.
        var (otherEmail, _) = await TestAccountUtils.CreateAndSignIn(otherClient, cancellationToken);
        await TestAccountUtils.Elevate(otherClient, otherEmail, cancellationToken);
        var otherTenant = await otherClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await otherClient.AuthManager.SwitchTenant(otherTenant.Id, cancellationToken));

        // Connected only once both identities are final: a connection joins the group of the store its token names.
        await using var storeDashboard = await ConnectToTheHub(storeClient);
        await using var otherDashboard = await ConnectToTheHub(otherClient);

        var storeCategories = storeClient.GetController<ICategoryController>();
        var otherCategories = otherClient.GetController<ICategoryController>();

        CategoryDto? createdInOther = null, createdInStore = null;

        try
        {
            createdInOther = await otherCategories.Create(NewCategory(), cancellationToken);

            await WaitUntil(() => otherDashboard.Messages >= 1, "The store whose catalog changed never heard of it, so its open dashboards stay stale.");

            // One Publish call serves both, so this only covers a slower socket.
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

            Assert.AreEqual(0, storeDashboard.Messages, "A change inside another store woke this store's dashboard, for data it can't even see.");

            createdInStore = await storeCategories.Create(NewCategory(), cancellationToken);

            await WaitUntil(() => storeDashboard.Messages >= 1, "The store heard nothing of its own change, which would make the check above pass for the wrong reason.");

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

            Assert.AreEqual(1, otherDashboard.Messages, "The other store must be left alone in this direction too.");
        }
        finally
        {
            if (createdInOther is not null)
                await otherCategories.Delete(createdInOther.Id, createdInOther.Version, CancellationToken.None);

            if (createdInStore is not null)
                await storeCategories.Delete(createdInStore.Id, createdInStore.Version, CancellationToken.None);
        }
    }

    private static CategoryDto NewCategory() => new() { Id = Guid.CreateSequentialGuid(), Name = $"dash-cat-{Guid.NewGuid():N}", Color = "#336699" };

    private async Task<DashboardMessages> ConnectToTheHub(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();

        Assert.IsFalse(string.IsNullOrWhiteSpace(accessToken), "An anonymous connection joins no group at all.");

        var hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(client.Server.ApiAppAddress, "app-hub"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
            })
            .Build();

        var dashboardMessages = new DashboardMessages(hubConnection);

        await hubConnection.StartAsync(TestContext.CancellationToken);

        // A hub method runs only once OnConnectedAsync finished joining the groups, and this one re-runs that join: a
        // deterministic gate on the group membership rather than a sleep.
        await hubConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, accessToken, TestContext.CancellationToken);

        return dashboardMessages;
    }

    private async Task WaitUntil(Func<bool> condition, string message)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(15);

        while (condition() is false)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail(message);

            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.CancellationToken);
        }
    }

    private sealed class DashboardMessages : IAsyncDisposable
    {
        private readonly HubConnection hubConnection;
        private int messages;

        public DashboardMessages(HubConnection hubConnection)
        {
            this.hubConnection = hubConnection;

            // What AppClientCoordinator subscribes to.
            hubConnection.On<string, object?>(SharedAppMessages.PUBLISH_MESSAGE, (message, _) =>
            {
                if (message is SharedAppMessages.DASHBOARD_DATA_CHANGED)
                {
                    Interlocked.Increment(ref messages);
                }
            });
        }

        public int Messages => Volatile.Read(ref messages);

        public ValueTask DisposeAsync() => hubConnection.DisposeAsync();
    }
    //#endif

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
