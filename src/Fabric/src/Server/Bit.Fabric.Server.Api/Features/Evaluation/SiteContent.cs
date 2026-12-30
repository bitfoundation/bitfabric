namespace Bit.Fabric.Server.Api.Features.Evaluation;

/// <summary>
/// What the assistant reads of bit Fabric: every public page as Markdown, from the landing page's own
/// <c>/llms-full.txt</c> and <c>/{page}.txt</c> (See its PageMarkdown), and the license, from bitfoundation/bitfabric's
/// LICENSE.md. Each is kept an hour; one that can't be read is asked for again a minute later, and the assistant answers
/// from the last copy meanwhile, for a day at most, or without it when there is none.
/// </summary>
public partial class SiteContent(IHttpClientFactory httpClientFactory, IFusionCache cache, IOptions<ServerApiSettings> settings, ILogger<SiteContent> logger)
{
    public const string HttpClientName = nameof(SiteContent);

    public const string LicenseUrl = "https://raw.githubusercontent.com/bitfoundation/bitfabric/main/LICENSE.md";

    /// <summary>Every page of the site the web app at <paramref name="webAppUrl"/> serves, one after another; null when it can't be read.</summary>
    public Task<string?> All(Uri webAppUrl, CancellationToken cancellationToken)
        => Read(EveryPage(webAppUrl), cancellationToken);

    /// <summary>Where every page of the site is one text, for an AI to read itself.</summary>
    public Uri EveryPage(Uri webAppUrl) => new(Site(webAppUrl), "/llms-full.txt");

    /// <summary>One page, by its address without a culture, such as <c>/features</c>; null when there is none.</summary>
    public Task<string?> Page(Uri webAppUrl, string page, CancellationToken cancellationToken)
    {
        page = $"/{page.Trim().Trim('/')}";

        // Only a page's own address, never a way out of the site: a dot stands between two letters or digits, as in a version.
        if (PagePath().IsMatch(page) is false)
            return Task.FromResult<string?>(null);

        return Read(new Uri(Site(webAppUrl), page is "/" ? "/index.txt" : $"{page}.txt"), cancellationToken);
    }

    /// <summary>
    /// The configured landing page when there is one, whatever address the caller came from, so the caches hold one copy of
    /// the site rather than one per origin a caller can name; the caller's own trusted origin otherwise.
    /// </summary>
    private Uri Site(Uri webAppUrl) => Uri.TryCreate(settings.Value.LandingPageUrl, UriKind.Absolute, out var configured) ? configured : webAppUrl;

    /// <summary>The license every project made with bit Fabric is under, as the public repository has it.</summary>
    public Task<string?> License(CancellationToken cancellationToken) => Read(new Uri(LicenseUrl), cancellationToken);

    private async Task<string?> Read(Uri url, CancellationToken cancellationToken)
    {
        return await cache.GetOrSetAsync<string?>($"SiteContent:{url}", async (context, ct) =>
        {
            try
            {
                using var client = httpClientFactory.CreateClient(HttpClientName);
                using var response = await client.GetAsync(url, ct);

                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadAsStringAsync(ct);

                logger.LogWarning("{Url} couldn't be read for the assistant: {StatusCode}.", url, (int)response.StatusCode);
            }
            catch (Exception exp) when (ct.IsCancellationRequested is false)
            {
                logger.LogWarning(exp, "{Url} couldn't be read for the assistant.", url);
            }

            if (context.StaleValue.GetValueOrDefault() is not null)
                return context.Fail("The last copy stays in use.");

            context.Options.Duration = TimeSpan.FromMinutes(1);
            return null;
        }, options => options.SetDuration(TimeSpan.FromHours(1)).SetFailSafe(true, TimeSpan.FromDays(1), TimeSpan.FromMinutes(1)), cancellationToken);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^/([a-z0-9\-/]|(?<=[a-z0-9])\.(?=[a-z0-9]))*$")]
    private static partial System.Text.RegularExpressions.Regex PagePath();
}
