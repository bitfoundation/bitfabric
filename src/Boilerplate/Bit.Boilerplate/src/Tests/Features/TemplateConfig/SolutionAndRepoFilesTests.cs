namespace Boilerplate.Tests.Features.TemplateConfig;

/// <summary>
/// Guards the browser-embedded shared appsettings, which no build validates.
/// <para>
/// This runs against the template's own working copy and reports inconclusive in a generated project (which has no
/// <c>.template.config</c> directory).
/// </para>
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class SolutionAndRepoFilesTests
{
    /// <summary>
    /// <c>src/Shared/appsettings*.json</c> is embedded into <c>Boilerplate.Shared.dll</c>
    /// (<c>Boilerplate.Shared.csproj</c>'s <c>EmbeddedResource</c> rule), and browsers download that assembly as part
    /// of the Client.Web WebAssembly payload - so anything in these files is world-readable. The
    /// <c>OTEL_EXPORTER_OTLP_*HEADERS</c> stubs are the standard slot for telemetry auth tokens; a value here would
    /// hand that token to every anonymous visitor. Server-side values belong in the Server.Api / Server.Web
    /// appsettings, which override this shared layer.
    /// </summary>
    [TestMethod]
    public void BrowserEmbeddedSharedAppSettings_Should_CarryNoOtlpAuthHeaders()
    {
        var templateRoot = FindTemplateRoot();

        List<string> filled = [];
        var headerKeysSeen = 0;

        foreach (var file in Directory.EnumerateFiles(Path.Combine(templateRoot, "src", "Shared"), "appsettings*.json"))
        {
            using var settings = JsonDocument.Parse(File.ReadAllText(file),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            foreach (var property in settings.RootElement.EnumerateObject())
            {
                if (property.Name.StartsWith("OTEL_EXPORTER_OTLP", StringComparison.Ordinal) is false ||
                    property.Name.EndsWith("HEADERS", StringComparison.Ordinal) is false)
                    continue;

                headerKeysSeen++;

                if (property.Value.ValueKind is not JsonValueKind.Null)
                    filled.Add($"{Path.GetFileName(file)}: {property.Name} = {property.Value}");
            }
        }

        // Non-vacuity: the base file stubs the OTEL_EXPORTER_OTLP_HEADERS key.
        Assert.IsGreaterThan(0, headerKeysSeen,
            $"Only {headerKeysSeen} OTLP header stubs were found in src/Shared/appsettings*.json - the stubs moved and this test is checking nothing.");

        Assert.IsEmpty(filled,
            "These OTLP auth header values are set in the browser-embedded shared appsettings, which every anonymous " +
            $"visitor downloads. Move them to Server.Api/Server.Web appsettings or environment variables:{Environment.NewLine}{string.Join(Environment.NewLine, filled)}");
    }

    private static string FindTemplateRoot()
    {
        var (templateRoot, template) = LoadTemplateJson();
        template?.Dispose();
        return templateRoot;
    }

    /// <summary>
    /// Finds the template root by walking up from the test binaries. <c>template.json</c> carries <c>//</c> comments,
    /// so it is not strict JSON.
    /// </summary>
    private static (string TemplateRoot, JsonDocument Template) LoadTemplateJson()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && File.Exists(Path.Combine(directory.FullName, ".template.config", "template.json")) is false)
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            Assert.Inconclusive("No .template.config/template.json above the test binaries - this is a generated project, not the template's own tree.");
            return default;
        }

        var template = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory.FullName, ".template.config", "template.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

        return (directory.FullName, template);
    }
}
