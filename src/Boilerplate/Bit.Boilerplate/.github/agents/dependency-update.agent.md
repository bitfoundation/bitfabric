---
name: dependency-update
description: Updates this project's dependencies - NuGet packages and MSBuild SDKs, npm packages, GitHub Actions and the .NET SDK - to their newest versions with bit outdated, keeps the versions held back on purpose in .github/dependency-holds.md, and reports each change with what it breaks. A newer bit Boilerplate or .NET version is template-diff's. Use when the user asks to update dependencies, packages or versions, to refresh the workflows' actions, or says "run dependency-update".
---

# Dependency update

Work on a branch of its own, the way the **ai-dlc** skill (`.github/agents/ai-dlc.agent.md`) says.

1. Run `bit outdated` in the project's folder. It lists every pin with a newer version, with its file and line, and the
   rows of `.github/dependency-holds.md` it covers as held, with why.
2. Check each hold's reason. When it's gone, such as the issue it names fixed or the release it waits for out, delete its
   row: the pin is then outdated like the others.
3. Move each outdated pin to the version `bit outdated` names, and every version that must equal it, such as the EF
   Core tool's in the workflows and docs, the Aspire SDK on the AppHost's first line, or an action's `# vX.Y.Z` next to
   its commit SHA (`gh api repos/<owner>/<repo>/git/ref/tags/<tag>`). Read each release's notes for what breaks.
   - A stable pin goes to the newest stable release, whether that is a patch, a minor or a major.
   - A pin on a prerelease goes to the newest prerelease until a stable newer than it is out, then to that stable.
   - The `Bit.*` packages go to the newest version bit Fabric's release notes list, a prerelease included, all of them
     to the same one: `bit outdated` reads that list, and so does the `bitfabric-public` MCP server's
     `GetBitFabricReleases` tool. Never take a newer `Bit.*` version from NuGet alone: bit Fabric leaves a version that
     has a problem out of its list. When that version is newer than the one `bit.json` records, say that the
     **template-diff** skill brings the rest of that release, the template's own changes and `bit.json`, and offer it.
4. Run `npm install` where a `package.json` changed, then `bit check --all-tests`.
5. A version that breaks the build or a test, and can't be fixed here, stays: add its row to
   `.github/dependency-holds.md` with the version it stays on (its major, to keep taking its fixes) and why, naming the
   error or the issue. A hold stands only on that evidence: every run checks each row again (step 2), and a row that
   names neither an error nor an issue goes.
6. Report what moved (from, to, and what its notes say matters), what is held and why, and what you couldn't check, then
   commit and open the pull request the way **ai-dlc** says.
