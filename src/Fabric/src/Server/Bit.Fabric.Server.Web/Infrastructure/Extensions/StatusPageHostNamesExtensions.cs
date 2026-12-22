using Bit.Fabric.Shared.Features.Monitoring;

namespace Microsoft.AspNetCore.Builder;

public static class StatusPageHostNamesExtensions
{
    /// <summary>Set on a request a team's own host name serves its status page for, which carries none of bit Fabric's marks.</summary>
    public const string StatusPageHostKey = "StatusPageHostName";

    extension(WebApplication app)
    {
        /// <summary>
        /// A customer's own host name shows its project's status page alone: any other page of bit Fabric's there, the home page
        /// and the ones that ask for a sign-in included, goes to it. Every other host, bit Fabric's own included, goes on as it came.
        /// </summary>
        public WebApplication UseStatusPageHostNames()
        {
            app.Use(async (context, next) =>
            {
                if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                {
                    var segments = (context.Request.Path.Value ?? "/").Split('/', StringSplitOptions.RemoveEmptyEntries);
                    var culture = segments is [var first, ..] && CultureInfoManager.GetCultureInfo(first) is not null ? first : null;
                    var isHome = segments.Length == (culture is null ? 0 : 1);

                    if ((isHome || context.IsBlazorPageContext()) && await SlugOf(context) is { Length: > 0 } slug)
                    {
                        context.Items[StatusPageHostKey] = true;

                        var path = culture is null ? $"/status/{slug}" : $"/{culture}/status/{slug}";

                        if (string.Equals(context.Request.Path, path, StringComparison.OrdinalIgnoreCase) is false)
                        {
                            context.Response.Redirect(path);
                            return;
                        }
                    }
                }

                await next(context);
            });

            return app;
        }
    }

    /// <summary>
    /// The page a host serves (See PublicStatusController.SlugOf), remembered for a minute per host. The api answers none
    /// with an empty body, which reads as an empty string.
    /// </summary>
    private static async Task<string?> SlugOf(HttpContext context)
    {
        var host = context.Request.Host.Host.ToLowerInvariant();
        var cache = context.RequestServices.GetRequiredService<IMemoryCache>();

        return await cache.GetOrCreateAsync($"status-page-host:{host}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            try
            {
                return await context.RequestServices.GetRequiredService<IPublicStatusController>().SlugOf(host, context.RequestAborted);
            }
            catch (Exception exp) when (exp is not OperationCanceledException)
            {
                return null; // The api not answering is no reason to fail bit Fabric's own pages.
            }
        });
    }
}
