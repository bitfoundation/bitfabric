using Microsoft.Extensions.Options;

namespace Bit.Fabric.Client.Core;

public partial class ClientCoreSettings : SharedSettings
{
    /// <summary>
    /// If you're running Bit.Fabric.Server.Web project, then you can also use relative urls such as / for Blazor Server and WebAssembly
    /// </summary>
    [Required]
    public string ServerAddress { get; set; } = default!;



    /// <summary>
    /// When the Blazor Hybrid app sends a request to the API server, and the API server and web app are hosted on different URLs,
    /// the origin of the generated links (e.g., email confirmation links) will depend on `WebAppUrl` value.
    /// The config is relevant for Blazor Hybrid apps only.
    /// </summary>
    public Uri? WebAppUrl { get; set; }

    /// <summary>
    /// The landing page, bitfabric.co, which has the public pages - Features, Pricing, Terms and the rest - that the app links
    /// to under the current culture.
    /// </summary>
    [Required]
    public Uri LandingPageUrl { get; set; } = default!;

    /// <summary>A public page of the landing page, such as <see cref="PageUrls.Pricing"/>, under the current culture.</summary>
    public string SiteUrl(string url) => new Uri(LandingPageUrl, CultureInfoManager.GetCurrentCultureUrl(url).TrimStart('/')).ToString();

    /// <summary>
    /// The <c>summary.json</c> of the app's status page, such as bit Fabric's
    /// https://api.bitfabric.co/api/v1/PublicStatus/Summary/{page} or any Statuspage-compatible one, or a Better Stack
    /// page's index.json. A few seconds after the app opens, it asks once and tells its users about an incident or a planned
    /// maintenance (See StatusPageNotice). Empty, as it ships, asks nothing.
    /// </summary>
    public string? StatusPageSummaryUrl { get; set; }

    /// <summary>
    /// Server.Api's Authentication:Google:ClientId, for the one-tap button on the sign-in pages: Google's own button on the
    /// web, and Android's own sign-in sheet in the Android app. Empty shows no such button.
    /// </summary>
    public string? GoogleClientId { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var validationResults = base.Validate(validationContext).ToList();


        return validationResults;
    }
}

[OptionsValidator]
public partial class ClientCoreSettingsValidator : IValidateOptions<ClientCoreSettings>
{
}
