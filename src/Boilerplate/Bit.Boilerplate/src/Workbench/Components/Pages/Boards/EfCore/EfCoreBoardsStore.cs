namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>
/// Where the reader is on the Entity Framework Core guide board and what they answered, saved so a reload shows the board
/// as they left it. An answer is kept as "question=option", one per question.
/// </summary>
[BlexStore(Name = "efcore-guide-board", Persist = true)]
public partial class EfCoreBoardsStore
{
    // The stop it shows, from 0.
    [BlexState] private int _tourStop;

    [BlexState] private string[] _answers = [];

    [BlexAction] private void OnGoToStop(int stop) => TourStop = stop;

    [BlexAction] private void OnAnswer(string question, string option) => Answers = [.. Answers.Where(answer => answer.StartsWith($"{question}=", StringComparison.Ordinal) is false), $"{question}={option}"];

    [BlexAction] private void OnStartOver() => Answers = [];

    /// <summary>The option the reader picked for a question, if any.</summary>
    public string? AnswerOf(string question) => Answers.FirstOrDefault(answer => answer.StartsWith($"{question}=", StringComparison.Ordinal))?[(question.Length + 1)..];
}
