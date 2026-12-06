//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.AgentSkills;

/// <summary>A phase of ai-dlc, the skills it hands part of its work to, and whether the short track runs it too.</summary>
public sealed record AgentSkillsPhase(string Number, string Name, string What, string[] Skills, bool ShortTrack);

/// <summary>A file a skill is read from, and who reads it.</summary>
public sealed record AgentSkillsReader(string File, string ReadBy, string How);

/// <summary>
/// What the Available Agent Skills board shows, read from the skills themselves: their canonical files in `.github/agents`,
/// the stubs that point each AI tool at them and section 7 of AGENTS.md. Every project gets every skill, whatever its
/// options, so nothing here branches on one.
/// </summary>
public static class AgentSkillsFacts
{
    public const string SkillsFolder = ".github/agents";
    public const string AiDlcFile = ".github/agents/ai-dlc.agent.md";
    public const string ReviewFile = ".github/agents/review.agent.md";
    public const string DependencyUpdateFile = ".github/agents/dependency-update.agent.md";
    public const string TroubleshootFile = ".github/agents/troubleshoot.agent.md";
    public const string ClaudeStubFile = ".claude/skills/review/SKILL.md";
    public const string AgentsStubFile = ".agents/skills/review/SKILL.md";
    public const string GeminiStubFile = ".gemini/commands/review.toml";
    public const string AgentsFile = "AGENTS.md";
    public const string ClaudeFile = "CLAUDE.md";
    public const string GeminiFile = "GEMINI.md";

    public const string Tools = "GitHub Copilot, Claude Code, Cursor, Gemini, Codex, Junie, Windsurf and Antigravity";

    public static readonly GuideExcerpt Canonical = new(ReviewFile, """
        ---
        name: review
        description: Reviews code changes against this project's conventions - Bit.BlazorUI usage, theming, enhanced lifecycle methods, WrapHandled, Mapperly, OData, structured logging, nullable awareness, security and concurrency. Reports findings only and never modifies code.
        ---

        # Project Code Reviewer

        You are a code reviewer specialized in this project's conventions. ...
        Do **not** modify code. ...

        ## Scope

        Review the branch against the branch it goes into: `git diff origin/main...HEAD`, ...
        """, [2, 3]);

    public static readonly GuideExcerpt ClaudeStub = new(ClaudeStubFile, """
        ---
        name: review
        description: Reviews code changes against this project's conventions - ... Reports findings only and never modifies code. Use when the user asks to review changes, review a diff or PR, check code against project conventions, or says "run code review".
        context: fork
        ---

        Read `.github/agents/review.agent.md` (relative to the repository root) and follow it exactly.
        """, [3, 7]);

    public static readonly GuideExcerpt GeminiStub = new(GeminiStubFile, """"
        description = "Review changes against the project's conventions (Bit.BlazorUI, theming, lifecycle, Mapperly, OData, logging, security). Reports findings only - never modifies code."

        prompt = """
        Follow these instructions exactly:

        @{.github/agents/review.agent.md}

        Scope to review (defaults to the branch against origin/main if empty): {{args}}
        """
        """", [6, 8]);

    public static readonly GuideExcerpt AgentsRow = new(AgentsFile, """
        ## 7. Available Agent Skills

        | Skill | Read it when | Canonical file |
        | --- | --- | --- |
        | `review` | Reviewing a diff or PR against this project's conventions | `.github/agents/review.agent.md` |
        """, [5]);

    public static readonly GuideExcerpt ShortTrack = new(AiDlcFile, """
        - **Short track**: a bug whose right behavior is known, or a small change that stays inside one feature and adds
          no entity, API or page. A bug comes first as a test: ... see it fail the way the user saw the bug ..., and only
          then fix the cause and see the test pass ... Then run phases 5 and 7. ... there is no plan to approve.
        - **Full track**: everything else - a new feature, entity, API or page, a complex UI with no design behind it, a
          change across features, a migration, anything touching security, or a request that is unclear. Every phase,
          with the plan approved before any code.
        """, [1, 2, 4, 5, 6]);

    public static readonly GuideExcerpt TemplatePackages = new(DependencyUpdateFile, """
        2. The packages bit Boilerplate brought, the `Bit.*` packages included, don't move here. They move with the
           **template-diff** skill, together with the template, to the versions the release it moves to was tested with:
           the release's packages and the template's code move as one, so no project is the first to find a package
           version broken. ... The one exception is a security fix (step 4).
        """, [1, 2]);

    /// <summary>ai-dlc's phases, from its own file, and the skills each one hands part of its work to.</summary>
    public static readonly AgentSkillsPhase[] Phases =
    [
        new("0", "Before phase 1", "full track: Progress task, release check, branch", ["workbench"], false),
        new("1", "Requirements", "questions, acceptance criteria, specs/", [], false),
        new("2", "Plan", "tasks in specs/changes/, approved by you", ["scaffold-entity"], false),
        new("3", "Design", "pages agreed on before they are built", ["workbench"], false),
        new("4", "Implementation", "one task at a time, the app running", ["run-app", "write-tests"], false),
        new("5", "Validation", "build, tests, review, the running app", ["write-tests", "review", "run-app"], true),
        new("6", "Troubleshooting", "reproduce with a test, then fix; troubleshoot when seen in Test or Production", ["write-tests", "troubleshoot"], true),
        new("7", "Delivery", "texts to resx, pull request; deploy sets up Test and Production if there are none", ["localize-strings", "deploy"], true)
    ];

    /// <summary>Where a skill is read from: one file of its own, and three stubs that only point each tool at it.</summary>
    public static readonly AgentSkillsReader[] Readers =
    [
        new(".agents/skills/<name>/SKILL.md", "Copilot, Cursor, Codex, Junie, Windsurf, Antigravity, Gemini CLI", "found natively, run as /<name>"),
        new(".claude/skills/<name>/SKILL.md", "Claude Code", "the only folder it discovers skills in"),
        new(".gemini/commands/<name>.toml", "Gemini CLI, Gemini Code Assist", "a command, so /<name> always works"),
        new("AGENTS.md section 7", "every agent", "the list, for a tool that reads none of these")
    ];

    public static readonly BoardSource[] Sources =
    [
        new(SkillsFolder),
        new(AiDlcFile),
        new(ReviewFile),
        new(DependencyUpdateFile),
        new(TroubleshootFile),
        new(".github/agents/scaffold-entity.agent.md"),
        new(".github/agents/localize-strings.agent.md"),
        new(".github/agents/template-diff.agent.md"),
        new(".github/agents/deploy.agent.md"),
        new(AgentsStubFile),
        new(ClaudeStubFile),
        new(GeminiStubFile),
        new(AgentsFile),
        new(ClaudeFile),
        new(GeminiFile),
        new("Agent Skills", "https://agentskills.io")
    ];
}
