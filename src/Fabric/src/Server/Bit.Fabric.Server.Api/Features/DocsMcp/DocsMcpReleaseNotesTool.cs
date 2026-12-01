using System.Text.Json.Nodes;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Server.Api.Features.DocsMcp;

/// <summary>
/// bit Fabric's release notes for a project's AI agent, from the same <see cref="ReleaseNotesCatalog"/> as the release notes api
/// and the site's pages: the versions, newest first, and a version's highlights in plain words, which ai-dlc tells the user
/// about in their own language when the project is behind (bitfabric-internal/specs/home-page.md, "The release notes").
/// </summary>
public static class DocsMcpReleaseNotesTool
{
    public const string ToolName = "GetBitFabricReleaseNotes";

    public static readonly Tool Definition = new()
    {
        Name = ToolName,
        Title = "Read what's new in bit Fabric",
        Description = """
            Lists bit Fabric's versions that have release notes, newest first, and returns a version's highlights: what it
            brings the people building the app, in plain words, grouped, as Markdown, with the address of its page on
            bitfabric.co. A version is one of bit Boilerplate and bit CLI, as a project's bit.json records it, and a stable
            version, such as 11.0.0, comes after every prerelease of it, such as 11.0.0-pre-26. Leave version out for the list
            and the newest version's highlights. The highlights are in English, or in Persian with language fa; tell them to
            the user in the user's own language.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["version"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The version whose highlights to return, as bit.json records it, such as 11.0.0 or 11.0.0-pre-26. Leave it out for the list of versions and the newest one's highlights."
                },
                ["language"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "en (the default) or fa, for Persian."
                }
            }
        }),
        Annotations = new()
        {
            ReadOnlyHint = true,
            DestructiveHint = false,
            IdempotentHint = true,
            OpenWorldHint = false
        }
    };

    /// <param name="request">The call, with the version and the language, both optional.</param>
    public static CallToolResult Call(CallToolRequestParams request)
    {
        var language = ReleaseNotesCatalog.LanguageOf(DocsMcpToolResults.Argument(request, "language"));

        if (DocsMcpToolResults.Argument(request, "version") is not { } version)
        {
            var list = new StringBuilder("bit Fabric's versions with release notes, newest first:\n");

            foreach (var notes in ReleaseNotesCatalog.All)
            {
                list.Append($"- {Name(notes)}, released {Day(notes)}: {ReleaseNotesCatalog.PageUrlOf(notes, language)}\n");
            }

            return DocsMcpToolResults.Succeeded($"{list}\n{Highlights(ReleaseNotesCatalog.Newest, language)}");
        }

        if (ReleaseNotesCatalog.Find(ReleaseNotesCatalog.VersionComparer.Normalize(version) ?? version) is not { } found)
        {
            return DocsMcpToolResults.Failed($"{version} has no release notes. The versions that have them: {string.Join(", ", ReleaseNotesCatalog.All.Select(notes => notes.Version))}. Pass one of them as bit.json records it, or leave version out for the newest.");
        }

        return DocsMcpToolResults.Succeeded(Highlights(found, language));
    }

    private static string Highlights(VersionNotes notes, string language)
        => $"# bit Fabric {Name(notes)}, released {Day(notes)}, {ReleaseNotesCatalog.PageUrlOf(notes, language)}\n\n{ReleaseNotesCatalog.Markdown(notes, language)}";

    private static string Name(VersionNotes notes) => notes.IsPrerelease ? $"{notes.Version} (a prerelease)" : notes.Version;

    private static string Day(VersionNotes notes) => notes.ReleasedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
