using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Server.Api.Features.Identity.OAuth;

namespace Bit.Fabric.Tests.Features.Diagnostics;

/// <summary>
/// Every operation in the api's reference sits under a tag that says what it is for. A minimal api mapped without
/// <c>WithTags</c> gets the assembly's name, or the name of the class its handler is in, which groups it nowhere.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public partial class OpenApiTagsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task OpenApi_Should_TagEveryOperation()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        using var httpClient = server.CreateRawHttpClient();
        using var document = JsonDocument.Parse(await httpClient.GetStringAsync(new Uri(server.ApiAppAddress, "openapi/v1.json"), TestContext.CancellationToken));

        Dictionary<string, string[]> tagsByOperation = [];

        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject().Where(item => item.Value.ValueKind is JsonValueKind.Object && item.Value.TryGetProperty("responses", out _)))
            {
                tagsByOperation[$"{operation.Name.ToUpperInvariant()} {path.Name}"] = operation.Value.TryGetProperty("tags", out var tags)
                    ? [.. tags.EnumerateArray().Select(tag => tag.GetString()!)]
                    : [];
            }
        }

        var untagged = tagsByOperation.Where(operation => operation.Value.Length is 0
                                                          || operation.Value.Any(tag => tag.EndsWith(".Server.Api", StringComparison.Ordinal)
                                                                                        || tag.EndsWith("Endpoints", StringComparison.Ordinal)))
                                      .Select(operation => $"{operation.Key}: [{string.Join(", ", operation.Value)}]")
                                      .ToArray();

        Assert.IsEmpty(untagged, $"Operations without a tag of their own: {string.Join("; ", untagged)}");

        foreach (var path in new[] { "/.well-known/openid-configuration", "/.well-known/jwks", "/.well-known/oauth-protected-resource", "/.well-known/oauth-protected-resource/{resourcePath}", "/.well-known/oauth-authorization-server" })
        {
            Assert.AreSequenceEqual([OAuthEndpoints.Tag], tagsByOperation[$"GET {path}"], path);
        }

        foreach (var path in new[] { BitFabricPaths.HealthV1, BitFabricPaths.SettingsV1 })
        {
            Assert.AreSequenceEqual([BitFabricPaths.Tag], tagsByOperation[$"GET {path}"], path);
        }
    }
}
