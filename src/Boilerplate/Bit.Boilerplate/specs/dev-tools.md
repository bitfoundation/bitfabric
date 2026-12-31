# Dev tools

## Purpose

Whoever supports the app looks inside it while it runs: bit BevTools in the app itself, on the user's device or their Blazor Server circuit, and Dev MCP (`/dev-mcp`), which lets an AI agent read the running deployment (`connected-apps.md`).

## Requirements

- **One feature, `DevTools_Use`, opens both.** `/dev-mcp` needs it on a two-factor session, and elevated access of the app's own session (`connected-apps.md`). On Blazor Server outside Development, BevTools opens only for a user who holds it: the server process serves every user, and BevTools shows the circuit's server-side objects. In Development, in Blazor WebAssembly and in the native apps anyone may open it, since there it only ever shows the user's own process.
  - Acceptance: on Blazor Server outside Development, a global admin opens BevTools; a member without `DevTools_Use` gets a message that it isn't opened, and nothing of BevTools renders.
- **Dev MCP never reads a secret column.** A column of the app's own that holds a key, a token or a password gets `[AuditSecret]`, which keeps its value out of the activity log too. A query or an aggregate that takes longer than 15 seconds is stopped and says so.
- **Dev MCP answers what was asked and no more**, since every answer is paid for and stays in the agent's conversation: the schema without a name lists the tables, and with one describes it; a list of background jobs leaves out their arguments, which one job shows; the JSON isn't indented. A page of rows says whether more follow. An enum is its name, a linked entity's column can be read along, and a filter finds a part of a text with `Contains`, `StartsWith` and `EndsWith`.
- **Nothing of BevTools is downloaded or runs until someone opens it**, in every environment and on every platform: the app starts without its assemblies, script, styles, services and keyboard shortcut. Seven taps on the header's empty space, the error page's Diagnostic button and `App.showDevTools()` open it, and the first of them loads it.
  - Acceptance: a visit that never opens BevTools requests no file of it; the seventh tap downloads it and shows the App tab.
  - What the app logged from its start shows on BevTools' Timeline panel, which the error page's button opens on the errors, since a support session opens BevTools after the problem.
- **The App tab shows how the app runs, before anything else**, without asking the server: whether code is compiled at run time and whether it may be, whether the app was compiled ahead of time, whether it runs as a privileged process, and its garbage collector's mode where the runtime says. The renderer isn't repeated there: BevTools' Runtime tab shows it. Show more adds the server's report.
<!--#if (multitenant == true)-->
  - It names the tenant the app shows, and the server's report the tenant the server answers with, over http and over SignalR, so a member who gets another tenant's look or data can tell which of them has it wrong.
<!--#endif-->

## Decisions

- **`DevTools_Use` keeps the value of the feature it renames** (`2.2`, Dev MCP's), so the groups and users who held it keep it.
- **On Blazor Server `AppDevTools` asks the user's features on every open**, rather than hiding its buttons: every way of opening BevTools goes through it, so it refuses every one of them the same way.
- **BevTools is attached to the running app (`BitBevTools.Attach`), never registered at startup**, Development included, so it costs an app nothing until it's opened. What it gives up: its panels don't know what happened before it opened, except the logs above and, outside a Production browser, Belemetry's timeline in the Support panel; the Services panel is empty, since the app's service registrations are gone by then; and Network shows only the calls of the app's own `HttpClient`, not those of a client from `IHttpClientFactory`.

## Open questions
