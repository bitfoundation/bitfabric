//+:cnd:noEmit
using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// A deployment starts the apps' new containers without a name on the network visitors come through, and gives them one
/// once all of them are healthy ("Replace the apps" of .github/workflows/cd-template.yml).
/// </summary>
[TestClass]
public class PublishedAppsAreReachedOnTheirOwnNetworkTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task TheAppsAndWhatRoutesToThem_Should_ShareASecondNetwork()
    {
        var folder = Directory.CreateTempSubdirectory("aspire-publish-");

        try
        {
            var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
                ["--operation", "publish", "--step", "publish-compose", "--output-path", folder.FullName], TestContext.CancellationToken);

            await using var app = await builder.BuildAsync(TestContext.CancellationToken);
            await app.RunAsync(TestContext.CancellationToken);

            Dictionary<string, List<string>> networksOf = [];
            var service = "";
            foreach (var line in await File.ReadAllLinesAsync(Path.Combine(folder.FullName, "docker-compose.yaml"), TestContext.CancellationToken))
            {
                if (line.StartsWith("  ") && line[2] is not ' ' && line.EndsWith(':'))
                {
                    service = line.Trim(' ', ':', '"');
                }
                else if (line.Trim() is "- \"aspire\"" or "- \"entrance\"")
                {
                    networksOf.TryAdd(service, []);
                    networksOf[service].Add(line.Trim(' ', '-', '"'));
                }
            }

            string[] expected =
            [
                //#if (cloudflare == true)
                "cloudflare-tunnel",
                //#else
                "reverse-proxy",
                //#endif
                //#if (api == "Standalone")
                "serverapi",
                //#endif
                "serverweb",
                "landingpage"
            ];

            Assert.AreSequenceEqual(expected.Order(), networksOf.Where(service => service.Value.Contains("entrance")).Select(service => service.Key).Order());
            Assert.IsTrue(expected.All(name => networksOf[name].Contains("aspire")), "The apps reach the database and each other on Aspire's network.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
