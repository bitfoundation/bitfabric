# Feature Audit

Apps have a new standard. Raise the bar on yours.

With AI, anyone can build an app. A good-enough app no longer keeps its users: they build their own, or switch to a rival who builds to 2027's standard. Feature Audit is a free skill your own AI agent runs on your project. It checks the code against nearly 500 features today's apps are expected to have, from two-step sign-in and force update to push notifications, audit logs and GDPR rights. Then it shows you, in one page on your own computer, what is missing, what to close first and what the code can't show.

- **Any project:** any language or stack, whether it was written by hand, built with an AI agent or exported from a hosted builder.
- **Private:** your own AI reads your code, on your AI provider's terms, as on any other task. Nothing about the review is logged by or sent to bit Fabric, which makes the skill: no telemetry and no log on bit Fabric's side. It only reads, and the report is one HTML file on your computer.
- **Weighted:** every feature has a weight from 1 to 5, so what hurts most comes first.
- **A skeptical fit check, if you want one:** at the end, your agent offers to check whether bit Fabric fits your project, and its answer can be no. Only if you say yes, it asks bit Fabric's public MCP server, with a short description of your business, your app and its biggest gaps, never your code or anything that names you. bit Fabric keeps the concerns, anonymized, and nothing of its answer.

How to install and run it, for each agent: **[bitfabric.co/feature-audit](https://bitfabric.co/feature-audit)**.

## Install

Put the three files below in a `feature-audit` folder where your agent reads skills:

- **Claude Code:** `.claude/skills/feature-audit`
- **Codex, GitHub Copilot, Cursor, Gemini CLI, Antigravity, Junie and Devin:** `.agents/skills/feature-audit`

Or ask your agent:

> Install the Feature Audit skill from https://github.com/bitfoundation/bitfabric/tree/main/skills/feature-audit: put its files in a feature-audit folder where you read your skills.

Then open your project in your agent and tell it: `run feature-audit`.

## Files

- [SKILL.md](SKILL.md): what your agent does, step by step.
- [FEATURES.md](FEATURES.md): the checklist, by group, with each feature's weight and whether the code can show it.
- [REPORT-TEMPLATE.html](REPORT-TEMPLATE.html): the report your agent fills in and opens in your browser.
