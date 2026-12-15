using System.Security.Cryptography;
using Boilerplate.Server.Api.Infrastructure.HealthChecks;

namespace Boilerplate.Server.Api.Infrastructure.Services;

/// <summary>
/// Proves that whoever claims a domain controls its DNS: they add a TXT record holding a token only this app gave them,
/// at a name under the domain, which nobody else can write. A record name with a leading underscore stays clear of the
/// domain's own records, the CNAME a subdomain usually has included.
/// </summary>
public partial class DomainVerification
{
    public static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    /// <summary>Through the machine's own DNS servers. Tests replace it, as they have no DNS of their own.</summary>
    public virtual async Task<bool> IsVerified(string recordName, string token, CancellationToken cancellationToken)
    {
        var records = await EmailDeliveryHealthCheck.LookupTxtWithDnsClient(recordName, cancellationToken);

        return records.Any(record => string.Equals(record.Trim(), token, StringComparison.Ordinal));
    }
}
