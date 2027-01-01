using System.Diagnostics;
using System.Text.RegularExpressions;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Bit.Cli.Infrastructure;

public enum StepStatus
{
    Succeeded,
    Warning,
    Failed,
    Skipped
}

public sealed partial class CliConsole(IAnsiConsole output, IAnsiConsole error)
{
    private const int TitleWidth = 34;

    public IAnsiConsole Out { get; } = output;

    public IAnsiConsole Error { get; } = error;

    public bool Unicode => Out.Profile.Capabilities.Unicode;

    /// <summary>Whether bit can ask, and draw over what it wrote: not in a terminal without escape sequences, such as with <c>TERM=dumb</c>.</summary>
    public bool IsInteractive => Out.Profile.Capabilities is { Interactive: true, Ansi: true };

    public int Width => Math.Clamp(Out.Profile.Width, 60, 110);

    public string OkSymbol => Unicode ? "✓" : "+";

    public string FailSymbol => Unicode ? "✗" : "x";

    public string WarnSymbol => "!";

    public string SkipSymbol => "-";

    public string BulletSymbol => Unicode ? "◆" : "*";

    public ConsoleTitle Title { get; set; } = ConsoleTitle.None;

    public AgentIdeas? Ideas { get; set; }

    public static CliConsole Create() => new(Create(Console.Out, Console.IsOutputRedirected), Create(Console.Error, Console.IsErrorRedirected));

    /// <param name="redirected">A file, a pipe or an AI agent takes each line whole: a wrapped one breaks a path or a command in two.</param>
    public static IAnsiConsole Create(TextWriter writer, bool redirected)
    {
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(writer) });

        if (redirected)
        {
            console.Profile.Width = Unwrapped;
        }

        return console;
    }

    private const int Unwrapped = 10_000;

    private int? TextWidth => Out.Profile.Width is Unwrapped ? null : Width;

    public void Line(string markup = "") => Out.MarkupLine(markup);

    public void Text(string text) => Out.WriteLine(text);

    public void UnwrappedLine(string text) => Out.Profile.Out.Writer.WriteLine(text);

    public void Dim(string text) => Out.MarkupLine($"[grey]{Markup.Escape(text)}[/]");

    public void Warn(string text) => Out.MarkupLine($"[yellow]{WarnSymbol}[/] {Markup.Escape(text)}");

    public void StepWarning(string text, string? nextLine = null)
    {
        var grid = new Grid { Width = TextWidth }
            .AddColumn(new GridColumn().NoWrap().PadLeft(2).PadRight(1))
            .AddColumn(new GridColumn().PadLeft(0).PadRight(0));

        grid.AddRow(new Markup($"[yellow]{WarnSymbol}[/]"), new Markup(nextLine is null ? Markup.Escape(text) : $"{Markup.Escape(text)}\n{Markup.Escape(nextLine)}"));
        Out.Write(grid);
    }

    public void StepHint(string text)
    {
        var grid = new Grid { Width = TextWidth }.AddColumn(new GridColumn().PadLeft(6).PadRight(0));

        grid.AddRow(new Text(text));
        Out.Write(grid);
    }

    public void Fail(string text) => Error.MarkupLine($"[red]{FailSymbol}[/] {Markup.Escape(text)}");

    public void Fail(string text, string? attempt)
    {
        Fail(text);

        if (attempt is not null)
        {
            WriteUnwrapped(Error, "  ", attempt);
        }
    }

    /// <summary>Commands to copy, one a line and never wrapped.</summary>
    public void Commands(string commands) => WriteUnwrapped(Out, "    ", commands);

    public void StepAttempt(string attempt) => WriteUnwrapped(Out, "      ", attempt);

    private static void WriteUnwrapped(IAnsiConsole console, string indent, string text)
    {
        foreach (var line in text.Split('\n'))
        {
            console.Profile.Out.Writer.WriteLine(indent + line);
        }
    }

    public void Step(StepStatus status, string title, string? detail = null, TimeSpan? duration = null)
    {
        var (symbol, color) = status switch
        {
            StepStatus.Succeeded => (OkSymbol, "green"),
            StepStatus.Warning => (WarnSymbol, "yellow"),
            StepStatus.Failed => (FailSymbol, "red"),
            _ => (SkipSymbol, "grey")
        };

        var durationText = duration is { } d ? FormatDuration(d) : "";
        var titlePart = title.Length < TitleWidth ? title.PadRight(TitleWidth) : $"{title}: ";
        var onItsOwnLine = detail?.Length > Width - 4 - titlePart.Length - durationText.Length - 2;
        var line = onItsOwnLine || string.IsNullOrEmpty(detail) ? title : titlePart + detail;
        var spaces = new string(' ', Math.Max(1, Width - 4 - line.Length - durationText.Length));
        var lineMarkup = status is StepStatus.Skipped ? $"[grey]{Markup.Escape(line)}[/]" : Markup.Escape(line);

        Out.MarkupLine($"  [{color}]{symbol}[/] {lineMarkup}[grey]{spaces}{durationText}[/]");

        if (onItsOwnLine && status is StepStatus.Succeeded)
        {
            // A path or a password to copy, so never wrapped
            StepAttempt(detail!);
        }
        else if (onItsOwnLine)
        {
            StepHint(detail!);
        }
    }

    public async Task<T> RunWithStatusAsync<T>(string title, Func<Action<string>, Task<T>> work)
    {
        if (IsInteractive is false)
            return await work(_ => { });

        T result = default!;
        Title.Working(title);

        try
        {
            if (Ideas is { } ideas && Unicode && Out.Profile.Width >= 64 && Out.Profile.Height >= 20)
                return await RunWithIdeasAsync(title, work, ideas);

            await Out.Status()
                .Spinner(Unicode ? Spinner.Known.Dots : Spinner.Known.Line)
                .SpinnerStyle(new Style(Color.Blue))
                .StartAsync(Markup.Escape(title), async context =>
                {
                    result = await work(line => context.Status(StatusMarkup(title, line)));
                });
        }
        finally
        {
            Title.Idle();
        }

        return result;
    }

    private async Task<T> RunWithIdeasAsync<T>(string title, Func<Action<string>, Task<T>> work, AgentIdeas ideas)
    {
        var spinner = Spinner.Known.Dots;
        var status = Markup.Escape(title);
        var clock = Stopwatch.StartNew();
        var last = TimeSpan.Zero;
        T result = default!;

        IRenderable View()
        {
            var now = clock.Elapsed;
            var frame = spinner.Frames[(int)(now / spinner.Interval) % spinner.Frames.Count];
            ideas.Advance(now - last);
            last = now;
            return new Rows(new Markup($"[blue]{frame}[/] {status}"), new Text(""), ideas.Render(Width, frame));
        }

        await Out.Live(View()).AutoClear(true).Overflow(VerticalOverflow.Ellipsis).StartAsync(async context =>
        {
            var task = work(line => status = StatusMarkup(title, line));

            while (task.IsCompleted is false)
            {
                context.UpdateTarget(View());
                await Task.WhenAny(task, Task.Delay(40));
            }

            result = await task;
        });

        return result;
    }

    private string StatusMarkup(string title, string line)
    {
        var text = Truncate(PlainText(line).Trim(), Math.Max(10, Width - title.Length - 10));
        return $"{Markup.Escape(title)} [grey]{Markup.Escape(text)}[/]";
    }

    public static string FormatDuration(TimeSpan duration)
    {
        return duration.TotalSeconds < 60
            ? $"{duration.TotalSeconds:0.0}s"
            : $"{(int)duration.TotalMinutes}m {duration.Seconds:00}s";
    }

    public static string Truncate(string text, int length)
    {
        if (length <= 0)
            return "";

        return text.Length <= length ? text : length <= 3 ? text[..length] : text[..(length - 3)] + "...";
    }

    public static string PlainText(string text)
    {
        return new([.. AnsiSequenceRegex().Replace(text, "").Select(c => char.IsControl(c) ? ' ' : c)]);
    }

    [GeneratedRegex(@"\x1B(?:\[[0-?]*[ -/]*[@-~]|\][^\x07\x1B]*(?:\x07|\x1B\\)?|[@-Z\\-_])")]
    private static partial Regex AnsiSequenceRegex();
}
