using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Localization;
using Microsoft.Net.Http.Headers;

namespace Microsoft.AspNetCore.Builder;

public static class WebApplicationExtensions
{
    extension(WebApplication app)
    {
        // [mirror] forwarded headers setup - keep in sync with:
        // - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Extensions/WebApplicationExtensions.cs (UseAppForwardedHeaders)
        public WebApplication UseLandingForwardedHeaders()
        {
            var section = app.Configuration.GetSection("ForwardedHeaders");

            if (section.Exists() is false)
                return app;

            var options = new ForwardedHeadersOptions();
            options.ForwardedHeaders = section.GetValue(nameof(ForwardedHeadersOptions.ForwardedHeaders), options.ForwardedHeaders);
            options.ForwardLimit = section.GetValue(nameof(ForwardedHeadersOptions.ForwardLimit), options.ForwardLimit);
            options.ForwardedForHeaderName = section.GetValue(nameof(ForwardedHeadersOptions.ForwardedForHeaderName), options.ForwardedForHeaderName)!;
            options.ForwardedHostHeaderName = section.GetValue(nameof(ForwardedHeadersOptions.ForwardedHostHeaderName), options.ForwardedHostHeaderName)!;
            options.ForwardedProtoHeaderName = section.GetValue(nameof(ForwardedHeadersOptions.ForwardedProtoHeaderName), options.ForwardedProtoHeaderName)!;

            foreach (var host in section.GetSection(nameof(ForwardedHeadersOptions.AllowedHosts)).Get<string[]>() ?? [])
                options.AllowedHosts.Add(host);
            foreach (var host in app.Services.GetRequiredService<LandingServerSettings>().TrustedOrigins.Select(LandingServerSettings.GetTrustedOriginHost))
                options.AllowedHosts.Add(host);
            foreach (var proxy in section.GetSection("KnownProxies").Get<string[]>() ?? [])
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            foreach (var network in section.GetSection("KnownIPNetworks").Get<string[]>() ?? [])
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));

            if (app.Environment.IsDevelopment() || options.AllowedHosts.Any())
            {
                app.UseForwardedHeaders(options);
            }

            return app;
        }

        // [mirror] the security baseline these headers set - keep in sync with:
        // - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Extensions/WebApplicationExtensions.cs (UseSecurityHeaders)
        public WebApplication UseLandingSecurityHeaders()
        {
            var otlpOrigin = app.Configuration.GetBrowserOtlpEndpoint()?.Endpoint.GetLeftPart(UriPartial.Authority);
            var telemetryOrigins = "https://*.applicationinsights.azure.com https://dc.services.visualstudio.com";

            // The assistant's: its hub, the images it shows and every request of its features go to the api
            var api = app.Services.GetRequiredService<LandingAddresses>().Api;
            var apiOrigin = api.GetLeftPart(UriPartial.Authority);
            var apiSocketOrigin = $"{(api.Scheme == Uri.UriSchemeHttps ? Uri.UriSchemeWss : Uri.UriSchemeWs)}://{api.Authority}";

            var csp = string.Join(' ',
                "default-src 'self';",
                "script-src 'self' 'unsafe-inline' 'wasm-unsafe-eval';",
                "style-src 'self' 'unsafe-inline';",
                $"img-src 'self' data: blob: {apiOrigin};",
                "font-src 'self';",
                $"connect-src 'self' {apiOrigin} {apiSocketOrigin} {telemetryOrigins}{(otlpOrigin is null ? null : $" {otlpOrigin}")};",
                // An answer read aloud plays from a blob, after the silent data: clip its click plays to let a phone play it
                "media-src 'self' blob: data:;",
                "frame-src 'none';",
                "object-src 'none';",
                "frame-ancestors 'self';",
                "form-action 'self';",
                "worker-src 'self';",
                "base-uri 'self';",
                "upgrade-insecure-requests;");

            app.Use(async (context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;

                    if (context.Request.IsHttps && IPAddress.TryParse(context.Request.Host.Host, out var ip) is false && context.Request.Host.Host is not "localhost")
                    {
                        headers.StrictTransportSecurity = "max-age=31536000";
                    }

                    headers.XContentTypeOptions = "nosniff";
                    headers.XFrameOptions = "SAMEORIGIN";
                    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                    // The assistant's dictation and voice calls use the microphone
                    headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=(self), payment=(), usb=(), display-capture=()";
                    headers["Cross-Origin-Opener-Policy"] = "same-origin";

                    if (headers.ContentType.ToString().StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
                    {
                        headers.ContentSecurityPolicy = csp;
                    }

                    if (app.Environment.IsProduction() is false)
                    {
                        headers["X-Robots-Tag"] = "noindex, nofollow";
                    }

                    return Task.CompletedTask;
                });

                await next.Invoke();
            });

            return app;
        }

        // [mirror] one address per page, under its culture - keep in sync with:
        // - src/Server/Bit.Fabric.Server.Web/Infrastructure/Extensions/WebApplicationExtensions.cs (UseCultureUrlRedirection)
        /// <summary>
        /// Makes <c>/{culture}/...</c> the one address a page is served under: 302s <c>/about</c>, <c>/about?culture=fa-IR</c>
        /// and <c>/FA-ir/about</c> onto it, in the culture UseRequestLocalization resolved (the address, the query, the cookie,
        /// the browser's languages). The redirect depends on the caller, so it is never cached.
        /// </summary>
        public WebApplication UseLandingCultureUrls()
        {
            if (LandingCultures.InvariantGlobalization)
                return app;

            app.Use(async (context, next) =>
            {
                var request = context.Request;

                if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) is false
                    || context.IsBlazorPageContext() is false)
                {
                    await next(context);
                    return;
                }

                var culture = CultureInfo.CurrentUICulture.Name;

                var path = request.Path.Value ?? "/";
                var segments = path.Split('/');
                var firstSegment = segments.Length > 1 ? segments[1] : string.Empty;

                var hasCultureQueryParameter = request.Query.ContainsKey("culture");

                if (hasCultureQueryParameter is false && string.Equals(firstSegment, culture, StringComparison.Ordinal))
                {
                    await next(context);
                    return;
                }

                var barePath = LandingCultures.Find(firstSegment) is not null
                    ? $"/{string.Join('/', segments.Skip(2))}"
                    : path;

                var query = request.QueryString;
                if (hasCultureQueryParameter)
                {
                    var queryParameters = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query.Value);
                    queryParameters.Remove("culture");
                    query = QueryString.Create(queryParameters);
                }

                context.Response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };
                context.Response.Redirect(UriHelper.BuildRelative(request.PathBase, $"/{culture}{barePath}", query));
            });

            return app;
        }

        /// <summary>
        /// Sends <c>X-Robots-Tag: noindex</c> with every page <see cref="LandingRoutes.IsNoIndex"/> names. LandingPageData renders
        /// the same as a meta tag, and a header is read from the first response.
        /// </summary>
        public WebApplication UseLandingNoIndexHeader()
        {
            app.Use(async (context, next) =>
            {
                if (context.IsBlazorPageContext() && LandingRoutes.IsNoIndex(context.Request.GetUri()))
                {
                    context.Response.Headers["X-Robots-Tag"] = "noindex";
                }

                await next(context);
            });

            return app;
        }

        /// <summary>
        /// Sends an address under /releases that names a version without release notes to the not-found page, which answers
        /// 404: ReleasesPage takes any version from its address, and only <see cref="LandingReleases"/> knows which have notes.
        /// </summary>
        public WebApplication UseUnknownReleaseRedirection()
        {
            app.Use(async (context, next) =>
            {
                if ((HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                    && context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Components.Endpoints.ComponentTypeMetadata>()?.Type == typeof(ReleasesPage)
                    && context.GetRouteValue(nameof(ReleasesPage.Version)) is string version
                    && LandingReleases.Find(version) is null)
                {
                    context.Response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };
                    context.Response.Redirect($"{LandingRoutes.NotFound}{QueryString.Create("url", context.Request.GetEncodedPathAndQuery())}");
                    return;
                }

                await next(context);
            });

            return app;
        }

        /// <summary>
        /// The not-found page answers 404, and an address no endpoint has is sent to it: the router's own not-found render
        /// would answer an empty 404 while prerendering.
        /// </summary>
        public WebApplication UseLandingNotFound()
        {
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.Value?.EndsWith(LandingRoutes.NotFound, StringComparison.OrdinalIgnoreCase) is true)
                {
                    context.Response.OnStarting(() =>
                    {
                        if (context.Response.StatusCode is StatusCodes.Status200OK)
                        {
                            context.Response.StatusCode = StatusCodes.Status404NotFound;
                        }
                        return Task.CompletedTask;
                    });
                }

                await next(context);
            });

            app.UseStatusCodePages(new StatusCodePagesOptions
            {
                HandleAsync = statusCodeContext =>
                {
                    var httpContext = statusCodeContext.HttpContext;

                    if (httpContext.Response.StatusCode is StatusCodes.Status404NotFound
                        && httpContext.GetEndpoint() is null
                        && httpContext.Request.Path.StartsWithSegments("/_framework") is false
                        && httpContext.Request.Path.StartsWithSegments("/_content") is false)
                    {
                        // The next deployment may bring the file
                        httpContext.Response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };
                        httpContext.Response.Redirect($"{LandingRoutes.NotFound}{QueryString.Create("url", httpContext.Request.GetEncodedPathAndQuery())}");
                    }

                    return Task.CompletedTask;
                }
            });

            return app;
        }

        // Plain HTML, since Blazor may be what failed; a 500 gets no cache header, so a CDN doesn't keep it
        public WebApplication UseLandingExceptionHandler()
        {
            app.UseExceptionHandler(new ExceptionHandlerOptions
            {
                // A bad request is the caller's fault: it isn't a 500, and it isn't worth an error in the log
                StatusCodeSelector = exception => exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError,
                SuppressDiagnosticsCallback = context => context.Exception is BadHttpRequestException,
                ExceptionHandler = async context =>
                {
                    var path = context.Features.Get<IExceptionHandlerPathFeature>()?.Path ?? string.Empty;
                    var culture = LandingCultures.Find(path.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()) ?? LandingCultures.Default;
                    LandingCultures.Apply(culture);

                    var localizer = context.RequestServices.GetRequiredService<IStringLocalizer<LandingStrings>>();

                    context.Response.ContentType = "text/html; charset=utf-8";
                    await context.Response.WriteAsync($"""
                        <!DOCTYPE html>
                        <html lang="{culture.Name}" dir="{(culture.TextInfo.IsRightToLeft ? "rtl" : "ltr")}">
                        <meta charset="utf-8" />
                        <meta name="viewport" content="width=device-width, initial-scale=1" />
                        <meta name="color-scheme" content="light dark" />
                        <title>{localizer[nameof(LandingStrings.ErrorPageTitle)]}</title>
                        <body style="display:grid;place-content:center;gap:8px;min-height:90vh;margin:0;padding:16px;text-align:center;font-family:system-ui,sans-serif">
                        <h1 style="margin:0;font-size:1.5rem">{localizer[nameof(LandingStrings.ErrorPageTitle)]}</h1>
                        <p style="margin:0">{localizer[nameof(LandingStrings.ErrorPageBody)]}</p>
                        <p><a href="">{localizer[nameof(LandingStrings.ErrorPageReload)]}</a></p>
                        </body>
                        </html>
                        """);
                }
            });

            return app;
        }

        public WebApplication UseLandingStaticFiles()
        {
            var env = app.Environment;

            // [mirror] static file cache headers - keep in sync with:
            // - src/Server/Bit.Fabric.Server.Web/Program.Middlewares.cs
            app.Use(async (context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.GetTypedHeaders();

                    if (env.IsDevelopment())
                    {
                        headers.CacheControl = new() { NoCache = true };
                    }
                    else if (context.Request.Query.ContainsKey("v") && env.WebRootFileProvider.GetFileInfo(context.Request.Path).Exists)
                    {
                        headers.CacheControl = new() { Public = true, NoTransform = true, MaxAge = TimeSpan.FromDays(7) };
                    }
                    // A page's own lifetime is its LandingResponseCacheAttribute's (See LandingResponseCachePolicy)

                    return Task.CompletedTask;
                });

                await next.Invoke();
            });

            // Before UseStaticFiles, which would serve the plain file and leave it to be compressed on every request
            app.UsePrecompressedStaticFiles();

            app.UseStaticFiles();

            return app;
        }

        // [mirror] precompressed static files - keep in sync with:
        // - src/Server/Bit.Fabric.Server.Web/Infrastructure/Extensions/WebApplicationExtensions.cs (UsePrecompressedStaticFiles)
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
    }
}
