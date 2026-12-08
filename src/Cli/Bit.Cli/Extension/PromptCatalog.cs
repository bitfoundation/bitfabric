using Bit.BlazorUI;

namespace Bit.Cli.Extension;

public enum PromptGroup
{
    Start,
    Build,
    Look,
    Ship,
    Fix
}

/// <param name="Skill">The project's skill that answers it, in <c>.github/agents/&lt;skill&gt;.agent.md</c>.</param>
/// <param name="IsExample">An example to change before sending, rather than a prompt to send as it is.</param>
public sealed record Prompt(string Key, PromptGroup Group, string Title, string Text, string Skill, string Icon, bool IsExample = false);

/// <summary>
/// The prompts the extension offers, one per skill of bit Boilerplate a user asks for in words. They come with bit, so a
/// project gets the ones of its own template version, and only those whose skill the project has.
/// </summary>
public static class PromptCatalog
{
    public static IReadOnlyList<Prompt> All { get; } =
    [
        new("run", PromptGroup.Start, "Run my app", "Run the app, and give me a link I can open on my phone too.", "run-app", BitIconName.Play),
        new("workbench", PromptGroup.Start, "Open my Workbench", "Start the Workbench and open it in my browser.", "workbench", BitIconName.ViewDashboard),
        new("feature", PromptGroup.Build, "Add a feature", "Add a bookings page where customers pick a time slot, with an email reminder a day before.", "ai-dlc", BitIconName.Lightbulb, IsExample: true),
        new("design", PromptGroup.Build, "Design a page first", "Design an orders page in the Workbench first, so I can see it on a phone and a desktop before you build it.", "workbench", BitIconName.Design, IsExample: true),
        new("board", PromptGroup.Build, "Compare options on a board", "Compare three payment providers for my app side by side, on a board in the Workbench.", "boards", BitIconName.BulletedList, IsExample: true),
        new("data", PromptGroup.Build, "Add a new kind of data", "Add products with a name, a price and stock, with their list and edit pages.", "scaffold-entity", BitIconName.Database, IsExample: true),
        new("port", PromptGroup.Build, "Bring an old app over", "Rebuild my old app in ./legacy in this project, with the same features.", "port", BitIconName.Switch, IsExample: true),
        new("rebrand", PromptGroup.Look, "Give it your look", "Give my app a look inspired by stripe.com, with my own logo.", "rebrand", BitIconName.Color, IsExample: true),
        new("landing", PromptGroup.Look, "Make a landing page", "Make a landing page for my app with a waitlist.", "landing-page", BitIconName.Megaphone, IsExample: true),
        new("deploy", PromptGroup.Ship, "Put it online", "Put my app online on my own server and domain. Tell me what you need from me, one step at a time.", "deploy", BitIconName.CloudUpload),
        new("upgrade", PromptGroup.Ship, "Stay up to date", "Upgrade this project to the newest bit Boilerplate, keeping our own changes.", "template-diff", BitIconName.Sync),
        new("fix", PromptGroup.Fix, "Something broke", "Checkout fails since this morning. Find out why and fix it.", "troubleshoot", BitIconName.Bug, IsExample: true),
        new("tests", PromptGroup.Fix, "Test it like a user would", "Write tests for the bookings page that use it the way a customer would, and run them.", "write-tests", BitIconName.TestBeaker, IsExample: true)
    ];

    public static Prompt Run => All[0];

    public static Prompt Workbench => All[1];

    /// <summary>The prompts whose skill <paramref name="projectDirectory"/> has; all of them when it has no skills folder.</summary>
    public static IReadOnlyList<Prompt> For(string projectDirectory)
    {
        var skills = Path.Combine(projectDirectory, ".github", "agents");

        if (Directory.Exists(skills) is false)
            return All;

        return [.. All.Where(prompt => File.Exists(Path.Combine(skills, $"{prompt.Skill}.agent.md")))];
    }
}
