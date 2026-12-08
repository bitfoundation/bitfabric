# bit for VS Code

For projects made with [bit Boilerplate](https://bitfabric.co): the first page you see when VS Code opens your project, and a view in the sidebar that stays with you.

- **Pick your AI.** GitHub Copilot, Claude Code, Codex and others, each the official extension by the company behind it, installed with one click.
- **Ask it.** Your project's first prompts, such as running the app, designing a page or putting it online, put into a new chat of your AI for you to read and send.
- **See your Workbench.** The pages your AI designs, the boards it makes and how its tasks are going, from every copy of the project running on your computer.

Everything runs on your computer. The pages come from bit, the command line tool that made the project, so they always match your project's version.

## Requirements

bit, which `bit new` and `bit setup` install with .NET. Without it, the extension offers to set it up.

## Telemetry

The extension sends nothing itself. Its pages are served by bit, which sends error reports by default, never names, paths or file contents, and follows VS Code's own telemetry setting: at `off`, nothing is sent. Turn bit's off for a project with "Help improve bit" on the bit tab, or `bit telemetry off --project`; [bit's README](https://github.com/bitfoundation/bitfabric/tree/main/src/Cli#telemetry) says what is sent.
