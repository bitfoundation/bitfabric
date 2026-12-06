using System.Text.Json;
using System.Runtime.CompilerServices;

namespace Boilerplate.Tests.Internal.Infrastructure;

/// <summary>
/// The template's own source tree, which the <see cref="TestCategories.Template"/> tests read. It is found above the
/// test binaries, or above this file when the build output lives outside the tree (<c>--artifacts-path</c>).
/// </summary>
public static class TemplateTree
{
    private static readonly Lazy<string> root = new(() => Find());

    public static string Root => root.Value;

    /// <summary><c>template.json</c> carries <c>//</c> comments, so it is not strict JSON.</summary>
    public static JsonDocument LoadTemplateJson()
    {
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, ".template.config", "template.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    }

    private static string Find([CallerFilePath] string thisFile = "")
    {
        foreach (var start in (string?[])[AppContext.BaseDirectory, Path.GetDirectoryName(thisFile)])
        {
            for (var directory = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, ".template.config", "template.json")))
                    return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException($"No .template.config/template.json above {AppContext.BaseDirectory} or {thisFile}.");
    }
}
