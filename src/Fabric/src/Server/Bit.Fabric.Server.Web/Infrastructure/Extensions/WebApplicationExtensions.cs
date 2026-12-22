using System.Reflection;
using System.Runtime.Loader;
using Bit.Fabric.Client.Core.Components.Pages.Management;
using Bit.Fabric.Server.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace Microsoft.AspNetCore.Builder;

public static partial class WebApplicationExtensions
{
    extension(WebApplication app)
    {
        /// <summary>
        /// Makes <c>/{culture}/...</c> the one url a Blazor page is served under: 302s <c>/about</c>,
        /// <c>/about?culture=fa-IR</c> and <c>/FA-ir/about</c> onto the canonical form. With the culture in the path
        /// the url alone identifies the language variant, which is what lets pre-rendered pages be cached on the CDN
        /// edge and in the browser (See <c>AppResponseCachePolicy</c>) while one purge by the bare path still clears
        /// every culture of a page. The redirect target is whatever <c>UseLocalization</c>'s provider chain resolved
        /// (query, route, cookie, Accept-Language) - the user's preference decides where a culture-less url lands,
        /// while a url that names a culture is served in that culture for everyone. The redirect itself is
        /// per-caller: 302 and never cacheable.
        /// </summary>
        public WebApplication UseCultureUrlRedirection()
        {
            if (CultureInfoManager.InvariantGlobalization)
                return app;

            app.Use(async (context, next) =>
            {
                var request = context.Request;

                if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) is false
                    || context.IsBlazorPageContext() is false
                    // The service worker's app-shell request must be served as requested: a service worker may not
                    // answer a navigation with a `redirected` response - and with `no-prerender` nothing is rendered.
                    || request.Query.ContainsKey("no-prerender"))
                {
                    await next(context);
                    return;
                }

                // What UseLocalization resolved for this request; always one of the supported cultures.
                var culture = CultureInfo.CurrentUICulture.Name;

                var path = request.Path.Value ?? "/";
                var segments = path.Split('/'); // The path always starts with '/', so segments[0] is empty.
                var firstSegment = segments.Length > 1 ? segments[1] : string.Empty;

                var hasCultureQueryParameter = request.Query.ContainsKey("culture");

                if (hasCultureQueryParameter is false && string.Equals(firstSegment, culture, StringComparison.Ordinal))
                {
                    await next(context); // Already canonical.
                    return;
                }

                // A miscased or query-overruled culture segment is replaced rather than prefixed twice.
                var barePath = CultureInfoManager.GetCultureInfo(firstSegment) is not null
                    ? $"/{string.Join('/', segments.Skip(2))}"
                    : path;

                var query = request.QueryString;
                if (hasCultureQueryParameter)
                {
                    var queryParameters = AppQueryStringCollection.Parse(query.Value ?? string.Empty);
                    queryParameters.Remove("culture");
                    query = queryParameters is { Count: > 0 } ? new QueryString($"?{queryParameters}") : QueryString.Empty;
                }

                // 302 and never cacheable: the target depends on the caller's cookie and Accept-Language, and a
                // remembered redirect would pin one user's language onto a url forever.
                context.Response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };
                context.Response.Redirect(UriHelper.BuildRelative(request.PathBase, $"/{culture}{barePath}", query));
            });

            return app;
        }

        /// <summary>
        /// Serves the .br file the publish wrote next to a static file to a browser that accepts Brotli, _framework's
        /// included, instead of leaving UseResponseCompression to compress it again.
        /// </summary>
        public WebApplication UsePrecompressedStaticFiles()
        {
            var contentTypes = new FileExtensionContentTypeProvider();
            contentTypes.Mappings[".br"] = "application/octet-stream";

            app.UseWhen(context => (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                && context.GetEndpoint()?.RequestDelegate is null
                && contentTypes.TryGetContentType(context.Request.Path.Value!, out _)
                && app.Environment.WebRootFileProvider.GetFileInfo($"{context.Request.Path}.br").Exists, precompressedApp =>
            {
                precompressedApp.Use(async (context, next) =>
                {
                    context.Response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);

                    if (context.Request.GetTypedHeaders().AcceptEncoding.Any(encoding => encoding.Value.Equals("br", StringComparison.OrdinalIgnoreCase) && encoding.Quality is not 0))
                    {
                        context.Request.Path = $"{context.Request.Path}.br";
                        context.Response.Headers.ContentEncoding = "br";
                        context.Response.GetTypedHeaders().CacheControl = new() { NoTransform = true };
                    }

                    await next.Invoke();
                });

                precompressedApp.UseStaticFiles(new StaticFileOptions
                {
                    ContentTypeProvider = contentTypes,
                    OnPrepareResponse = file =>
                    {
                        if (file.Context.Response.Headers.ContentEncoding == "br"
                            && contentTypes.TryGetContentType(Path.GetFileNameWithoutExtension(file.File.Name), out var contentType))
                        {
                            file.Context.Response.ContentType = contentType;
                        }
                    }
                });
            });

            return app;
        }

        /// <summary>
        /// Keeps the whole of this host out of search engines: the pages people search for are the landing page's
        /// (bitfabric-internal/specs/home-page.md). A team's status page on its own host name is that team's to have indexed.
        /// </summary>
        public WebApplication UseNoIndexHeader()
        {
            app.Use(async (context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    if (context.Items.ContainsKey(StatusPageHostNamesExtensions.StatusPageHostKey) is false)
                    {
                        context.Response.Headers["X-Robots-Tag"] = "noindex";
                    }

                    return Task.CompletedTask;
                });

                await next(context);
            });

            return app;
        }

        /// <summary>
        /// The settings only Server.Web declares, for the App settings page when it runs in the browser, which has no
        /// <see cref="ServerWebSettings"/> to find them in. Only that page reads it, so the api reference leaves it out.
        /// </summary>
        public WebApplication MapAppSettingsCatalog()
        {
            app.MapGet(AppSettingsPage.ServerWebCatalogUrl, (IConfiguration configuration) => AppSettingsCatalog.ToDtos(typeof(ServerWebSettings), configuration))
                .ExcludeFromDescription();

            return app;
        }
    }
}
