using Boilerplate.Client.Core.Components.Pages.Tenants;
using Boilerplate.Client.Web;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// The TXT record a tenant adds to prove its domain is copied by eye into a DNS panel, so its name and value read left
/// to right in every language: in Persian or Arabic, <c>_app-verification.example.com</c> would otherwise show its
/// underscore at the wrong end.
/// </summary>
[TestClass]
public class TheDomainCheckReadsLeftToRightTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task TheTxtRecord_Should_ReadLeftToRight()
    {
        await using var ctx = CreateContext();

        var tenant = new TenantDto { Name = "store", Domain = "example.com", DomainVerificationToken = "token-1" };

        var check = ctx.Render<TenantDomainVerification>(parameters => parameters
            .Add(p => p.Tenant, tenant)
            .Add(p => p.Verify, _ => Task.FromResult(tenant))
            .AddCascadingValue(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())))));

        var leftToRight = check.FindAll("bdi[dir=ltr]").Select(bdi => bdi.TextContent.Trim()).ToArray();

        Assert.Contains(TenantDto.DomainVerificationRecordNameOf("example.com"), leftToRight);
        Assert.Contains("token-1", leftToRight);
    }

    /// <summary>A bUnit context with the services the web app's client registers.</summary>
    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();

        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var configuration = new ConfigurationManager();
        configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        configuration["ServerAddress"] = "http://localhost/";

        // bUnit's placeholders for these throw once used; the app's own come from AddClientWebProjectServices.
        ctx.Services.RemoveAll<HttpClient>();
        ctx.Services.RemoveAll<IAuthorizationService>();
        ctx.Services.RemoveAll<AuthenticationStateProvider>();
        ctx.Services.RemoveAll<IAuthorizationPolicyProvider>();

        ctx.Services.AddSingleton<IConfiguration>(configuration);
        ctx.Services.AddLogging();
        ctx.Services.AddClientWebProjectServices(configuration);
        ctx.Services.AddScoped<ClientExceptionHandlerBase, WebClientExceptionHandler>();
        ctx.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri("http://localhost/") });
        ctx.Services.AddBrowserlessClientServices();

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return ctx;
    }
}
