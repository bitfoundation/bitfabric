using System.Text.Json.Nodes;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Server.Api.Features.DocsMcp;

/// <summary>
/// Tells an agent whether the version a project is on is the newest, and what each newer version brings, from the release
/// notes bitfabric.co's api and pages read (See <see cref="ReleaseNotesCatalog"/>): one version line for bit Boilerplate, bit
/// CLI and every bit library, so one tool (bitfabric-internal/specs/home-page.md, "The release notes"). ai-dlc tells the user
/// those highlights in their own language when the project is behind.
/// </summary>
public partial class DocsMcpReleasesTool
{
    public const string ToolName = "GetBitFabricReleases";

    private const string ToolTitle = "Check for a newer bit platform version";

    public static readonly Tool Definition = new()
    {
        Name = ToolName,
        Title = ToolTitle,
        Description = """
            Tells whether a bit platform version is the newest and, when it is not, what each newer version with release notes
            brings, newest first. bit Boilerplate, bit CLI, bit BlazorUI and every other bit library ship together under one
            version number, so one answer covers all of them, and a stable version, such as 11.0.0, comes after every prerelease of it, such
            as 11.0.0-pre-26. Pass the version a project is on as its bit.json records it. Each version comes with its
            page on bitfabric.co, its highlights as Markdown and its full release notes on GitHub, or with its page alone when
            a newer stable version repeats them. Without a version, it lists every version with release notes and gives the newest one's
            highlights. The highlights are in English, or in Persian with language fa; tell them to the user in the user's own
            language.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["version"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The version to check, as bit.json records it, such as 11.0.0-pre-26 or 11.0.0. Leave it out for the list of versions."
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
            Title = ToolTitle,
            ReadOnlyHint = true,
            DestructiveHint = false,
            IdempotentHint = true,
            OpenWorldHint = false
        }
    };

    /// <param name="request">The call, with the version and the language, both optional.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    public ValueTask<CallToolResult> Call(CallToolRequestParams request, CancellationToken cancellationToken)
        => ValueTask.FromResult(Answer(DocsMcpToolResults.Argument(request, "version"), ReleaseNotesCatalog.LanguageOf(DocsMcpToolResults.Argument(request, "language"))));

    private static CallToolResult Answer(string? version, string language)
    {
        var newest = ReleaseNotesCatalog.Newest;

        if (version is null)
        {
            var list = new StringBuilder("The versions with release notes, newest first:\n");

            foreach (var notes in ReleaseNotesCatalog.All)
            {
                list.Append($"- {Name(notes)}, released {Day(notes)}: {ReleaseNotesCatalog.PageUrlOf(notes, language)}\n");
            }

            return DocsMcpToolResults.Succeeded($"{list}\n{Highlights(newest, language)}");
        }

        if (ReleaseNotesCatalog.VersionComparer.Normalize(version) is not { } current)
            return DocsMcpToolResults.Failed($"{version} is not a bit platform version. Pass it as bit.json records it, such as 11.0.0-pre-26 or 11.0.0.");

        var newer = ReleaseNotesCatalog.All.Where(notes => ReleaseNotesCatalog.VersionComparer.Instance.Compare(notes.Version, current) > 0).ToArray();

        if (newer.Length is 0)
        {
            var upToDate = $"{version} is up to date: the newest version is {Name(newest)}, released {Day(newest)}.";

            return DocsMcpToolResults.Succeeded(ReleaseNotesCatalog.Find(current) is { } own ? $"{upToDate}\n\n{Highlights(own, language)}" : upToDate);
        }

        var text = new StringBuilder($"{version} is behind: {newer.Length} newer version{(newer.Length is 1 ? "" : "s")} with release notes, the newest being {Name(newest)}, released {Day(newest)}. Newest first, with what each brings:");

        foreach (var notes in newer)
        {
            // The newest stable version's notes say again what the prereleases before it brought.
            var isRepeated = notes.IsPrerelease && ReleaseNotesCatalog.VersionComparer.Instance.Compare(notes.Version, ReleaseNotesCatalog.Latest.Version) < 0;

            text.Append("\n\n").Append(isRepeated ? Heading(notes, language) : Highlights(notes, language));
        }

        return DocsMcpToolResults.Succeeded(text.ToString());
    }

    private static string Heading(VersionNotes notes, string language) => $"# {Name(notes)}, released {Day(notes)}: {ReleaseNotesCatalog.PageUrlOf(notes, language)}";

    private static string Highlights(VersionNotes notes, string language)
        => $"{Heading(notes, language)}\nFull release notes: https://github.com/bitfoundation/bitfabric/releases/tag/v-{notes.Version}\n\n{ReleaseNotesCatalog.Markdown(notes, language)}";

    private static string Name(VersionNotes notes) => notes.IsPrerelease ? $"{notes.Version} (a prerelease)" : notes.Version;

    private static string Day(VersionNotes notes) => notes.ReleasedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
