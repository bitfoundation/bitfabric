using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Server.Shared.Features.ReleaseNotes;

/// <summary>
/// Per bit Boilerplate version, the highest version of each NuGet package its projects restore, direct and transitive, per .NET
/// version: the files in package-caps next to this one, which the package-caps workflow writes when a version is published, by
/// making projects with that version's bit new for net10.0 and net11.0 with every option that brings a package, and restoring
/// them. A file joins the release notes' entry of its version, so bit outdated never moves a project's packages from bit
/// Boilerplate past the versions bit Fabric and the demos ran (bitfabric-internal/specs/home-page.md, "The release notes").
/// </summary>
public static class PackageCapsCatalog
{
    private const string Prefix = "ReleaseNotes/package-caps/";

    /// <summary>Every version with package caps, by the version exactly as bit.json records it.</summary>
    public static IReadOnlyDictionary<string, PackageCapsDto> All { get; } = Read();

    /// <summary>A version's package caps; null for a version without them.</summary>
    public static PackageCapsDto? Find(string version) => All.GetValueOrDefault(version);

    private static Dictionary<string, PackageCapsDto> Read()
    {
        var assembly = typeof(PackageCapsCatalog).Assembly;
        var caps = new Dictionary<string, PackageCapsDto>(StringComparer.Ordinal);

        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var read = JsonSerializer.Deserialize(stream, PackageCapsJsonContext.Default.PackageCapsDto)
                ?? throw new InvalidOperationException($"{name} holds no package caps.");
            var version = name[Prefix.Length..^".json".Length];

            if (string.Equals(read.Version, version, StringComparison.Ordinal) is false)
                throw new InvalidOperationException($"{name} says it is version {read.Version}.");

            caps[version] = read;
        }

        return caps;
    }
}

/// <summary>A package caps file, by its camelCase names.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PackageCapsDto))]
internal partial class PackageCapsJsonContext : JsonSerializerContext;
