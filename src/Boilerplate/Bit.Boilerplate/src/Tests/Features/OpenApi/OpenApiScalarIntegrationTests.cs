using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Server.Api.Features.Identity.OAuth;

namespace Boilerplate.Tests.Features.OpenApi;

[TestClass, TestCategory("IntegrationTest")]
public partial class OpenApiScalarIntegrationTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Verifies the API documentation surface is wired up end-to-end (See <c>Program.Middlewares</c>: <c>MapOpenApi</c>
    /// and <c>MapScalarApiReference</c>, both output-cached). Two things must hold for the docs to actually work:
    /// <list type="number">
    /// <item>
    /// <c>GET /openapi/v1.json</c> returns the generated OpenAPI document - an anonymous endpoint delivered as
    /// <c>application/json</c> whose body is well-formed JSON carrying the mandatory top-level <c>openapi</c> version
    /// string (3.x, per <c>AddOpenApi</c>'s <c>OpenApiSpecVersion.OpenApi3_1</c>) and a <c>paths</c> object.
    /// </item>
    /// <item>
    /// <c>GET /scalar</c> returns the Scalar API reference UI as an HTML page. Scalar is the interactive client that
    /// renders the document above (it is also what <c>/swagger</c> redirects to), so serving its HTML proves the
    /// reference UI is mounted.
    /// </item>
    /// </list>
    /// Both endpoints are anonymous, so no sign-in is required; requests go through the DI <see cref="HttpClient"/>
    /// resolved from a request scope (its BaseAddress is the test server address).
    /// </summary>
    [TestMethod]
    public async Task OpenApiAndScalar_Should_BeServed()
    {
        await using var server = new AppTestServer();

        await server.Build().Start(TestContext.CancellationToken);

        using var httpClient = server.CreateRawHttpClient();

        // 1) The generated OpenAPI document must be valid JSON describing the API surface.
        using var openApiResponse = await httpClient.GetAsync("openapi/v1.json", TestContext.CancellationToken);

        var openApiBody = await openApiResponse.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, openApiResponse.StatusCode, $"The OpenAPI document endpoint must be mapped. Body: '{openApiBody}'.");
        var openApiContentType = openApiResponse.Content.Headers.ContentType;

        Assert.IsNotNull(openApiContentType);
        Assert.AreEqual("application/json", openApiContentType.MediaType);

        using var openApiJson = JsonDocument.Parse(openApiBody);
        // Every OpenAPI 3.x document has a top-level "openapi" version string and a "paths" object.
        Assert.IsTrue(openApiJson.RootElement.TryGetProperty("openapi", out var openApiVersion), "The OpenAPI document must declare its 'openapi' version.");
        var openApiVersionText = openApiVersion.GetString();

        Assert.IsNotNull(openApiVersionText);
        Assert.StartsWith("3.", openApiVersionText, $"Unexpected OpenAPI version '{openApiVersionText}'.");
        Assert.IsTrue(openApiJson.RootElement.TryGetProperty("paths", out _), "The OpenAPI document must contain a 'paths' section.");

        // 2) The Scalar API reference UI (which renders the document above) must be served as an HTML page.
        using var scalarResponse = await httpClient.GetAsync("scalar", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, scalarResponse.StatusCode, "The Scalar API reference UI must be mapped.");
        var scalarContentType = scalarResponse.Content.Headers.ContentType;

        Assert.IsNotNull(scalarContentType);
        Assert.AreEqual("text/html", scalarContentType.MediaType);

        var scalarBody = await scalarResponse.Content.ReadAsStringAsync(TestContext.CancellationToken);
        // The rendered reference page bootstraps the Scalar client, so its markup references "scalar".
        Assert.IsTrue(scalarBody.Contains("scalar", StringComparison.OrdinalIgnoreCase), "The Scalar UI HTML was not returned.");
    }

    /// <summary>
    /// Every operation in the API reference sits under a tag that says what it is for. A minimal api mapped without
    /// <c>WithTags</c> gets the assembly's name, or the name of the class its handler is in, which groups it nowhere.
    /// </summary>
    [TestMethod]
    public async Task OpenApi_Should_TagEveryOperation()
    {
        await using var server = new AppTestServer();

        await server.Build().Start(TestContext.CancellationToken);

        using var httpClient = server.CreateRawHttpClient();

        using var document = JsonDocument.Parse(await httpClient.GetStringAsync("openapi/v1.json", TestContext.CancellationToken));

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
                                                                                        || tag.EndsWith(".Server.Web", StringComparison.Ordinal)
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
