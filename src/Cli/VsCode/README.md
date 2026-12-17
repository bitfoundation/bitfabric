# bit for VS Code

For projects made with [bit Fabric](https://bitfabric.co): the first page you see when VS Code opens your project, and a view in the sidebar that stays with you.

- **Pick your AI.** GitHub Copilot, Claude Code, Codex and others, each the official extension by the company behind it, installed with one click. Or your own model through Copilot: an API key from any AI provider, or a model that runs on your computer.
- **Your Workbench.** The pages your AI designs, the boards it makes and how its tasks are going, in one list you can search, from every copy of the project on your computer and every branch, even one only on GitHub that no folder has checked out.
- **Ask your AI.** Examples to get started, such as running the app, adding a feature or putting it online, each with the conversation that follows. Ask opens your AI's chat, and you write it there in your own words: bit never sees that chat or types in it. Or write whatever you want, in your own language.
- **Settings.** VS Code's language, theme and size, and the language of these pages: English, Arabic, Danish, German, Spanish, Persian, French, Hindi, Dutch, Swedish or Chinese.

Everything runs on your computer. The pages come from bit, the command line tool that made the project, so they always match your project's version.

## Requirements

bit, which `bit new` and `bit setup` install with .NET. Without it, the extension offers to set it up.

## Telemetry

The extension sends nothing itself. Its pages are served by bit, which sends error reports and the options you pick by default, never names, paths or file contents, and follows VS Code's own telemetry setting: at `off`, every bit command on this computer, in a terminal too, sends only a failed run's error report. Turn bit's off for a project with "Send bit's reports" under Settings on the bit tab, or `bit telemetry off --project`; [bit's README](https://github.com/bitfoundation/bitfabric/tree/main/src/Cli#telemetry) says what is sent.
