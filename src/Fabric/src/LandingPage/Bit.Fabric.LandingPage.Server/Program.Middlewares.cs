using Microsoft.AspNetCore.Localization;

namespace Bit.Fabric.LandingPage.Server;

public static partial class Program
{
    extension(WebApplication app)
    {
        public void ConfigureLandingPageMiddlewares()
        {
            var env = app.Environment;

            app.UseLandingForwardedHeaders();


            if (env.IsDevelopment() is false)
            {
                app.UseLandingExceptionHandler();
                app.UseHttpsRedirection();
                app.UseResponseCompression();
                app.UseLandingSecurityHeaders();
            }

            var cultures = LandingCultures.Supported.Select(s => s.Culture).ToArray();
            app.UseRequestLocalization(new RequestLocalizationOptions
            {
                SupportedCultures = cultures,
                SupportedUICultures = cultures,
                DefaultRequestCulture = new RequestCulture(LandingCultures.Default),
                // The address first; without a culture in it, the query, the cookie and the browser's languages, which UseLandingCultureUrls sends it to
                RequestCultureProviders = [new LandingUrlCultureProvider(), new QueryStringRequestCultureProvider(), new CookieRequestCultureProvider(), new AcceptLanguageHeaderRequestCultureProvider()],
                FallBackToParentUICultures = true,
                ApplyCurrentCultureToResponseHeaders = true
            });

            app.UseLandingNotFound();

            app.UseLandingStaticFiles();

            app.UseRouting();

            app.UseLandingCultureUrls();

            app.UseLandingNoIndexHeader();

            app.UseUnknownReleaseRedirection();

            app.UseOutputCache();

            app.UseAntiforgery();

            app.MapGet("/alive", () => Results.Ok()).ExcludeFromDescription();
            app.MapHealthChecks("/health").CacheOutput(LandingOutputCaches.Health);

            app.MapLandingSeo();
            app.MapInstallers();

            app.MapRazorComponents<Components.App>()
                .CacheOutput(LandingOutputCaches.ResponseCache)
                .AddInteractiveServerRenderMode()
                .AddInteractiveWebAssemblyRenderMode()
                .AddAdditionalAssemblies(typeof(Client.Program).Assembly);
        }
    }
}
