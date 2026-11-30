using Microsoft.Extensions.Hosting;

namespace Boilerplate.Server.Shared.Infrastructure.Services;

/// <summary>
/// The values of the security headers UseSecurityHeaders sends that bit Fabric reads back from <c>/bitfabric/v1/settings</c>
/// (See DeploymentConfigurationReader), kept here so the two can't drift apart.
/// </summary>
public static class AppSecurityHeaders
{
    /// <summary>What UseSecurityHeaders sends as Strict-Transport-Security over https: 30 days, the framework default.</summary>
    public const string StrictTransportSecurity = "max-age=2592000";

    /// <summary>
    /// The Content-Security-Policy UseSecurityHeaders sends with a response that sets none of its own.
    /// 'object-src none': Blocks legacy plugins like Flash.
    /// 'frame-ancestors self': Modern replacement for X-Frame-Options.
    /// 'form-action self': Restricts forms to only submit to your own domain (prevents form hijacking).
    /// Outside Development, 'upgrade-insecure-requests' automatically upgrades any HTTP request to HTTPS.
    /// </summary>
    public static string ContentSecurityPolicyOf(IHostEnvironment environment)
    {
        var csp = "object-src 'none'; frame-ancestors 'self'; form-action 'self'; worker-src 'self'; base-uri 'self';";

        return environment.IsDevelopment() ? csp : $"{csp} upgrade-insecure-requests;";
    }
}
