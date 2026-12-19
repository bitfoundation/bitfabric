using Bit.Fabric.LandingPage.Client.Infrastructure.Services;

namespace Bit.Fabric.Tests.Infrastructure.Services;

/// <summary>The version the test server's lines install bit CLI at, so no test asks nuget.org (See the landing page's ServerBitCliInstallVersion).</summary>
public class TestBitCliInstallVersion : IBitCliInstallVersion
{
    public const string Version = "11.0.0-pre-26";

    public Task<string?> Get(CancellationToken cancellationToken) => Task.FromResult<string?>(Version);
}
