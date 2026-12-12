//+:cnd:noEmit
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Server.Api.Features.Tenants;
//#if (module == "Sales")
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Features.Categories;
//#endif

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public partial class AUrlNamingATenantAnswersOnlyItsMembersTests
{
    private const string Password = "P@ssw0rdP@ssw0rd";

    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromSeconds(5);

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The CDN edge keeps the answer to a url naming a tenant for whoever asks for that url, so the server answers it only
    /// for that tenant's signed-in members. The app names its member's tenant in its requests, keeps their answers on the
    /// edge, and once the access token expired asks again with a refreshed one, or as an anonymous visitor once the session
    /// is over.
    /// </summary>
    [TestMethod]
    public async Task AUrlNamingATenantAnswersOnlyItsMembers()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(
            // A device's app, whose JavaScript runs: without it the app never refreshes a token (See AuthDelegatingHandler).
            configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Scoped(_ => A.Fake<IJSRuntime>())),
            configureTestConfiguration: configuration =>
            {
                configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
                configuration["Identity:BearerTokenExpiration"] = AccessTokenLifetime.ToString();
            }).Start(cancellationToken);

        var tenant = new Tenant { Id = Guid.NewGuid(), Name = $"t{Guid.NewGuid():N}", Title = "Second store" };
        var email = $"member-{Guid.NewGuid():N}@bitfabric.co";
        //#if (module == "Sales")
        var productName = $"BYD Seal {Guid.NewGuid():N}"[..20];
        //#endif

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Tenants.AddAsync(tenant, cancellationToken);
            //#if (module == "Sales")
            var category = new Category { Id = Guid.NewGuid(), Name = $"BYD {Guid.NewGuid():N}"[..20], Color = "#D32F2F", TenantId = tenant.Id };
            await dbContext.AddRangeAsync([category, new Product { Id = Guid.NewGuid(), ShortId = Random.Shared.Next(1_000_000, int.MaxValue), Name = productName, Price = 41_990M, CategoryId = category.Id, TenantId = tenant.Id }], cancellationToken);
            //#endif
            await dbContext.SaveChangesAsync(cancellationToken);

            var member = new User { Email = email, UserName = email, EmailConfirmed = true };
            var created = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(member, Password);
            Assert.IsTrue(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Description)));

            // Accepted, so signing in selects her tenant.
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = member.Id, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await using var memberClient = server.CreateAppClient();
        await memberClient.AuthManager.SignIn(new() { Email = email, Password = Password, RememberMe = true }, cancellationToken);

        var storage = memberClient.Services.GetRequiredService<IStorageService>();
        var accessToken = await storage.GetItem("access_token");

        // ---- Only the tenant's own signed-in members are answered under its url ----
        // An attachment that does not exist answers 404 to whoever passes the check, and the check runs before it.
        var attachmentUrl = $"api/v1/Attachment/GetAttachment/{Guid.NewGuid()}/{AttachmentKind.UserProfileImageSmall}";
        var tenantParameter = AppResponseCacheAttribute.TenantQueryParameterName;

        Assert.AreEqual(HttpStatusCode.NotFound, await StatusOf(null, attachmentUrl), "The control: the url without a tenant passes.");
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusOf(null, $"{attachmentUrl}?{tenantParameter}={tenant.Id}"),
            "An anonymous caller was answered under a tenant's url, an answer the edge would then hand to that tenant's members.");
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusOf(accessToken, $"{attachmentUrl}?{tenantParameter}={Guid.NewGuid()}"),
            "A member of one tenant was answered under another tenant's url.");
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusOf(accessToken, $"{attachmentUrl}?{tenantParameter}={tenant.Id}"),
            "A member was turned away from her own tenant's url.");

        //#if (module == "Sales")
        // ---- The app's request names her tenant, and the edge keeps its answer ----
        using (var response = await memberClient.HttpClient.GetAsync("api/v1/ProductView/Get?$top=10&$orderby=Name", cancellationToken))
        {
            response.EnsureSuccessStatusCode();

            Assert.Contains($"{tenantParameter}={tenant.Id}", response.RequestMessage!.RequestUri!.Query);
            Assert.Contains($"Edge:{5 * 60}", string.Join(",", response.Headers.GetValues("App-Cache-Response")),
                "A member's answer to a url naming her tenant is left to the origin, as if the edge could not tell tenants apart.");
            Assert.Contains(productName, await response.Content.ReadAsStringAsync(cancellationToken));
        }
        //#endif

        // ---- An expired access token is refreshed, and the request is asked again under the refreshed token's tenant ----
        // The same missing attachment through the app: a 404 is the api's own answer, past the check, and a 401 the check's.
        await Task.Delay(AccessTokenLifetime + TimeSpan.FromSeconds(1), cancellationToken);

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => memberClient.HttpClient.GetAsync(attachmentUrl, cancellationToken),
            "Once her access token expired, the url naming her tenant was not asked again with a refreshed token.");
        Assert.AreNotEqual(accessToken, await storage.GetItem("access_token"), "The answer came without a refresh, so the check above proves nothing.");

        // ---- Once the session is over, the request is asked again as an anonymous visitor's, naming no tenant ----
        await using (var anotherDevice = server.CreateAppClient())
        {
            await anotherDevice.GetController<IIdentityController>().RevokeRefreshToken(new() { RefreshToken = await storage.GetItem("refresh_token") }, cancellationToken);
        }

        await Task.Delay(AccessTokenLifetime + TimeSpan.FromSeconds(1), cancellationToken);

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => memberClient.HttpClient.GetAsync(attachmentUrl, cancellationToken),
            "Once her session was over, the request still named her tenant, so the api turned it away instead of answering it as a visitor's.");
        Assert.IsNull(await storage.GetItem("access_token"), "The session is over, but the app still holds its token.");

        async Task<HttpStatusCode> StatusOf(string? token, string url)
        {
            using var httpClient = new HttpClient { BaseAddress = server.ApiAppAddress };
            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            if (token is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);

            return response.StatusCode;
        }
    }
}
