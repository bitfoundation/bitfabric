namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// Where the reader is on each guide board and what they answered there, saved so a reload shows every guide as they left
/// it. Each guide is kept apart under its board's id: its stop as "guide=stop", an answer as "guide/check=option".
/// </summary>
[BlexStore(Name = "guide-boards", Persist = true)]
public partial class GuideStore
{
    [BlexState] private string[] _stops = [];

    [BlexState] private string[] _answers = [];

    [BlexAction] private void OnGoToStop(string guide, int stop) => Stops = [.. Stops.Where(entry => entry.StartsWith($"{guide}=", StringComparison.Ordinal) is false), $"{guide}={stop}"];

    [BlexAction] private void OnAnswer(string guide, string check, string option) => Answers = [.. Answers.Where(entry => entry.StartsWith($"{guide}/{check}=", StringComparison.Ordinal) is false), $"{guide}/{check}={option}"];

    [BlexAction] private void OnStartOver(string guide) => Answers = [.. Answers.Where(entry => entry.StartsWith($"{guide}/", StringComparison.Ordinal) is false)];

    /// <summary>The stop a guide shows, from 0.</summary>
    public int StopOf(string guide) => int.TryParse(Stops.FirstOrDefault(entry => entry.StartsWith($"{guide}=", StringComparison.Ordinal))?[(guide.Length + 1)..], out var stop) ? stop : 0;

    /// <summary>The option the reader picked for a check of a guide, if any.</summary>
    public string? AnswerOf(string guide, string check) => Answers.FirstOrDefault(entry => entry.StartsWith($"{guide}/{check}=", StringComparison.Ordinal))?[(guide.Length + check.Length + 2)..];
}
