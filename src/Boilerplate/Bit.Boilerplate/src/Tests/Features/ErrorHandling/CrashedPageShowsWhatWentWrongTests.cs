using Bunit;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Web;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Tests.Features.ErrorHandling;

[TestClass]
public class CrashedPageShowsWhatWentWrongTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A page that crashes is replaced by the error boundary's page, which tells the user what went wrong instead of leaving
    /// a blank screen. That page takes the place of the layout, and so of its modal container: a message box asked for
    /// then would never show, so a known exception's message, written for the user, is on the boundary's page itself.
    /// Rendered in memory on the app's own client services, so it needs no server and no browser.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task CrashedPageShowsWhatWentWrong()
    {
        await using var ctx = new BunitContext();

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

        var shownModals = 0;
        ctx.Services.GetRequiredService<BitModalService>().OnAddModal += _ =>
        {
            Interlocked.Increment(ref shownModals);
            return Task.CompletedTask;
        };

        var cut = ctx.Render<AppErrorBoundary>(parameters => parameters.AddChildContent<KnownExceptionThrower>());

        await cut.WaitForAssertionAsync(() => Assert.Contains(KnownExceptionThrower.Message, cut.Markup, "The crashed page doesn't say what went wrong."), TimeSpan.FromSeconds(10));

        Assert.AreEqual(0, Volatile.Read(ref shownModals), "The message went to a message box, which the boundary's page leaves nowhere to show.");

        // The address changes, as Back does, and the page of that address shows.
        KnownExceptionThrower.Throws = false;
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/another-page");

        await cut.WaitForAssertionAsync(() => Assert.DoesNotContain(KnownExceptionThrower.Message, cut.Markup, "The error stays over the next page."), TimeSpan.FromSeconds(10));
    }

    private sealed class KnownExceptionThrower : ComponentBase
    {
        public const string Message = "The order has already been shipped.";

        public static bool Throws { get; set; } = true;

        protected override void OnInitialized()
        {
            if (Throws) throw new DomainLogicException(Message);
        }
    }
}
