# Dev tools

## Purpose

Whoever supports the app looks inside it while it runs: bit BevTools in the app itself, on the user's device or their Blazor Server circuit, and Dev MCP (`/dev-mcp`), which lets an AI agent read the running deployment (`connected-apps.md`).

## Requirements

- **One feature, `DevTools_Use`, opens both.** `/dev-mcp` needs it on a two-factor session (`connected-apps.md`). On Blazor Server outside Development, BevTools opens only for a user who holds it: the server process serves every user, and BevTools shows the circuit's server-side objects. In Development, in Blazor WebAssembly and in the native apps anyone may open it, since there it only ever shows the user's own process.
  - Acceptance: on Blazor Server outside Development, a global admin opens BevTools; a member without `DevTools_Use` gets a message that it isn't opened, and nothing of BevTools renders.
- **The App tab shows how the app runs, before anything else**, without asking the server: whether code is compiled at run time and whether it may be, whether the app was compiled ahead of time, whether it runs as a privileged process, and its garbage collector's mode where the runtime says. The renderer isn't repeated there: BevTools' Runtime tab shows it. Show more adds the server's report.

## Decisions

- **`DevTools_Use` keeps the value of the feature it renames** (`2.2`, Dev MCP's), so the groups and users who held it keep it.
- **BevTools on Blazor Server goes by its own `Authorize` callback** (`BevToolsLoaderOptions.AllowInMultiUserHost` and `Authorize`), which asks the user's features on every open, rather than hiding its buttons: BevTools also opens from Ctrl+Shift+D, from tapping the header and from an error, and it refuses every one of them the same way.

## Open questions
