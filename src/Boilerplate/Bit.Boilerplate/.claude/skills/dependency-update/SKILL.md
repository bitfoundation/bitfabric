---
name: dependency-update
description: Updates this project's own dependencies - NuGet packages and MSBuild SDKs, npm packages, GitHub Actions and the .NET SDK - to their newest versions published at least a week ago, with bit outdated, tries again every version newer than the one that failed, moves past any version NuGet reports as vulnerable, and reports each change with what it breaks. The packages bit Boilerplate brought, and a newer bit Boilerplate or .NET version, are template-diff's. Use when the user asks to update dependencies, packages or versions, to refresh the workflows' actions, or says "run dependency-update".
---

Read `.github/agents/dependency-update.agent.md` (relative to the repository root) and follow it exactly.
