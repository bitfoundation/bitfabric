namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>A part of a board's text: a few lines of text, a list, a callout, code or a table. `code` in its text shows as code.</summary>
public abstract record EfCorePart;

/// <summary>A short paragraph, where an idea needs its reasoning in words.</summary>
public sealed record EfCoreText(string Text) : EfCorePart;

/// <summary>A list of short points.</summary>
public sealed record EfCoreList(params string[] Items) : EfCorePart;

/// <summary>What the reader must not miss: a tip, or a warning of what goes wrong.</summary>
public sealed record EfCoreCallout(bool IsWarning, string Title, string Text) : EfCorePart;

/// <summary>A few lines of the project's code.</summary>
public sealed record EfCoreCode(EfCoreExcerpt Excerpt) : EfCorePart;

/// <summary>A table: its headings and rows.</summary>
public sealed record EfCoreTable(string[] Head, string[][] Rows) : EfCorePart;

/// <summary>A visual among the text, where it explains faster than words: one of <see cref="EfCoreVisuals"/>.</summary>
public sealed record EfCoreVisual(string Kind) : EfCorePart;

/// <summary>The visuals the guide's text can hold.</summary>
public static class EfCoreVisuals
{
    /// <summary>Entities and their configurations, gathered by AppDbContext into the database's tables.</summary>
    public const string Context = "context";

    /// <summary>Two people save the same row; the second save fails.</summary>
    public const string Race = "race";

    /// <summary>A model change, its migration, and the start that applies it.</summary>
    public const string Loop = "loop";

    /// <summary>Who applies migrations, wherever the code runs.</summary>
    public const string Places = "places";

    /// <summary>A deployment's steps, and what a failure at each leaves behind.</summary>
    public const string Deploy = "deploy";
}
