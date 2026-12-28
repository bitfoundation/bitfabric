using System.Globalization;
using System.Text.RegularExpressions;
using Bit.Bcrdt;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// Reads and writes the agents' tasks in the review's Bcrdt document, one map per task under <c>progress</c>. The agent
/// changes a task over HTTP; the user answers its questions, finishes their own steps, writes to it and removes its notes and
/// lines of activity from the page. Texts and lists have fixed limits, which <see cref="Check"/> tells an agent that passes one, so a
/// chatty agent can't make the document grow without bound.
/// </summary>
public static partial class WorkbenchProgressDocument
{
    public const string MapName = "progress";

    public const int MaxTitleLength = 120;
    public const int MaxSummaryLength = 600;
    public const int MaxTextLength = 2000;
    public const int MaxReportLength = 30000;
    public const int MaxPlanLength = 60000;
    public const int MaxWorkingTreeLength = 1000;
    public const int MaxIdLength = 40;
    public const int MaxSteps = 60;
    public const int MaxNotes = 30;
    public const int MaxLinks = 12;
    public const int MaxOpenAsks = 40;
    public const int MaxOptions = 8;
    public const int MaxFeed = 200;
    public const int MaxTasks = 50;
    public const int MaxStepLength = 240;
    public const int MaxLabelLength = 80;

    /// <summary>How often a wait writes that its agent is still there.</summary>
    public static readonly TimeSpan SeenEvery = TimeSpan.FromSeconds(30);

    /// <summary>The choices a confirmation is answered with.</summary>
    public const string Yes = "yes";
    public const string No = "no";

    public static List<WorkbenchProgressTask> ReadTasks(BcrdtMap progress)
    {
        return [.. progress.Keys.ToArray()
                                .Select(id => ReadTask(progress, id))
                                .OfType<WorkbenchProgressTask>()
                                .OrderByDescending(t => t.UpdatedAt)];
    }

    public static WorkbenchProgressTask? ReadTask(BcrdtMap progress, string id)
    {
        if (progress.GetMap(id) is not { } task)
            return null;

        return new(id,
                   ReadString(task, "title") ?? id,
                   ReadString(task, "summary"),
                   ReadString(task, "agent") ?? "Agent",
                   Parse(ReadString(task, "status"), WorkbenchProgressStatus.Working),
                   ReadTime(task, "createdAt") ?? DateTimeOffset.MinValue,
                   ReadTime(task, "updatedAt") ?? DateTimeOffset.MinValue,
                   ReadTime(task, "seenAt"),
                   [.. ReadMaps(task.GetArray("steps")).Select(step => new WorkbenchProgressStep(ReadString(step, "id") ?? string.Empty,
                                                                                                 ReadString(step, "text") ?? string.Empty,
                                                                                                 Parse(ReadString(step, "owner"), WorkbenchProgressOwner.Agent),
                                                                                                 Parse(ReadString(step, "status"), WorkbenchProgressStepStatus.Todo),
                                                                                                 ReadString(step, "detail"),
                                                                                                 ReadString(step, "link")))],
                   [.. ReadMaps(task.GetArray("notes")).Select(note => new WorkbenchProgressNote(ReadString(note, "id") ?? string.Empty,
                                                                                                 Parse(ReadString(note, "kind"), WorkbenchProgressNoteKind.Info),
                                                                                                 ReadString(note, "text") ?? string.Empty))],
                   [.. ReadMaps(task.GetArray("links")).Select(link => new WorkbenchProgressLink(ReadString(link, "label") ?? string.Empty, ReadString(link, "url") ?? string.Empty))],
                   [.. ReadMaps(task.GetArray("asks")).Select(ReadAsk)],
                   [.. ReadMaps(task.GetArray("feed")).Select(ReadEntry)])
        {
            Report = ReadString(task, "report"),
            Plan = ReadString(task, "plan"),
            Language = ReadString(task, "language"),
            WorkingTree = ReadString(task, "workingTree"),
            Removed = [.. ReadMaps(task.GetArray("removed")).Select(ReadEntry)]
        };
    }

    private static WorkbenchProgressEntry ReadEntry(BcrdtMap entry)
    {
        return new(Parse(ReadString(entry, "kind"), WorkbenchProgressEntryKind.Update),
                   ReadString(entry, "author") ?? string.Empty,
                   ReadString(entry, "text") ?? string.Empty,
                   ReadTime(entry, "at") ?? DateTimeOffset.MinValue,
                   ReadLong(entry, "seq"),
                   ReadString(entry, "ref"))
        {
            Id = EntryId(entry),
            IsGuest = ReadBool(entry, "guest"),
            Tone = ParseTone(ReadString(entry, "tone"))
        };
    }

    // A line written before lines had ids goes by the time it was written, to the tick.
    private static string EntryId(BcrdtMap entry) => ReadString(entry, "id") ?? ReadString(entry, "at") ?? string.Empty;

    private static WorkbenchProgressAsk ReadAsk(BcrdtMap ask)
    {
        WorkbenchProgressAnswer? answer = ReadTime(ask, "answeredAt") is { } answeredAt
            ? new([.. ReadStrings(ask.GetArray("choices"))], ReadString(ask, "answer"), ReadString(ask, "answeredBy") ?? string.Empty, answeredAt) { IsGuest = ReadBool(ask, "answeredByGuest") }
            : null;

        return new(ReadString(ask, "id") ?? string.Empty,
                   ReadString(ask, "question") ?? string.Empty,
                   ReadString(ask, "detail"),
                   Parse(ReadString(ask, "kind"), WorkbenchProgressAskKind.Text),
                   [.. ReadStrings(ask.GetArray("options"))],
                   ReadString(ask, "placeholder"),
                   ReadTime(ask, "at") ?? DateTimeOffset.MinValue,
                   answer,
                   ReadBool(ask, "withdrawn"))
        {
            Secret = ReadString(ask, "secretTo") is { } to && TryParse<WorkbenchProgressSecretTo>(to, out var target)
                ? new(target, ReadString(ask, "secretName"), ReadString(ask, "secretEnvironment"), ReadString(ask, "secretProject"))
                : null,
            Suggestion = ReadString(ask, "suggestion"),
            Recommended = ReadString(ask, "recommended")
        };
    }

    /// <summary>What is wrong with an agent's update, or null when it can be applied; <paramref name="existing"/> is null for a new task.</summary>
    public static string? Check(WorkbenchProgressUpdate update, WorkbenchProgressTask? existing)
    {
        if (existing is null && string.IsNullOrWhiteSpace(update.Title))
            return "Give the task a title.";

        if (WorkbenchLostLetters.Check(Texts(update).Select(t => t.Text)) is { } lost)
            return lost;

        if (Texts(update).FirstOrDefault(t => t.Text?.Trim().Length > t.Max) is { What: { } tooLong } text)
            return $"{tooLong} has {text.Text!.Trim().Length} characters and may have up to {text.Max}.";

        if (update.Status is { } status && TryParse<WorkbenchProgressStatus>(status, out _) is false)
            return $"The status \"{status}\" is none of working, done, failed or stopped.";

        if (update.LogKind is { } logKind && TryParse<WorkbenchProgressNoteKind>(logKind, out _) is false)
            return $"The log kind \"{logKind}\" is none of info, warning, decision, success or error.";

        if (update.Language is { Length: > 0 } language && LanguageTag().IsMatch(language.Trim()) is false)
            return $"The language \"{language}\" isn't a language tag, like fa or en.";

        if (update.WorkingTree is { } workingTree && string.IsNullOrWhiteSpace(workingTree) is false && (workingTree.Length > MaxWorkingTreeLength || Path.IsPathFullyQualified(workingTree.Trim()) is false))
            return $"The working tree \"{workingTree}\" isn't a full path of up to {MaxWorkingTreeLength} characters, like D:/src/your-app or /home/you/your-app.";

        foreach (var step in update.Steps ?? [])
        {
            if (IsId(step.Id) is false)
                return $"Give every step an id of up to {MaxIdLength} characters.";

            if (step.Remove)
                continue;

            if (existing?.Steps.Any(s => s.Id == step.Id) is not true && string.IsNullOrWhiteSpace(step.Text))
                return $"The new step \"{step.Id}\" needs a text.";

            if (step.Owner is { } owner && TryParse<WorkbenchProgressOwner>(owner, out _) is false)
                return $"The owner of the step \"{step.Id}\" is neither agent nor you.";

            if (step.Status is { } stepStatus && TryParse<WorkbenchProgressStepStatus>(stepStatus, out _) is false)
                return $"The status of the step \"{step.Id}\" is none of todo, doing, done, blocked or skipped.";

            if (step.Link is { Length: > 0 } link && IsSafeUrl(link) is false)
                return $"The link of the step \"{step.Id}\" is neither an http(s) address nor a path of the Workbench.";
        }

        foreach (var note in update.Notes ?? [])
        {
            if (note.Id is not null && IsId(note.Id) is false)
                return $"A note's id is up to {MaxIdLength} characters.";

            // A note the user removed stays removed: what the agent sends for it is let through and left out.
            if (note.Remove || (note.Id is { } noteId && existing?.Removed.Any(r => r.Kind is WorkbenchProgressEntryKind.NoteRemoved && r.RefId == noteId.Trim()) is true))
                continue;

            if (existing?.Notes.Any(n => n.Id == note.Id) is not true && string.IsNullOrWhiteSpace(note.Text))
                return "A new note needs a text.";

            if (note.Kind is { } kind && TryParse<WorkbenchProgressNoteKind>(kind, out _) is false)
                return $"The kind \"{kind}\" is none of info, warning, decision, success or error.";
        }

        foreach (var link in update.Links ?? [])
        {
            if (string.IsNullOrWhiteSpace(link.Label))
                return "Give every link a label.";

            if (link.Remove is false && (string.IsNullOrWhiteSpace(link.Url) || IsSafeUrl(link.Url) is false))
                return $"The link \"{link.Label}\" needs an http(s) address or a path of the Workbench.";
        }

        foreach (var ask in update.Asks ?? [])
        {
            if (IsId(ask.Id) is false)
                return $"Give every question an id of up to {MaxIdLength} characters.";

            var asked = existing?.Asks.FirstOrDefault(a => a.Id == ask.Id);

            // An answered question stays as it was answered, so sending it again changes nothing.
            if (ask.Withdraw || asked?.Answer is not null)
                continue;

            if (asked is null && string.IsNullOrWhiteSpace(ask.Question))
                return $"The new question \"{ask.Id}\" needs a text.";

            var kind = WorkbenchProgressAskKind.Text;

            if (ask.Kind is { } kindName && TryParse(kindName, out kind) is false)
                return $"The kind of the question \"{ask.Id}\" is none of text, choice, choices, confirm or secret.";

            kind = ask.Kind is null ? ask.Secret is null ? asked?.Kind ?? WorkbenchProgressAskKind.Text : WorkbenchProgressAskKind.Secret : kind;

            var options = Options(ask.Options) ?? asked?.Options ?? [];

            if (kind is WorkbenchProgressAskKind.Choice or WorkbenchProgressAskKind.Choices && options.Length is < 2 or > MaxOptions)
                return $"The question \"{ask.Id}\" needs 2 to {MaxOptions} options.";

            if (kind is WorkbenchProgressAskKind.Secret && CheckSecret(ask, asked) is { } secretProblem)
                return secretProblem;

            if (kind is WorkbenchProgressAskKind.Secret && string.IsNullOrWhiteSpace(ask.Suggestion) is false)
                return $"The secret question \"{ask.Id}\" takes no suggestion.";

            // The option recommended, sent now or kept from before, has to stay one of the question's options.
            var recommended = ask.Recommended is null ? asked?.Recommended : Blank(Trim(ask.Recommended, MaxTitleLength));

            if (recommended is not null && kind is not (WorkbenchProgressAskKind.Choice or WorkbenchProgressAskKind.Choices))
                return $"Only a choice question has a recommended option, and \"{ask.Id}\" is a {kind.ToString().ToLowerInvariant()} question.";

            if (recommended is not null && options.Contains(recommended) is false)
                return $"The recommended option of the question \"{ask.Id}\" is none of its options.";
        }

        // What the task holds once the update is applied; a note without an id is a new one.
        var steps = CountAfter(existing?.Steps.Select(s => s.Id), (update.Steps ?? []).Select(s => (s.Id, s.Remove)));
        var notes = CountAfter(existing?.Notes.Select(n => n.Id), (update.Notes ?? []).Select((n, index) => (n.Id ?? $"new {index}", n.Remove)));
        var links = CountAfter(existing?.Links.Select(l => l.Label), (update.Links ?? []).Select(l => (l.Label, l.Remove)));

        if (steps > MaxSteps)
            return $"A task holds up to {MaxSteps} steps.";

        if (notes > MaxNotes)
            return $"A task holds up to {MaxNotes} notes; remove one that no longer matters.";

        if (links > MaxLinks)
            return $"A task holds up to {MaxLinks} links; remove one that no longer matters.";

        // The questions that wait for the user once the update is applied; answered and withdrawn ones leave room for new ones.
        var open = (existing?.Asks.Where(a => a.IsOpen).Select(a => a.Id) ?? []).ToHashSet();

        foreach (var ask in update.Asks ?? [])
        {
            var id = ask.Id.Trim();

            if (existing?.Asks.Any(a => a.Id == id && a.Answer is not null) is true)
                continue;

            if (ask.Withdraw)
            {
                open.Remove(id);
            }
            else
            {
                open.Add(id);
            }
        }

        if (open.Count > MaxOpenAsks)
            return $"A task holds up to {MaxOpenAsks} open questions; withdraw one that no longer matters.";

        return null;
    }

    private static int CountAfter(IEnumerable<string>? held, IEnumerable<(string Key, bool Remove)> changes)
    {
        return (held ?? []).Except(changes.Where(c => c.Remove).Select(c => c.Key.Trim())).Union(changes.Where(c => c.Remove is false).Select(c => c.Key.Trim())).Count();
    }

    /// <summary>Every text of an update the agent wrote for the user to read, with the most characters each may have.</summary>
    private static IEnumerable<(string What, string? Text, int Max)> Texts(WorkbenchProgressUpdate update) =>
    [
        ("The title", update.Title, MaxTitleLength),
        ("The summary", update.Summary, MaxSummaryLength),
        ("The log line", update.Log, MaxTextLength),
        ("The report", update.Report, MaxReportLength),
        ("The plan", update.Plan, MaxPlanLength),
        .. (update.Steps ?? []).SelectMany(s => ((string, string?, int)[])[($"The text of the step \"{s.Id}\"", s.Text, MaxStepLength), ($"The detail of the step \"{s.Id}\"", s.Detail, MaxTextLength)]),
        .. (update.Notes ?? []).Select(n => ($"The text of the note \"{n.Id}\"", n.Text, MaxTextLength)),
        .. (update.Links ?? []).Select(l => ("The label of a link", (string?)l.Label, MaxLabelLength)),
        .. (update.Asks ?? []).SelectMany(a => ((string, string?, int)[])
        [
            ($"The question \"{a.Id}\"", a.Question, MaxSummaryLength),
            ($"The detail of the question \"{a.Id}\"", a.Detail, MaxTextLength),
            ($"The placeholder of the question \"{a.Id}\"", a.Placeholder, MaxTitleLength),
            ($"The suggestion of the question \"{a.Id}\"", a.Suggestion, MaxTextLength),
            ($"The recommended option of the question \"{a.Id}\"", a.Recommended, MaxTitleLength),
            .. (a.Options ?? []).Select(o => ($"An option of the question \"{a.Id}\"", (string?)o, MaxTitleLength))
        ])
    ];

    /// <summary>What is wrong with where a secret question's answer goes, or null when it can go there.</summary>
    private static string? CheckSecret(WorkbenchProgressAskUpdate ask, WorkbenchProgressAsk? asked)
    {
        if (SecretAskId().IsMatch(ask.Id.Trim()) is false)
            return $"The secret question \"{ask.Id}\" needs an id of letters, digits, - and _.";

        // What the question already says is checked too, as it may have come while the question was of another kind.
        var secret = ask.Secret ?? (asked?.Secret is { } kept ? new WorkbenchProgressSecretUpdate(SecretToName(kept.To), kept.Name, kept.Environment, kept.Project) : null);

        if (secret is null)
            return $"The secret question \"{ask.Id}\" needs a secret saying where it goes: to github or user-secrets, with its name, or to file.";

        if (ParseSecretTo(secret.To) is not { } target)
            return $"The secret of the question \"{ask.Id}\" goes to none of github, user-secrets or file.";

        if (target is WorkbenchProgressSecretTo.UserSecrets && (secret.Name is not { } key || UserSecretName().IsMatch(key) is false))
            return $"The secret of the question \"{ask.Id}\" needs a configuration key as its name, like TestAccount:Password: letters, digits, _, ., : and -.";

        if (target is WorkbenchProgressSecretTo.UserSecrets && (secret.Project is not { } project || ProjectPath().IsMatch(project.Trim()) is false))
            return $"The secret of the question \"{ask.Id}\" needs the project whose user secrets take it, as a path in the repository, like src/Server/MyApp.Server.Web.";

        if (target is WorkbenchProgressSecretTo.GitHub
            && (secret.Name is not { } name || GitHubSecretName().IsMatch(name) is false || name.StartsWith("GITHUB_", StringComparison.OrdinalIgnoreCase)))
            return $"The secret of the question \"{ask.Id}\" needs a GitHub secret's name: letters, digits and _, starting with neither a digit nor GITHUB_.";

        if (target is WorkbenchProgressSecretTo.GitHub && secret.Environment is { } environment && GitHubEnvironment().IsMatch(environment) is false)
            return $"The environment \"{environment}\" of the question \"{ask.Id}\" isn't a GitHub environment's name.";

        return null;
    }

    /// <summary>Starts a task from a checked update.</summary>
    public static void Create(BcrdtMap progress, string id, string agent, WorkbenchProgressUpdate update)
    {
        var task = new BcrdtMap();
        var now = Now();

        task.Set("createdAt", now);
        task.Set("status", nameof(WorkbenchProgressStatus.Working));
        task.Set("steps", new BcrdtArray());
        task.Set("notes", new BcrdtArray());
        task.Set("links", new BcrdtArray());
        task.Set("asks", new BcrdtArray());
        task.Set("feed", new BcrdtArray());
        task.Set("removed", new BcrdtArray());

        progress.Set(id, task);

        Apply(progress, id, agent, update);
        RemoveOldest(progress);
    }

    /// <summary>Applies a checked update to a task, whose agent keeps its name when the update gives none; returns whether the task was found.</summary>
    public static bool Apply(BcrdtMap progress, string id, string? agent, WorkbenchProgressUpdate update)
    {
        if (progress.GetMap(id) is not { } task)
            return false;

        SetAgent(task, agent);

        if (string.IsNullOrWhiteSpace(update.Title) is false) task.Set("title", Trim(update.Title, MaxTitleLength));
        if (update.Summary is not null) task.Set("summary", Trim(update.Summary, MaxSummaryLength));
        if (update.Status is { } status && TryParse<WorkbenchProgressStatus>(status, out var parsed)) task.Set("status", parsed.ToString());
        if (update.Report is not null) task.Set("report", Blank(Trim(update.Report, MaxReportLength)));
        if (update.Plan is not null) task.Set("plan", string.IsNullOrWhiteSpace(update.Plan) ? null : update.Plan[..Math.Min(update.Plan.Length, MaxPlanLength)]); // Not trimmed: a plan may start with an indented block
        if (update.Language is not null) task.Set("language", Blank(update.Language.Trim()));
        if (update.WorkingTree is not null) task.Set("workingTree", string.IsNullOrWhiteSpace(update.WorkingTree) ? null : WorkbenchFolders.Portable(update.WorkingTree.Trim()));

        if (task.GetArray("steps") is { } steps)
        {
            foreach (var step in update.Steps ?? [])
            {
                ApplyStep(steps, step);
            }
        }

        if (task.GetArray("notes") is { } notes)
        {
            // A note the user removed stays removed, however often the agent sends it again.
            var removedNotes = ReadMaps(task.GetArray("removed")).Where(r => ReadString(r, "kind") is nameof(WorkbenchProgressEntryKind.NoteRemoved)).Select(r => ReadString(r, "ref")).ToHashSet();

            foreach (var note in update.Notes ?? [])
            {
                if (note.Id is { } noteId && removedNotes.Contains(noteId.Trim()))
                    continue;

                ApplyNote(notes, note);
            }
        }

        if (task.GetArray("links") is { } links)
        {
            foreach (var link in update.Links ?? [])
            {
                ApplyLink(links, link);
            }
        }

        if (task.GetArray("asks") is { } asks)
        {
            var addsQuestion = (update.Asks ?? []).Any(a => a.Withdraw is false && FindItem(asks, a.Id) is null);

            foreach (var ask in update.Asks ?? [])
            {
                ApplyAsk(asks, ask);
            }

            if (addsQuestion)
            {
                RemoveClosedAsks(asks, task.GetArray("feed"));
            }
        }

        if (string.IsNullOrWhiteSpace(update.Log) is false)
        {
            AddEntry(task, WorkbenchProgressEntryKind.Update, ReadString(task, "agent") ?? string.Empty, update.Log, 0, null, ParseTone(update.LogKind));
        }

        task.Set("updatedAt", Now());
        task.Set("seenAt", Now());

        return true;
    }

    /// <summary>
    /// Records that the agent of a task is still there, as a wait for the user does, at most every <see cref="SeenEvery"/>. Only
    /// the time is written, as the document drops what one key held before, but not what several held in turn.
    /// </summary>
    public static bool Touch(BcrdtMap progress, string id, string? agent)
    {
        if (progress.GetMap(id) is not { } task)
            return false;

        if (SetAgent(task, agent) || ReadTime(task, "seenAt") is not { } seen || DateTimeOffset.UtcNow - seen >= SeenEvery)
        {
            task.Set("seenAt", Now());
        }

        return true;
    }

    /// <summary>Names the task's agent, unless the call gave no name; returns whether it is another one now.</summary>
    private static bool SetAgent(BcrdtMap task, string? agent)
    {
        if (Blank(Trim(agent, WorkbenchReviewDocument.MaxNameLength)) is not { } name || ReadString(task, "agent") == name)
            return false;

        task.Set("agent", name);

        return true;
    }

    /// <summary>Ends a running task for the user, as its chat may be long gone; the agent finds the status in its next wait.</summary>
    public static bool Stop(BcrdtMap progress, string id)
    {
        if (progress.GetMap(id) is not { } task || ReadString(task, "status") is not nameof(WorkbenchProgressStatus.Working))
            return false;

        task.Set("status", nameof(WorkbenchProgressStatus.Stopped));
        task.Set("updatedAt", Now());

        return true;
    }

    /// <summary>
    /// The user's answer to an open question: the options picked (<see cref="Yes"/> or <see cref="No"/> for a confirmation)
    /// and what they wrote. Returns false when the question is gone, answered or the answer doesn't fit it.
    /// </summary>
    public static bool Answer(BcrdtMap progress, string taskId, string askId, IReadOnlyList<string> choices, string? text, string by, bool isGuest = false)
    {
        if (FindOpenAsk(progress, taskId, askId) is not var (task, ask))
            return false;

        var kind = Parse(ReadString(ask, "kind"), WorkbenchProgressAskKind.Text);
        var options = ReadStrings(ask.GetArray("options")).ToArray();
        var picked = choices.Distinct(StringComparer.Ordinal).ToArray();
        var inWords = picked.Length == 0 && string.IsNullOrWhiteSpace(text) is false;

        // A secret is answered only by storing it, which MarkStored records; a choice can be answered in words alone.
        var fits = kind switch
        {
            WorkbenchProgressAskKind.Text => inWords,
            WorkbenchProgressAskKind.Choice => inWords || picked.Length == 1 && options.Contains(picked[0]),
            WorkbenchProgressAskKind.Choices => inWords || picked.Length > 0 && picked.All(options.Contains),
            WorkbenchProgressAskKind.Secret => false,
            _ => picked is [Yes] or [No]
        };

        if (fits is false)
            return false;

        var list = new BcrdtArray();

        ask.Set("choices", list);
        list.PushRange(picked.Cast<object>());
        ask.Set("answer", string.IsNullOrWhiteSpace(text) ? null : Trim(text, MaxTextLength));
        ask.Set("answeredBy", Trim(by, WorkbenchReviewDocument.MaxNameLength));
        ask.Set("answeredByGuest", isGuest);
        ask.Set("answeredAt", Now());

        AddEntry(task, WorkbenchProgressEntryKind.Answer, by, text ?? string.Empty, WorkbenchReviewDocument.NextSequence(), askId, isGuest: isGuest);
        task.Set("updatedAt", Now());

        return true;
    }

    /// <summary>
    /// Records that the Workbench stored the secret a question asked for. The secret itself never enters the document, so
    /// the agent learns only that it is where the question said. Returns false when the question is gone, answered or not a
    /// secret's.
    /// </summary>
    public static bool MarkStored(BcrdtMap progress, string taskId, string askId, string by)
    {
        if (FindOpenAsk(progress, taskId, askId) is not var (task, ask) || ReadString(ask, "kind") is not nameof(WorkbenchProgressAskKind.Secret))
            return false;

        ask.Set("choices", new BcrdtArray());
        ask.Set("answeredBy", Trim(by, WorkbenchReviewDocument.MaxNameLength));
        ask.Set("answeredAt", Now());

        AddEntry(task, WorkbenchProgressEntryKind.Answer, by, string.Empty, WorkbenchReviewDocument.NextSequence(), askId);
        task.Set("updatedAt", Now());

        return true;
    }

    /// <summary>A question of a running task that still waits for its answer, with that task.</summary>
    private static (BcrdtMap Task, BcrdtMap Ask)? FindOpenAsk(BcrdtMap progress, string taskId, string askId)
    {
        if (progress.GetMap(taskId) is not { } task || ReadString(task, "status") is not nameof(WorkbenchProgressStatus.Working))
            return null;

        if (FindItem(task.GetArray("asks"), askId) is not { } ask || IsOpen(ask) is false)
            return null;

        return (task, ask);
    }

    /// <summary>Marks a step of the user's done, for the agent to go on; returns false when it isn't theirs or is done already.</summary>
    public static bool CompleteStep(BcrdtMap progress, string taskId, string stepId, string by, bool isGuest = false)
    {
        if (progress.GetMap(taskId) is not { } task || ReadString(task, "status") is not nameof(WorkbenchProgressStatus.Working))
            return false;

        if (FindItem(task.GetArray("steps"), stepId) is not { } step
            || ReadString(step, "owner") is not nameof(WorkbenchProgressOwner.You)
            || ReadString(step, "status") is nameof(WorkbenchProgressStepStatus.Done) or nameof(WorkbenchProgressStepStatus.Skipped))
            return false;

        step.Set("status", nameof(WorkbenchProgressStepStatus.Done));

        AddEntry(task, WorkbenchProgressEntryKind.Step, by, ReadString(step, "text") ?? string.Empty, WorkbenchReviewDocument.NextSequence(), stepId, isGuest: isGuest);
        task.Set("updatedAt", Now());

        return true;
    }

    /// <summary>A message from the user to the task's agent.</summary>
    public static bool AddMessage(BcrdtMap progress, string taskId, string text, string by, bool isGuest = false)
    {
        if (string.IsNullOrWhiteSpace(text) || progress.GetMap(taskId) is not { } task)
            return false;

        AddEntry(task, WorkbenchProgressEntryKind.Message, by, text, WorkbenchReviewDocument.NextSequence(), null, isGuest: isGuest);
        task.Set("updatedAt", Now());

        return true;
    }

    /// <summary>
    /// Tells the task's agent that the user submitted their picks on a board, named by its title; the picks are in the board's
    /// file (WorkbenchBoardFiles).
    /// </summary>
    public static bool AddBoardSubmission(BcrdtMap progress, string taskId, string boardId, string title, string by, bool isGuest = false)
    {
        if (progress.GetMap(taskId) is not { } task)
            return false;

        AddEntry(task, WorkbenchProgressEntryKind.Board, by, title, WorkbenchReviewDocument.NextSequence(), boardId, isGuest: isGuest);
        task.Set("updatedAt", Now());

        return true;
    }

    /// <summary>
    /// Takes a note off the task for the user, and tells its agent, which then doesn't add it again; returns false when it is
    /// gone already.
    /// </summary>
    public static bool RemoveNote(BcrdtMap progress, string taskId, string noteId, string by)
    {
        if (progress.GetMap(taskId) is not { } task || task.GetArray("notes") is not { } notes || FindItem(notes, noteId) is not { } note)
            return false;

        var text = ReadString(note, "text") ?? string.Empty;

        RemoveItem(notes, noteId);
        AddRemoval(task, WorkbenchProgressEntryKind.NoteRemoved, noteId.Trim(), text, by);

        return true;
    }

    /// <summary>
    /// Takes a line off the task's activity for the user, and tells its agent, with the text only of a line the agent wrote:
    /// what the user takes back goes with its line. Returns false when it is gone already, and for the line of an answer, which
    /// the agent may not have read yet.
    /// </summary>
    public static bool RemoveEntry(BcrdtMap progress, string taskId, string entryId, string by)
    {
        if (progress.GetMap(taskId) is not { } task || task.GetArray("feed") is not { } feed)
            return false;

        var index = IndexOf(feed, entry => EntryId(entry) == entryId);

        if (index < 0 || ReadEntry(feed.GetMap(index)!) is not { CanBeRemoved: true } entry)
            return false;

        feed.Delete(index, 1);
        AddRemoval(task, WorkbenchProgressEntryKind.EntryRemoved, entryId, entry.FromYou ? string.Empty : entry.Text, by);

        return true;
    }

    /// <summary>Records what the user removed, for the agent's wait, dropping the oldest record once there are as many as lines.</summary>
    private static void AddRemoval(BcrdtMap task, WorkbenchProgressEntryKind kind, string refId, string text, string by)
    {
        if (task.GetArray("removed") is not { } removed)
        {
            removed = new BcrdtArray();
            task.Set("removed", removed);
        }

        if (removed.Count >= MaxFeed)
        {
            removed.Delete(0, removed.Count - MaxFeed + 1);
        }

        removed.Push(NewMap(("id", NewId()),
                            ("kind", kind.ToString()),
                            ("author", Trim(by, WorkbenchReviewDocument.MaxNameLength)),
                            ("text", Trim(text, MaxTextLength)),
                            ("at", Now()),
                            ("seq", WorkbenchReviewDocument.NextSequence()),
                            ("ref", refId)));
    }

    /// <summary>Writes a whole task as it is, times included; the samples and the tests start from one.</summary>
    public static void Write(BcrdtMap progress, WorkbenchProgressTask task)
    {
        var map = new BcrdtMap();
        var steps = new BcrdtArray();
        var notes = new BcrdtArray();
        var links = new BcrdtArray();
        var asks = new BcrdtArray();
        var feed = new BcrdtArray();
        var removed = new BcrdtArray();

        map.Set("title", task.Title);
        map.Set("summary", task.Summary);
        map.Set("agent", task.Agent);
        map.Set("status", task.Status.ToString());
        map.Set("createdAt", Format(task.CreatedAt));
        map.Set("updatedAt", Format(task.UpdatedAt));
        map.Set("seenAt", task.SeenAt is { } seen ? Format(seen) : null);
        map.Set("report", task.Report);
        map.Set("plan", task.Plan);
        map.Set("language", task.Language);
        map.Set("workingTree", task.WorkingTree);
        map.Set("steps", steps);
        map.Set("notes", notes);
        map.Set("links", links);
        map.Set("asks", asks);
        map.Set("feed", feed);
        map.Set("removed", removed);

        progress.Set(task.Id, map);

        foreach (var step in task.Steps)
        {
            steps.Push(NewMap(("id", step.Id), ("text", step.Text), ("owner", step.Owner.ToString()), ("status", step.Status.ToString()), ("detail", step.Detail), ("link", step.Link)));
        }

        foreach (var note in task.Notes)
        {
            notes.Push(NewMap(("id", note.Id), ("kind", note.Kind.ToString()), ("text", note.Text)));
        }

        foreach (var link in task.Links)
        {
            links.Push(NewMap(("label", link.Label), ("url", link.Url)));
        }

        foreach (var ask in task.Asks)
        {
            var item = NewMap(("id", ask.Id), ("question", ask.Question), ("detail", ask.Detail), ("kind", ask.Kind.ToString()), ("placeholder", ask.Placeholder), ("at", Format(ask.At)), ("withdrawn", ask.IsWithdrawn),
                              ("secretTo", ask.Secret?.To.ToString()), ("secretName", ask.Secret?.Name), ("secretEnvironment", ask.Secret?.Environment), ("secretProject", ask.Secret?.Project), ("suggestion", ask.Suggestion), ("recommended", ask.Recommended));
            var options = new BcrdtArray();

            asks.Push(item);
            item.Set("options", options);
            options.PushRange(ask.Options.Cast<object>());

            if (ask.Answer is { } answer)
            {
                var choices = new BcrdtArray();

                item.Set("choices", choices);
                choices.PushRange(answer.Choices.Cast<object>());
                item.Set("answer", answer.Text);
                item.Set("answeredBy", answer.By);
                item.Set("answeredByGuest", answer.IsGuest);
                item.Set("answeredAt", Format(answer.At));
            }
        }

        foreach (var (entries, array) in new[] { (task.Feed, feed), (task.Removed, removed) })
        {
            foreach (var entry in entries)
            {
                array.Push(NewMap(("id", entry.Id is { Length: > 0 } id ? id : NewId()), ("kind", entry.Kind.ToString()), ("author", entry.Author), ("text", entry.Text), ("at", Format(entry.At)), ("seq", entry.Sequence), ("ref", entry.RefId), ("guest", entry.IsGuest), ("tone", entry.Tone?.ToString())));
            }
        }
    }

    private static void ApplyStep(BcrdtArray steps, WorkbenchProgressStepUpdate update)
    {
        var step = FindItem(steps, update.Id);

        if (update.Remove)
        {
            RemoveItem(steps, update.Id);
            return;
        }

        if (step is null)
        {
            step = NewMap(("id", update.Id.Trim()), ("owner", nameof(WorkbenchProgressOwner.Agent)), ("status", nameof(WorkbenchProgressStepStatus.Todo)));
            steps.Push(step);
        }

        if (string.IsNullOrWhiteSpace(update.Text) is false) step.Set("text", Trim(update.Text, MaxStepLength));
        if (update.Owner is { } owner && TryParse<WorkbenchProgressOwner>(owner, out var parsedOwner)) step.Set("owner", parsedOwner.ToString());
        if (update.Status is { } status && TryParse<WorkbenchProgressStepStatus>(status, out var parsedStatus)) step.Set("status", parsedStatus.ToString());
        if (update.Detail is not null) step.Set("detail", Blank(Trim(update.Detail, MaxTextLength)));
        if (update.Link is not null) step.Set("link", Blank(update.Link.Trim()));
    }

    private static void ApplyNote(BcrdtArray notes, WorkbenchProgressNoteUpdate update)
    {
        var note = update.Id is null ? null : FindItem(notes, update.Id);

        if (update.Remove)
        {
            if (update.Id is not null)
            {
                RemoveItem(notes, update.Id);
            }

            return;
        }

        if (note is null)
        {
            note = NewMap(("id", update.Id?.Trim() ?? Guid.NewGuid().ToString("N")[..8]), ("kind", nameof(WorkbenchProgressNoteKind.Info)));
            notes.Push(note);
        }

        if (string.IsNullOrWhiteSpace(update.Text) is false) note.Set("text", Trim(update.Text, MaxTextLength));
        if (update.Kind is { } kind && TryParse<WorkbenchProgressNoteKind>(kind, out var parsedKind)) note.Set("kind", parsedKind.ToString());
    }

    private static void ApplyLink(BcrdtArray links, WorkbenchProgressLinkUpdate update)
    {
        var label = Trim(update.Label, MaxLabelLength)!;
        var index = IndexOf(links, link => ReadString(link, "label") == label);

        if (update.Remove)
        {
            if (index >= 0)
            {
                links.Delete(index, 1);
            }

            return;
        }

        if (index >= 0)
        {
            links.GetMap(index)!.Set("url", update.Url!.Trim());
        }
        else
        {
            links.Push(NewMap(("label", label), ("url", update.Url!.Trim())));
        }
    }

    private static void ApplyAsk(BcrdtArray asks, WorkbenchProgressAskUpdate update)
    {
        var ask = FindItem(asks, update.Id);

        if (ask is not null && ReadTime(ask, "answeredAt") is not null)
            return;

        if (update.Withdraw)
        {
            ask?.Set("withdrawn", true);
            return;
        }

        if (ask is null)
        {
            ask = NewMap(("id", update.Id.Trim()), ("kind", nameof(WorkbenchProgressAskKind.Text)), ("at", Now()), ("withdrawn", false));
            ask.Set("options", new BcrdtArray());
            asks.Push(ask);
        }

        if (string.IsNullOrWhiteSpace(update.Question) is false) ask.Set("question", Trim(update.Question, MaxSummaryLength));
        if (update.Detail is not null) ask.Set("detail", Blank(Trim(update.Detail, MaxTextLength)));
        if (update.Placeholder is not null) ask.Set("placeholder", Blank(Trim(update.Placeholder, MaxTitleLength)));
        if (update.Suggestion is not null) ask.Set("suggestion", Blank(Trim(update.Suggestion, MaxTextLength)));
        if (update.Recommended is not null) ask.Set("recommended", Blank(Trim(update.Recommended, MaxTitleLength)));
        if (update.Kind is { } kind && TryParse<WorkbenchProgressAskKind>(kind, out var parsedKind)) ask.Set("kind", parsedKind.ToString());

        if (update.Secret is { } secret && ParseSecretTo(secret.To) is { } target)
        {
            ask.Set("secretTo", target.ToString());
            ask.Set("secretName", target is WorkbenchProgressSecretTo.GitHub or WorkbenchProgressSecretTo.UserSecrets ? secret.Name : null);
            ask.Set("secretEnvironment", target is WorkbenchProgressSecretTo.GitHub ? Blank(secret.Environment) : null);
            ask.Set("secretProject", target is WorkbenchProgressSecretTo.UserSecrets ? secret.Project?.Trim() : null);

            if (update.Kind is null)
            {
                ask.Set("kind", nameof(WorkbenchProgressAskKind.Secret));
            }
        }

        if (Options(update.Options) is { } options)
        {
            var list = new BcrdtArray();

            ask.Set("options", list);
            list.PushRange(options.Cast<object>());
        }

        // Asked again, it is new to the user again.
        if (ReadBool(ask, "withdrawn"))
        {
            ask.Set("withdrawn", false);
            ask.Set("at", Now());
        }
    }

    /// <summary>
    /// Drops the answered and withdrawn questions whose answer no line of the activity shows any more, so a long task's
    /// questions stay as many as its open ones and the answers its activity still holds.
    /// </summary>
    private static void RemoveClosedAsks(BcrdtArray asks, BcrdtArray? feed)
    {
        var shown = ReadMaps(feed).Where(entry => ReadString(entry, "kind") is nameof(WorkbenchProgressEntryKind.Answer)).Select(entry => ReadString(entry, "ref")).ToHashSet();

        for (var index = asks.Count - 1; index >= 0; index--)
        {
            if (asks.GetMap(index) is { } ask && IsOpen(ask) is false && shown.Contains(ReadString(ask, "id")) is false)
            {
                asks.Delete(index, 1);
            }
        }
    }

    private static bool IsOpen(BcrdtMap ask) => ReadTime(ask, "answeredAt") is null && ReadBool(ask, "withdrawn") is false;

    /// <summary>Adds a line to the activity, dropping the oldest once it is full.</summary>
    private static void AddEntry(BcrdtMap task, WorkbenchProgressEntryKind kind, string author, string text, long sequence, string? refId, WorkbenchProgressNoteKind? tone = null, bool isGuest = false)
    {
        if (task.GetArray("feed") is not { } feed)
            return;

        if (feed.Count >= MaxFeed)
        {
            feed.Delete(0, feed.Count - MaxFeed + 1);
        }

        feed.Push(NewMap(("id", NewId()),
                         ("kind", kind.ToString()),
                         ("author", Trim(author, WorkbenchReviewDocument.MaxNameLength)),
                         ("text", Trim(text, MaxTextLength)),
                         ("at", Now()),
                         ("seq", sequence),
                         ("ref", refId),
                         ("guest", isGuest),
                         ("tone", tone?.ToString())));
    }

    /// <summary>Keeps the number of tasks bounded by dropping the finished ones not touched for the longest; one that runs stays.</summary>
    private static void RemoveOldest(BcrdtMap progress)
    {
        var tasks = ReadTasks(progress);

        foreach (var task in tasks.Where(t => t.IsFinished).TakeLast(tasks.Count - MaxTasks))
        {
            progress.Delete(task.Id);
        }
    }

    /// <summary>The trimmed, distinct, non-empty options, or null when none were sent.</summary>
    private static string[]? Options(string[]? options)
    {
        return options is null ? null : [.. options.Where(o => string.IsNullOrWhiteSpace(o) is false).Select(o => Trim(o, MaxTitleLength)!).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>An absolute http or https address, or a path of the Workbench itself.</summary>
    public static bool IsSafeUrl(string url)
    {
        url = url.Trim();

        if (url.StartsWith('/'))
            return url.StartsWith("//", StringComparison.Ordinal) is false && url.Contains('\\') is false;

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    private static WorkbenchProgressNoteKind? ParseTone(string? value) => value is not null && TryParse<WorkbenchProgressNoteKind>(value, out var tone) ? tone : null;

    /// <summary>Where a secret goes, from github, user-secrets or file as an agent writes it.</summary>
    public static WorkbenchProgressSecretTo? ParseSecretTo(string? value) => value is not null && TryParse<WorkbenchProgressSecretTo>(value.Replace("-", string.Empty, StringComparison.Ordinal), out var to) ? to : null;

    /// <summary>The name an agent gives where a secret goes: github, user-secrets or file.</summary>
    public static string SecretToName(WorkbenchProgressSecretTo to) => to is WorkbenchProgressSecretTo.UserSecrets ? "user-secrets" : to.ToString().ToLowerInvariant();

    private static string NewId() => Guid.NewGuid().ToString("N")[..12];

    private static bool IsId(string? id) => string.IsNullOrWhiteSpace(id) is false && id.Trim().Length <= MaxIdLength;

    private static bool TryParse<TEnum>(string value, out TEnum result) where TEnum : struct, Enum
    {
        return Enum.TryParse(value, ignoreCase: true, out result) && Enum.IsDefined(result) && int.TryParse(value, out _) is false;
    }

    private static TEnum Parse<TEnum>(string? value, TEnum fallback) where TEnum : struct, Enum
    {
        return value is not null && TryParse<TEnum>(value, out var result) ? result : fallback;
    }

    private static BcrdtMap NewMap(params (string Key, object? Value)[] values)
    {
        var map = new BcrdtMap();

        foreach (var (key, value) in values)
        {
            map.Set(key, value);
        }

        return map;
    }

    private static BcrdtMap? FindItem(BcrdtArray? array, string id) => ReadMaps(array).FirstOrDefault(item => ReadString(item, "id") == id.Trim());

    private static int IndexOf(BcrdtArray array, Func<BcrdtMap, bool> match)
    {
        for (var index = 0; index < array.Count; index++)
        {
            if (array.GetMap(index) is { } item && match(item))
                return index;
        }

        return -1;
    }

    private static void RemoveItem(BcrdtArray array, string id)
    {
        var index = IndexOf(array, item => ReadString(item, "id") == id.Trim());

        if (index >= 0)
        {
            array.Delete(index, 1);
        }
    }

    private static IEnumerable<BcrdtMap> ReadMaps(BcrdtArray? array)
    {
        if (array is null)
            yield break;

        for (var index = 0; index < array.Count; index++)
        {
            if (array.GetMap(index) is { } map)
                yield return map;
        }
    }

    private static IEnumerable<string> ReadStrings(BcrdtArray? array)
    {
        if (array is null)
            yield break;

        for (var index = 0; index < array.Count; index++)
        {
            if (array[index] is string value)
                yield return value;
        }
    }

    private static string Now() => Format(DateTimeOffset.UtcNow);

    private static string Format(DateTimeOffset time) => time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string? Trim(string? value, int length) => value is null ? null : value.Trim() is var trimmed && trimmed.Length > length ? trimmed[..length] : value.Trim();

    private static string? ReadString(BcrdtMap map, string key) => map.Get(key) as string;

    private static bool ReadBool(BcrdtMap map, string key) => map.Get(key) is true;

    private static long ReadLong(BcrdtMap map, string key) => map.Get(key) is { } value ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : 0;

    private static DateTimeOffset? ReadTime(BcrdtMap map, string key) => DateTimeOffset.TryParse(ReadString(map, key), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;

    // A secret question's id names the file its secret may go into.
    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex SecretAskId();

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,99}$")]
    private static partial Regex GitHubSecretName();

    // A configuration key, like TestAccount:Password or ConnectionStrings:Db.
    [GeneratedRegex("^[A-Za-z0-9_][A-Za-z0-9_.:-]{0,199}$")]
    private static partial Regex UserSecretName();

    // A path in the repository, never starting with a dash, which dotnet would read as an option.
    [GeneratedRegex(@"^[A-Za-z0-9_.][A-Za-z0-9_. /\\-]{0,259}$")]
    private static partial Regex ProjectPath();

    [GeneratedRegex("^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$")]
    private static partial Regex LanguageTag();

    // Never starting with a dash, which gh would read as an option.
    [GeneratedRegex("^[A-Za-z0-9_][A-Za-z0-9_. /-]{0,99}$")]
    private static partial Regex GitHubEnvironment();
}
