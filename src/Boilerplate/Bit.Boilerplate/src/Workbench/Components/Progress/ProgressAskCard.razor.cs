using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Workbench.Components.Progress;

/// <summary>
/// A question an agent asks on its task, answered here: in words, by picking one or several of its options, or with a yes or
/// no. Every kind takes a few words too, typed or dictated, which the agent gets with the answer, and a choice can be answered
/// in them alone. The option the agent recommends is marked as such. The answer the agent suggests shows faded in the empty
/// field, and Tab or its button takes it. A secret is
/// pasted in a masked field, of several lines as a key can have, and goes only where the question says, which the card tells; the agent learns only that it is there.
/// </summary>
public partial class ProgressAskCard
{
    // Never in the draft store: what is pasted here stays in this field and in nothing the browser saves.
    private string? secret;
    private bool isSending;
    private BitChoiceGroupItem<string>[] choiceItems = [];

    [AutoInject] private WorkbenchDraftStore draftStore = default!;

    [Parameter, EditorRequired] public WorkbenchProgressAsk Ask { get; set; } = default!;

    /// <summary>The task that asks, which an answer being written is kept under with the question's id.</summary>
    [Parameter, EditorRequired] public string TaskId { get; set; } = default!;

    [Parameter] public bool CanAnswer { get; set; }

    /// <summary>The agent that asks, named where the card tells where a secret goes.</summary>
    [Parameter] public string? Agent { get; set; }

    /// <summary>Whether a secret can be pasted here: only on the computer the Workbench runs on.</summary>
    [Parameter] public bool CanStoreSecret { get; set; }

    /// <summary>The way the question's task reads, which its question and detail read in (see WorkbenchTextDirection).</summary>
    [Parameter] public string TaskDirection { get; set; } = WorkbenchTextDirection.LeftToRight;

    /// <summary>Sends the answer: the options picked and the text; true once it reached the task.</summary>
    [Parameter] public Func<WorkbenchProgressAsk, IReadOnlyList<string>, string?, Task<bool>>? OnAnswer { get; set; }

    /// <summary>Stores the secret pasted where the question says; true once it is there.</summary>
    [Parameter] public Func<WorkbenchProgressAsk, string, Task<bool>>? OnSecret { get; set; }

    private string DraftKey => WorkbenchDraft.Answer(TaskId, Ask.Id);

    private string? Text => draftStore.TextOf(DraftKey);

    /// <summary>The options picked so far, in the options' order, which is how the agent reads them back.</summary>
    private string[] Picked => draftStore.Find(DraftKey) is { } draft ? [.. Ask.Options.Where(draft.Picked.Contains)] : [];

    private string HeadingId => $"ask-{Ask.Id}";

    private string KindIcon => Ask.Kind switch
    {
        WorkbenchProgressAskKind.Choice => BitIconName.CheckList,
        WorkbenchProgressAskKind.Choices => BitIconName.CheckListCheck,
        WorkbenchProgressAskKind.Confirm => BitIconName.StatusCircleQuestionMark,
        WorkbenchProgressAskKind.Secret => BitIconName.Lock,
        _ => BitIconName.Message
    };

    /// <summary>Where the secret goes, so the user knows before pasting it.</summary>
    private string Where => Ask.Secret switch
    {
        { To: WorkbenchProgressSecretTo.GitHub, Environment: { } environment } github => Localizer[nameof(WorkbenchStrings.ProgressSecretToGitHubEnvironment), github.Name ?? string.Empty, environment, Agent ?? string.Empty],
        { To: WorkbenchProgressSecretTo.GitHub } github => Localizer[nameof(WorkbenchStrings.ProgressSecretToGitHub), github.Name ?? string.Empty, Agent ?? string.Empty],
        { To: WorkbenchProgressSecretTo.UserSecrets } userSecret => Localizer[nameof(WorkbenchStrings.ProgressSecretToUserSecrets), userSecret.Name ?? string.Empty, userSecret.Project ?? string.Empty, Agent ?? string.Empty],
        _ => Localizer[nameof(WorkbenchStrings.ProgressSecretToFile), Agent ?? string.Empty]
    };

    private bool CanStore => isSending is false && string.IsNullOrWhiteSpace(secret) is false;

    private string RecommendedText => Localizer[nameof(WorkbenchStrings.ProgressRecommended)];

    /// <summary>Whether the option is the one the agent recommends, which the card marks next to it.</summary>
    private bool IsRecommended(string? option) => option is not null && option == Ask.Recommended;

    /// <summary>Whether the agent suggests an answer, which then gets a field of two lines so it reads whole on a phone.</summary>
    private bool HasSuggestion => string.IsNullOrWhiteSpace(Ask.Suggestion) is false;

    /// <summary>The answer the agent suggests, while the field is empty; workbench.js puts it in the field on Tab.</summary>
    private string? ShownSuggestion => string.IsNullOrEmpty(Text) && HasSuggestion ? Ask.Suggestion : null;

    private string Placeholder => ShownSuggestion ?? (Ask.Kind is WorkbenchProgressAskKind.Text
        ? Ask.Placeholder ?? Localizer[nameof(WorkbenchStrings.ProgressAnswerPlaceholder)]
        : Localizer[nameof(WorkbenchStrings.ProgressNotePlaceholder)]);

    private bool CanSend => isSending is false && (string.IsNullOrWhiteSpace(Text) is false || Ask.Kind is not WorkbenchProgressAskKind.Text && Picked.Length > 0);

    protected override void OnParametersSet()
    {
        choiceItems = [.. Ask.Options.Select(option => new BitChoiceGroupItem<string> { Text = option, Value = option })];
    }

    private void Write(string? text) => draftStore.Write(DraftKey, text);

    private void Pick(string? option) => draftStore.Pick(DraftKey, option is null ? [] : [option]);

    private void Toggle(string option, bool on) => draftStore.Pick(DraftKey, on ? [.. Picked, option] : [.. Picked.Where(other => other != option)]);

    private void TakeSuggestion() => Write(Ask.Suggestion);

    private async Task SendOnCtrlEnter(KeyboardEventArgs e)
    {
        if (e.Key is "Enter" && (e.CtrlKey || e.MetaKey) && Ask.Kind is not WorkbenchProgressAskKind.Confirm && CanSend)
        {
            await Send(Picked);
        }
    }

    private async Task Send(IReadOnlyList<string> choices)
    {
        if (OnAnswer is null || isSending)
            return;

        isSending = true;

        try
        {
            if (await OnAnswer(Ask, Ask.Kind is WorkbenchProgressAskKind.Text ? [] : choices, string.IsNullOrWhiteSpace(Text) ? null : Text.Trim()))
            {
                draftStore.Forget(DraftKey);
            }
        }
        finally
        {
            isSending = false;
        }
    }

    private Task StoreOnCtrlEnter(KeyboardEventArgs e) => e.Key is "Enter" && (e.CtrlKey || e.MetaKey) ? Store() : Task.CompletedTask;

    /// <summary>
    /// Hands the secret on and forgets it once it is stored; one that couldn't be stored stays in the masked field for another
    /// try, until the question or the page goes away.
    /// </summary>
    private async Task Store()
    {
        if (OnSecret is null || CanStore is false)
            return;

        isSending = true;

        try
        {
            if (await OnSecret(Ask, secret!))
            {
                secret = null;
            }
        }
        finally
        {
            isSending = false;
        }
    }
}
