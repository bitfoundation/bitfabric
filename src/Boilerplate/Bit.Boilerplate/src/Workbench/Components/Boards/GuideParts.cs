namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A stop of a guide board's tour (GuideTour): its short label on the rail, its icon, its title, the line that sums it up,
/// everything there is to know on it, and a check. Its key and its check's id are unique within the guide.
/// </summary>
public sealed record GuideStop(string Key, string RailLabel, string IconName, string Title, string Summary, GuidePart[] Parts, GuideCheck Check);

/// <summary>
/// A question that asks what the reader would do, and its options: each wrong one is a real misconception, and says why when
/// picked.
/// </summary>
public sealed record GuideCheck(string Id, string Question, GuideOption[] Options);

/// <summary>An answer to a check: its text, short or code, whether it is right, and why, in a line.</summary>
public sealed record GuideOption(string Id, string Text, bool IsRight, string Why, bool IsCode = false);

/// <summary>A line of the recap that closes a guide board, the guide on one screen.</summary>
public sealed record GuideRecap(string IconName, string Text);

/// <summary>A few lines of the project's code, the file they come from and the lines that matter, from 1.</summary>
public sealed record GuideExcerpt(string File, string Code, int[] Highlight);

/// <summary>A part of a stop's text: a few lines of text, a list, a callout, code, a table or a visual. `code` and [a link](https://...) in its text show as code and as a link.</summary>
public abstract record GuidePart;

/// <summary>A short paragraph, where an idea needs its reasoning in words.</summary>
public sealed record GuideText(string Text) : GuidePart;

/// <summary>A list of short points.</summary>
public sealed record GuideList(params string[] Items) : GuidePart;

/// <summary>What the reader must not miss: a tip, or a warning of what goes wrong.</summary>
public sealed record GuideCallout(bool IsWarning, string Title, string Text) : GuidePart;

/// <summary>A few lines of the project's code.</summary>
public sealed record GuideCode(GuideExcerpt Excerpt) : GuidePart;

/// <summary>A table: its headings and rows.</summary>
public sealed record GuideTable(string[] Head, string[][] Rows) : GuidePart;

/// <summary>A visual of the guide's own among the text, drawn by the guide's Visual template (GuideTour.Visual) from its kind.</summary>
public sealed record GuideVisual(string Kind) : GuidePart;
