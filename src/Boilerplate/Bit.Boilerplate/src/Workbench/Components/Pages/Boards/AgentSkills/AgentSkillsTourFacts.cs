//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.AgentSkills;

/// <summary>
/// The project's Agent Skills, stop by stop: what a skill is and how an agent picks one, ai-dlc and the skills its phases
/// use, then the rest by the kind of work they do, and where a skill lives. Read from the skills' own files.
/// </summary>
public static class AgentSkillsTourFacts
{
    public static readonly GuideStop What = new("what", "Skills", BitIconName.Library, "A skill is a playbook",
        "For a kind of task, the AI coding agent follows the project's skill instead of improvising it.",
        [
            new GuideText($"A skill is one Markdown file that says how this project does a kind of task: which files to touch, which commands to run, what to check and when to stop and ask you. The project ships sixteen, and they work the same in {AgentSkillsFacts.Tools}."),
            new GuideText("You run one in any of three ways:"),
            new GuideTable(["You", "What happens"],
            [
                ["type `/<skill-name>` and the task, like `/review`", "the agent reads that skill and follows it"],
                ["just describe the task", "the agent sees which skill's description matches, and loads it on its own"],
                ["pick `@<name>` in Visual Studio's agent picker", "the same skill, from its own file"]
            ]),
            new GuideVisual(AgentSkillsVisuals.Pick),
            new GuideText("At the start of a session the agent knows each skill's name and its one-line `description`, nothing more. The rest of the file is read only when a task matches, so a long skill costs nothing until it is used, and a skill is only as findable as its description."),
            new GuideCallout(false, "One lifecycle, many recipes", "A skill for one kind of task says where it runs inside `ai-dlc` (next stop) and adds only what its kind of work needs. The branch, the Progress task, the tests, the review, the commits and the pull request are `ai-dlc`'s, and no other skill repeats them.")
        ],
        new("describe", "You type \"cover the order cancellation rules with tests\", with no slash. What does the agent do?",
        [
            new("loads", "It loads write-tests, whose description matches, and follows it", true, "Every skill's description is known from the start; a task that matches one loads it."),
            new("none", "Nothing special: a skill only runs when you type /write-tests", false, "The slash is a shortcut, not the only way in; describing the task is enough."),
            new("readall", "It reads every skill file first, then picks one", false, "Only the descriptions are loaded up front; a skill's body is read once it is picked.")
        ]));

    public static readonly GuideStop AiDlc = new("ai-dlc", "ai-dlc", BitIconName.Flow, "ai-dlc: the lifecycle around every change",
        "Any task beyond a small, obvious edit goes through it, sized to the task; the agent picks it on its own.",
        [
            new GuideText("`ai-dlc` takes a task from what you asked to a pull request: requirements, a plan, the design, the code, its tests and the review. Example: `/ai-dlc add a customer feedback feature`, though you rarely need the slash."),
            new GuideText("It first sizes the work, and says in one line which track it takes:"),
            new GuideCode(AgentSkillsFacts.ShortTrack),
            new GuideList(
                "Short track: no plan to approve. A bug becomes a failing test first, so it can't come back unnoticed, then the fix; a small change gets its test too; then validation and delivery.",
                "Full track: your approval of the plan comes before any code. Before its first question it takes three steps: its task on the Workbench's Progress page (the Workbench, `src/Workbench`, is the project's app for designing pages and following long tasks, where this board lives too), a check for a newer bit platform release (`bit update --check`), and a branch of its own in its own worktree (`bit worktree add <branch>`).",
                "A short-track task that turns out bigger - a migration, behavior someone relies on, security, more than one feature - moves to the full track, and the agent stops to ask."),
            new GuideVisual(AgentSkillsVisuals.Map),
            new GuideText("`port`, `rebrand`, `landing-page`, `bitify-ui`, `template-diff` and `scaffold-entity` run inside it, and so does `troubleshoot` once it has found a cause. `template-diff` is the one exception: its change always gets a branch and a pull request of its own, so it is reviewed as one change with nothing else mixed in."),
            new GuideCallout(false, "A merge deploys nothing", "Every task ends at its pull request, merged into `main` on your go-ahead. Test is deployed when you ask to see a change there, and Production when you tag a version on `main` (`v<Version>`).")
        ],
        new("bug", "You report a bug whose right behavior is obvious. What does ai-dlc do before it changes the code?",
        [
            new("test", "Writes a test that fails the way you saw the bug", true, "That's the short track: the failing test proves the cause, then proves the fix, then keeps it fixed."),
            new("plan", "Writes a plan and waits for your approval", false, "Only the full track has a plan to approve; a known bug takes the short track."),
            new("fix", "Nothing: it fixes the line and runs the build", false, "A fix without a test that first failed can't show it fixed the real cause.")
        ]));

    public static readonly GuideStop Build = new("build", "Build", BitIconName.Build, "Building a feature: scaffold, test, run, review",
        "The skills ai-dlc's phases call while a feature is made; each can be run on its own too.",
        [
            new GuideTable(["Skill", "Use it when"],
            [
                ["`scaffold-entity`", "a new CRUD entity whose fields, rules and screens are settled. Example: `/scaffold-entity Product with Name, Price and CategoryId`"],
                ["`write-tests`", "a change needs a test, or a test fails and the reason isn't obvious. Example: `/write-tests cover the order cancellation rules`"],
                ["`run-app`", "you want to see a change in the running app, on the web, Windows, Android or Linux. Example: `/run-app and show me the orders page on a phone`"],
                ["`review`", "before a pull request: the branch's changes against the project's conventions. Example: `/review`"],
                ["`add-library`", "a feature needs a library, an SDK or code in another language, and where it runs - the server, the web app or the native apps - matters. Example: `/add-library make invoices as PDF`"]
            ]),
            new GuideList(
                "`scaffold-entity` builds every layer at once: the entity, its EF Core configuration and migration, the DTO, the Mapperly mapper, the controller and its shared interface, the pages, the navigation, the permission and the tests. It is a recipe, not a lifecycle: under ai-dlc its steps become tasks of the plan.",
                "`write-tests` picks the kind of test a change needs - an integration test through the app's api clients, a UI test in a real browser, a bUnit test or a plain unit test - and first runs the tests once, so a failure that was already there isn't blamed on the change.",
                "`run-app` waits until the app is ready, signs in with the seeded account, drives the web app, and the Windows and Android apps through their WebView's remote debugging, runs the Linux app, and reads the browser console, the server's logs and the emails the app sends. The Workbench is `workbench`'s.",
                "`review` compares the branch with `main` (`git diff origin/main...HEAD`), or a pull request's diff, and reports findings with their file and line. It never changes code. In Claude Code it runs in a context of its own (`context: fork` in its stub).")
        ],
        new("fields", "You need a Product entity, but its fields and screens aren't decided yet. Where do you start?",
        [
            new("aidlc", "ai-dlc: settle the requirements first, then scaffold-entity builds it", true, "scaffold-entity needs the fields, rules and screens settled; a new feature starts with ai-dlc, whose plan then calls it."),
            new("scaffold", "/scaffold-entity Product, and change the fields later", false, "It builds every layer from the fields, migration included; changing them later redoes all of that."),
            new("review", "/review, to see what a Product needs", false, "review reads changes that exist; it doesn't decide what a feature should be.")
        ]));

    public static readonly GuideStop Ui = new("ui", "Pages and words", BitIconName.Design, "Pages, looks and words",
        "Designing before building, showing instead of telling, and the app's look and texts.",
        [
            new GuideTable(["Skill", "Use it when"],
            [
                ["`workbench`", "a new page, or a complex UI with no design yet, should be designed and agreed on before the app builds it. Example: `/workbench design an order history page`"],
                ["`boards`", "something is easier to see than to read: options side by side, how the project is deployed, a plan or a report. Example: `/boards compare the payment providers we could use`"],
                ["`bitify-ui`", "a page uses raw HTML and CSS that should become Bit.BlazorUI components and theme-aware styles. Example: `/bitify-ui UserProfile.razor`"],
                ["`localize-strings`", "text written as `Localizer[\"...\"]` literals should move into `AppStrings.resx` and get translated, usually before a push. Example: `/localize-strings Dashboard.razor`"],
                ["`rebrand`", "the app should look like a brand, a site, a Figma file or a mood. Example: `/rebrand to match our new brand guide`"],
                ["`landing-page`", "the landing page should change: make a sample the home page, launch it, its pages, texts, look, chat, waitlist or store links. Example: `/landing-page make the e-commerce sample our home page`"]
            ]),
            new GuideList(
                "`workbench` runs the page on sample data with the app's own components and theme, on every device, theme, language and data state, and makes the App Store, Google Play and Microsoft Store screenshots. It is also the Progress page where a long task shows its steps and asks you what it needs.",
                "`boards` builds a page in the Workbench's Boards section, visual first and in few words, and gives you its address instead of a long answer. This guide is one.",
                "`bitify-ui` changes one page's markup and styles, never what it does; `rebrand` re-skins the whole app - colors, fonts, logo, home page and navigation, in light and dark.",
                "`landing-page` works on `src/LandingPage`, a site apart from the app."),
            new GuideText("New text is written as a literal, `Localizer[\"Welcome back {0}!\", name]`, because a change to a `.resx` file isn't hot reloaded: the running app has to restart. `localize-strings` later moves those literals into `AppStrings.resx`, switches the call sites to `nameof(AppStrings.Key)` and fills in every other language the project ships.")
        ],
        new("push", "You added three pages with Localizer[\"...\"] literals and are about to push. What's left?",
        [
            new("run", "Run localize-strings, so they move into AppStrings.resx with their translations", true, "That's when it runs: when you ask, or when the changes are about to be pushed."),
            new("nothing", "Nothing: the localizer translates literal text by itself", false, "A literal is a key with no entry yet; every language shows the English until it is in the resx files."),
            new("byhand", "Add the English keys to AppStrings.resx by hand", false, "That leaves the call sites on literals and the other languages empty; the skill does all three.")
        ]));

    public static readonly GuideStop KeepUp = new("keep-up", "Keep up", BitIconName.SyncFolder, "Bringing in and keeping up",
        "Another app's features, a newer template or .NET, and the project's own packages.",
        [
            new GuideTable(["Skill", "Use it when"],
            [
                ["`port`", "an existing app, in any language or with no source left, should be rebuilt on this project with the same features. Example: `/port our old Xamarin point of sale`"],
                ["`template-diff`", "a newer template version is out, the project moves to another .NET version, or it needs a template feature it was created without, or drops one it has. Example: `/template-diff add Sentry`"],
                ["`dependency-update`", "the project's own packages, actions or the .NET SDK have newer versions. Example: `/dependency-update`"]
            ]),
            new GuideList(
                "`port` rebuilds behavior, not code: from the source's code, the running app, its screens and manuals or its database, each feature gets a spec first, and it proves feature parity at the end.",
                "`template-diff` keeps your team's own work while it brings the template's change, and gets a branch and a pull request of its own.",
                "`dependency-update` runs `bit outdated`, moves each pin straight to the newest version, skips only a version that failed (a row in `.github/dependency-holds.md`, with why) and tries the next one again, and always moves past a version NuGet reports as vulnerable."),
            new GuideText("The two split the packages between them:"),
            new GuideCode(AgentSkillsFacts.TemplatePackages)
        ],
        new("blazorui", "A newer Bit.BlazorUI is out and bit outdated lists it. Which skill moves it?",
        [
            new("diff", "template-diff, with the template release it was tested with", true, "The template brought it, so it moves with the template's code, not ahead of it."),
            new("deps", "dependency-update, like any other NuGet package", false, "dependency-update leaves the packages the template brought to template-diff, unless a version is vulnerable."),
            new("byhand", "Edit its version by hand in Directory.Packages.props", false, "Then the project is the first to run that version against code it wasn't tested with.")
        ]));

    public static readonly GuideStop Live = new("live", "Live", BitIconName.Rocket, "Live: deploy and troubleshoot",
        "Putting the app on your own server, and finding what went wrong once it's there.",
        [
            new GuideTable(["Skill", "Use it when"],
            [
                ["`deploy`", "the project goes live for the first time, or needs a new environment, server or domain. Example: `/deploy to my Ubuntu VM`"],
                ["`troubleshoot`", "something is wrong or slow in Test or Production: an error, wrong data, a failed background job, a slow website. Example: `/troubleshoot confirmation emails stopped arriving`"]
            ]),
            new GuideList(
                "`deploy` puts the app on your own Linux VM with Docker and a self-hosted GitHub Actions runner, builds its images on GitHub into GitHub Container Registry, stores each external service's keys as GitHub environment secrets, and serves your domain through a free Cloudflare Tunnel or through Caddy. Test deploys from a `test-<commit>` tag you push, Production from a version tag on `main`, `v<Version>`.",
                "`troubleshoot` reads the code that environment runs - the commit of its tag, not your working tree - and its state through `dev-mcp-test` or `dev-mcp-production`, the deployed app's read-only MCP server for agents, and reproduces the cause before anything changes. The fix is then ai-dlc's.",
                "A bug you hit on your own branch while you build isn't `troubleshoot`'s: it is ai-dlc's phase 6.")
        ],
        new("emails", "Confirmation emails stopped arriving in Production. What does troubleshoot read first?",
        [
            new("prod", "The code at Production's version tag, and Production's own logs and jobs", true, "The cause is in what Production runs and holds; your branch may already differ from it."),
            new("branch", "Your current branch, to fix the email code", false, "Your working tree isn't what Production runs; a change not deployed yet could pass for the cause."),
            new("local", "The emails in your local app's inbox", false, "The local app never sent Production's emails; only Production's state shows why they stopped.")
        ]));

    public static readonly GuideStop Files = new("files", "Where they live", BitIconName.FolderOpen, "Where a skill lives, and adding one",
        "One file per skill; three stubs only point each tool at it.",
        [
            new GuideText("Each skill is one file, `.github/agents/<name>.agent.md`, and that is the file you edit. The others only point a tool at it:"),
            new GuideVisual(AgentSkillsVisuals.Files),
            new GuideCode(AgentSkillsFacts.Canonical),
            new GuideText("A stub is the skill's frontmatter and one line that sends the tool to the canonical file. Claude Code's and the shared `.agents/skills` one have the same content: the canonical `name` and `description`, with a \"Use when ...\" sentence added to the description. Gemini's is a command, with a shorter description of its own, that pulls the canonical file in:"),
            new GuideCode(AgentSkillsFacts.ClaudeStub),
            new GuideCode(AgentSkillsFacts.GeminiStub),
            new GuideText("Whatever a stub's prompt says, the canonical file decides how the skill works: `review` reads the branch against `main`."),
            new GuideCallout(true, "Never write rules into a stub", "A rule in a stub's body reaches one tool only, and the next change to the canonical file never reaches it. Edit `.github/agents/<name>.agent.md`, and keep only the stubs' frontmatter in step with it."),
            new GuideText("Adding a skill, worked once:"),
            new GuideList(
                "Write `.github/agents/<name>.agent.md`: its `name` and `description` frontmatter, then the playbook itself - the steps, the commands, what to check and when to ask. It is the one file every tool ends up reading.",
                "Add its three stubs, `.agents/skills/<name>/SKILL.md`, `.claude/skills/<name>/SKILL.md` and `.gemini/commands/<name>.toml`, copied from another skill's with the name, the description and the path changed, so each tool finds it.",
                "Add its row to section 7 of `AGENTS.md`, so a tool that reads none of those folders still knows it exists."),
            new GuideCode(AgentSkillsFacts.AgentsRow),
            new GuideCallout(false, "The description decides", "The agent loads a skill from its `description` alone, so say there when to use it: the stubs end theirs with a \"Use when ...\" sentence that names the words a user would type, and the row in `AGENTS.md` says it in a line.")
        ],
        new("stub", "You changed review's rules in .claude/skills/review/SKILL.md. Claude Code follows them; Copilot and Gemini don't. Why?",
        [
            new("canonical", "The rules belong in .github/agents/review.agent.md, which every stub points to", true, "A stub only points its own tool at the canonical file; what you write in it stays with that tool."),
            new("restart", "Copilot and Gemini need a restart to pick up the change", false, "They never read that file; Copilot and Gemini read their own stubs, which point at the canonical one."),
            new("agentsmd", "The rules must also be copied into AGENTS.md section 7", false, "Section 7 lists the skills and when to read them; a skill's rules live in its own file.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [What, AiDlc, Build, Ui, KeepUp, Live, Files];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Library, "A skill is the project's playbook for a kind of task; run it with /<skill-name>, or just describe the task."),
        new(BitIconName.Flow, "ai-dlc wraps every change beyond a small edit: a test first for a known bug, a plan you approve before any code for anything bigger."),
        new(BitIconName.Build, "scaffold-entity, write-tests, run-app and review are the steps a feature goes through; add-library brings in a library it needs."),
        new(BitIconName.Design, "workbench designs pages, boards shows things, bitify-ui and rebrand restyle, localize-strings moves texts into resx, landing-page changes the landing site."),
        new(BitIconName.SyncFolder, "port rebuilds another app here; template-diff moves the template and its packages; dependency-update moves the rest."),
        new(BitIconName.Rocket, "deploy puts it on your server; troubleshoot finds a problem from the code and state of Test or Production."),
        new(BitIconName.FolderOpen, "Edit only .github/agents/<name>.agent.md; a new skill also needs three stubs and a row in AGENTS.md section 7.")
    ];
}
