# Blind Spots

Find what your app is missing before your users do.

Blind Spots is a free skill your own AI agent runs on your project. It checks the code against nearly 500 features production apps need, from two-step sign-in and backups to push notifications, audit logs and GDPR rights. Then it shows you, in one page on your own computer, what is missing, what to close first and what only you can check.

- **Any project:** any language or stack, whether it was written by hand, built with an AI agent or exported from a hosted builder.
- **Private:** your own AI reads your code. The skill sends nothing anywhere: no telemetry, no upload, no API call of its own. It only reads, and the report is one HTML file that loads nothing from the internet.
- **Weighted:** every feature has a weight from 1 to 5, so what hurts most comes first.

How to install and run it, for each agent: **[bitfabric.co/blind-spots](https://bitfabric.co/blind-spots)**.

## Install

Put the three files below in a `blind-spots` folder where your agent reads skills:

- **Claude Code:** `.claude/skills/blind-spots`
- **Codex, GitHub Copilot, Cursor, Gemini CLI, Antigravity, Junie and Devin:** `.agents/skills/blind-spots`

Or ask your agent:

> Install the Blind Spots skill from https://github.com/bitfoundation/bitfabric/tree/main/skills/blind-spots: put its files in a blind-spots folder where you read your skills.

Then open your project in your agent and tell it: `run blind-spots`.

## Files

- [SKILL.md](SKILL.md): what your agent does, step by step.
- [FEATURES.md](FEATURES.md): the checklist, by group, with each feature's weight and whether the code can show it.
- [REPORT-TEMPLATE.html](REPORT-TEMPLATE.html): the report your agent fills in and opens in your browser.
