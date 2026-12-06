namespace Boilerplate.Tests.Features.Configuration;

/// <summary>
/// The values that only work on a developer's machine - the local containers' passwords, the shared ethereal.email
/// mailbox, the sample key pairs - live in appsettings.Development.json, which only Development loads. Every other
/// settings file is read by a deployed server too, so one of them that holds a credential runs a deployment on it, or
/// sends it to every visitor when the file is a client's.
/// <para>
/// <c>src/Shared/appsettings*.json</c> are embedded in the Shared assembly, which every visitor's browser downloads with
/// the WebAssembly app, in Development too: a telemetry token in their OTLP header stubs is public.
/// </para>
/// </summary>
[TestClass]
public class SettingsFilesHoldNoSecretsTests
{
    private static readonly Regex secretName = new("(Password|Secret|SecretKey|PrivateKey|ApiKey|Token)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] connectionStringCredentials = ["Password=", "Pwd=", "SecretKey=", "AccountKey=", "SharedAccessKey="];

    [TestMethod, TestCategory("FastTest")]
    public void SettingsFilesHoldNoSecrets()
    {
        var src = FindSrcDirectory();

        var files = Directory.EnumerateFiles(src, "appsettings*.json", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file).Equals("appsettings.Development.json", StringComparison.OrdinalIgnoreCase) is false)
            .Where(file => Path.GetRelativePath(src, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj" or "node_modules" or "wwwroot") is false)
            .ToList();

        Assert.Contains("appsettings.json", files.Select(file => Path.GetFileName(file)).ToList(), $"No appsettings.json was found under {src}, so this test is checking nothing.");

        List<string> found = [];

        foreach (var file in files)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            Visit(document.RootElement, "", inConnectionStrings: false, $"{Path.GetRelativePath(src, file)}: ", found);
        }

        Assert.IsEmpty(found, "These settings files are read outside Development, so move these values to appsettings.Development.json " +
            $"and let each deployment set its own:{Environment.NewLine}{string.Join(Environment.NewLine, found)}");

        List<string> filledHeaders = [];
        var headerStubs = 0;

        foreach (var file in Directory.EnumerateFiles(Path.Combine(src, "Shared"), "appsettings*.json"))
        {
            using var settings = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            foreach (var property in settings.RootElement.EnumerateObject().Where(property => property.Name.StartsWith("OTEL_EXPORTER_OTLP", StringComparison.Ordinal) && property.Name.EndsWith("HEADERS", StringComparison.Ordinal)))
            {
                headerStubs++;

                if (property.Value.ValueKind is not JsonValueKind.Null)
                    filledHeaders.Add($"{Path.GetFileName(file)}: {property.Name}");
            }
        }

        Assert.IsGreaterThan(0, headerStubs, "The OTLP header stubs moved out of src/Shared/appsettings*.json, so the check below proves nothing.");
        Assert.IsEmpty(filledHeaders, "Every visitor downloads these OTLP auth headers with the browser app. Move them to Server.Api's or Server.Web's " +
            $"appsettings, or to environment variables:{Environment.NewLine}{string.Join(Environment.NewLine, filledHeaders)}");
    }

    private static void Visit(JsonElement element, string path, bool inConnectionStrings, string file, List<string> found)
    {
        if (element.ValueKind is not JsonValueKind.Object)
            return;

        foreach (var property in element.EnumerateObject())
        {
            var name = property.Name;

            if (name.EndsWith("Comment", StringComparison.OrdinalIgnoreCase) || name.Contains("Sample", StringComparison.OrdinalIgnoreCase))
                continue;

            var propertyPath = path.Length is 0 ? name : $"{path}:{name}";

            if (property.Value.ValueKind is JsonValueKind.Object)
            {
                Visit(property.Value, propertyPath, inConnectionStrings || name is "ConnectionStrings", file, found);
                continue;
            }

            if (property.Value.ValueKind is not JsonValueKind.String || string.IsNullOrWhiteSpace(property.Value.GetString()))
                continue;

            var value = property.Value.GetString()!;

            if (secretName.IsMatch(name) || inConnectionStrings && connectionStringCredentials.Any(credential => value.Contains(credential, StringComparison.OrdinalIgnoreCase)))
            {
                found.Add($"{file}{propertyPath}");
            }
        }
    }

    private static string FindSrcDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Shared", "appsettings.json")) && Directory.Exists(Path.Combine(directory.FullName, "Server")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException($"No src directory was found above {AppContext.BaseDirectory}.");
    }
}
