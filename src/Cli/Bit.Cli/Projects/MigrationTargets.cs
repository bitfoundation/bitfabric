using System.Text.RegularExpressions;

namespace Bit.Cli.Projects;

public sealed record MigrationTarget(string Context, bool ContextFound, string ProjectFile, string StartupDirectory, string MigrationsFolder)
{
    public string ProjectDirectory => Path.GetDirectoryName(ProjectFile)!;

    public bool StartsItself => string.Equals(Path.TrimEndingDirectorySeparator(ProjectDirectory), Path.TrimEndingDirectorySeparator(StartupDirectory), StringComparison.OrdinalIgnoreCase);
}

public sealed record MigrationLookup(MigrationTarget? Target, string Code = "", string Problem = "");

public sealed partial class MigrationTargets(ProjectContext project, Func<string> tool)
{
    private const string Context = "AppDbContext";

    private static readonly string[] skippedFolders = ["bin", "obj", "node_modules"];

    private MigrationLookup? found;

    private List<string>? files;

    private Dictionary<string, (bool IsWeb, IReadOnlyList<string> References)>? projects;

    public MigrationLookup Find() => found ??= Resolve();

    private MigrationLookup Resolve()
    {
        var usual = project.ServerApiDirectory;
        var file = ContextFile(usual);

        if (file is null)
        {
            if (Directory.Exists(usual))
                return new(Target(contextFound: false, project.ServerApiProject, usual, Path.Combine(usual, "Infrastructure", "Data")));

            return new(null, "server-api-missing", $"{project.Name} has no {project.Relative(usual)} folder and none of its .cs files declares the {Context} class, so bit doesn't know which project has the database's migrations. Pass that project's .csproj with --server-api. "
                + $"EF Core's tools can do it by hand, from the project's folder: dotnet dnx {tool()} -- migrations add <name> --context <your DbContext> --project <the .csproj that has it> --startup-project <the app's .csproj>");
        }

        if (OwningProject(file) is not { } projectFile)
            return new(null, "context-project-missing", $"{Relative(file)} declares {Context}, but none of the folders above it has a .csproj, so EF Core's tools have no project to add its migrations to.");

        if (Startup(projectFile, usual) is not { } startup)
            return new(null, "startup-project-missing", $"{Context} is in {Relative(projectFile)}, but no ASP.NET Core project (Microsoft.NET.Sdk.Web) is it or references it, so EF Core's tools have no app to start it with. "
                + $"Reference it from the app that registers {Context}, or run EF Core's tools by hand with that app, from the project's folder: dotnet dnx {tool()} -- migrations add <name> --context {Context} --project {Relative(projectFile).Replace('\\', '/')} --startup-project <the app's .csproj>");

        return new(Target(contextFound: true, projectFile, startup, Path.GetDirectoryName(file)!));
    }

    private MigrationTarget Target(bool contextFound, string projectFile, string startup, string contextFolder)
    {
        var projectDirectory = Path.GetDirectoryName(projectFile)!;
        var snapshot = ProjectFiles(projectDirectory).FirstOrDefault(f => Path.GetFileName(f).Equals($"{Context}ModelSnapshot.cs", StringComparison.OrdinalIgnoreCase));
        var relative = ProjectRelative(projectDirectory, contextFolder);

        return new MigrationTarget(
            Context,
            contextFound,
            projectFile,
            startup,
            snapshot is null ? Join(relative, "Migrations") : ProjectRelative(projectDirectory, Path.GetDirectoryName(snapshot)!));
    }

    private string? ContextFile(string usual)
    {
        var conventional = Path.Combine(usual, "Infrastructure", "Data", $"{Context}.cs");

        if (File.Exists(conventional))
            return conventional;

        var declaration = new Regex($@"\bclass\s+{Regex.Escape(Context)}\b", RegexOptions.CultureInvariant);
        var sources = Files().Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToList();
        var named = sources.Where(f => Path.GetFileName(f).Equals($"{Context}.cs", StringComparison.OrdinalIgnoreCase)).ToList();

        return named.FirstOrDefault(f => declaration.IsMatch(ReadText(f)))
            ?? sources.Except(named).FirstOrDefault(f => declaration.IsMatch(ReadText(f)))
            ?? named.FirstOrDefault();
    }

    private string? OwningProject(string file)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(project.Directory));

        for (var folder = Path.GetDirectoryName(file); folder is not null && folder.Length >= root.Length; folder = Path.GetDirectoryName(folder))
        {
            try
            {
                if (Directory.EnumerateFiles(folder, "*.csproj").Order(StringComparer.Ordinal).FirstOrDefault() is { } csproj)
                    return csproj;
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }

        return null;
    }

    private string? Startup(string projectFile, string usual)
    {
        var graph = Projects();
        var target = Path.GetFullPath(projectFile);

        var candidates = graph
            .Where(p => p.Value.IsWeb && (string.Equals(p.Key, target, StringComparison.OrdinalIgnoreCase) || References(p.Key, target, graph)))
            .Select(p => Path.GetDirectoryName(p.Key)!)
            .Order(StringComparer.Ordinal)
            .ToList();

        return candidates.FirstOrDefault(c => string.Equals(c, Path.GetFullPath(usual), StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault(c => string.Equals(c, Path.GetDirectoryName(target), StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault();
    }

    private static bool References(string from, string target, Dictionary<string, (bool IsWeb, IReadOnlyList<string> References)> graph)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { from };
        var pending = new Queue<string>([from]);

        while (pending.Count > 0)
        {
            if (graph.TryGetValue(pending.Dequeue(), out var node) is false)
                continue;

            foreach (var reference in node.References)
            {
                if (string.Equals(reference, target, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (seen.Add(reference))
                {
                    pending.Enqueue(reference);
                }
            }
        }

        return false;
    }

    private Dictionary<string, (bool IsWeb, IReadOnlyList<string> References)> Projects()
    {
        if (projects is not null)
            return projects;

        projects = new(StringComparer.OrdinalIgnoreCase);

        foreach (var csproj in Files().Where(f => f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
        {
            var path = Path.GetFullPath(csproj);
            var text = ReadText(path);
            var references = ProjectReferenceRegex().Matches(text)
                .Select(m => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, m.Groups["path"].Value.Replace('\\', Path.DirectorySeparatorChar))))
                .ToList();

            projects.TryAdd(path, (WebSdkRegex().IsMatch(text), references));
        }

        return projects;
    }

    private IEnumerable<string> ProjectFiles(string projectDirectory)
    {
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectDirectory)) + Path.DirectorySeparatorChar;
        return Files().Where(f => Path.GetFullPath(f).StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private List<string> Files()
    {
        if (files is not null)
            return files;

        files = [];
        var pending = new Stack<string>([project.Directory]);

        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            string[] inside, children;

            try
            {
                inside = Directory.GetFiles(folder);
                children = Directory.GetDirectories(folder);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            files.AddRange(inside.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)));

            foreach (var child in children.Where(c => Path.GetFileName(c) is var name && name.StartsWith('.') is false && skippedFolders.Contains(name, StringComparer.OrdinalIgnoreCase) is false && ProjectContext.IsWorkingTree(c) is false))
            {
                pending.Push(child);
            }
        }

        files.Sort(StringComparer.Ordinal);
        return files;
    }

    private string Relative(string path) => Path.GetRelativePath(project.Directory, path);

    private static string ProjectRelative(string projectDirectory, string folder)
    {
        var relative = Path.GetRelativePath(projectDirectory, folder).Replace('\\', '/');
        return relative == "." ? "" : relative;
    }

    private static string Join(string folder, string name) => folder.Length == 0 ? name : $"{folder}/{name}";

    private static string ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    [GeneratedRegex(@"<ProjectReference\b[^>]*\bInclude\s*=\s*""(?<path>[^""]+\.csproj)""", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectReferenceRegex();

    [GeneratedRegex(@"\bSdk\s*=\s*""Microsoft\.NET\.Sdk\.Web(/[^""]*)?""", RegexOptions.CultureInvariant)]
    private static partial Regex WebSdkRegex();
}
