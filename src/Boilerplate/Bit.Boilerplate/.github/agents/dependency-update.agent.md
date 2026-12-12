---
name: dependency-update
description: Updates this project's own dependencies - NuGet packages and MSBuild SDKs, npm packages, GitHub Actions and the .NET SDK - to their newest versions published at least a week ago, with bit outdated, tries again every version newer than the one that failed, moves past any version NuGet reports as vulnerable, and reports each change with what it breaks. The packages bit Boilerplate brought, and a newer bit Boilerplate or .NET version, are template-diff's. Use when the user asks to update dependencies, packages or versions, to refresh the workflows' actions, or says "run dependency-update".
---

# Dependency update

Work on a branch of its own, the way the **ai-dlc** skill (`.github/agents/ai-dlc.agent.md`) says. The goal is a project
on the newest version of everything it uses, as far as each one works.

1. Run `bit outdated` in the project's folder. It lists every pin with a newer version, with its file and line, the rows
   of `.github/dependency-holds.md` that cover a version, with why, and the packages bit Boilerplate brought, with the
   version the project's bit Boilerplate release (`bit.json`) caps each one at for the project's .NET version.
2. The packages bit Boilerplate brought, the `Bit.*` packages included, don't move here. They move with the
   **template-diff** skill, together with the template, to the versions the release it moves to was tested with: the
   release's packages and the template's code move as one, so no project is the first to find a package version broken.
   When `bit outdated` shows one capped below a newer version, say that template-diff brings it with the newer release,
   and offer it. The one exception is a security fix (step 4).
3. Move each of the project's own pins to the newest version published at least a week ago, straight there, and every
   version that must equal it, such as the EF Core tool's in the workflows and docs, or an action's `# vX.Y.Z` next to
   its commit SHA (`gh api repos/<owner>/<repo>/git/ref/tags/<tag>`). Read each release's notes for what breaks.
   - A stable pin goes to the newest stable release, whether that is a patch, a minor or a major, never one major at a
     time: 13.0.1, with 13.0.2 and 14.0.0 out, goes to 14.0.0.
   - A pin on a prerelease goes to the newest prerelease until a stable newer than it is out, then to the newest stable:
     2.0.0-beta.4, with 2.0.0 and 2.1.0 out, goes to 2.1.0.
   - A version published less than seven days ago waits for a later run: one published from a maintainer's stolen token
     is mostly found and removed by then. bit outdated lists it as too new, the project's `.npmrc` files set
     `min-release-age=7`, so npm 11.10 and newer pick the same (update npm first, to its newest version a week old: `npm view npm time`), and
     `ignore-scripts=true`, so no package runs code while it installs, and its `nuget.config` sets
     `minPublishAgeHours="168"`, so `dotnet package add` and `update` pick the same from the .NET 11 SDK on.
   - A version a row of `.github/dependency-holds.md` names is skipped, and only that one: a newer version than the one
     that failed is tried again.
   - Before trying a version, look at the frameworks it supports (its nuget.org page lists them). One with nothing for
     the project's .NET version is skipped without a build, and the newest one that has it is tried instead.
4. A version NuGet reports as vulnerable (NU1901 to NU1904 in a restore, or `dotnet list package --vulnerable
   --include-transitive`) or `npm audit` is moved past even where the cap, a hold or the week would keep it: to the lowest
   version they don't report, a transitive NuGet one by pinning it directly, and an npm one too new for the `.npmrc` by
   itself, `npm install <package>@<version> --min-release-age=0`, so only it and the dependencies it needs come in younger than a week. Say it in the report as a security fix. A warning on a package whose
   DLL the .NET shared framework also carries, such as `System.Security.Cryptography.Pkcs`, is noise: the framework's
   copy is the one that runs, so check `bin` before adding a reference.
5. Run `npm install` where a `package.json` changed, then `bit check --all-tests`.
6. A version that breaks the build or a test, and can't be fixed here, stays out: keep the pin on the version before it
   and add a row to `.github/dependency-holds.md` (`| Package | Skip | In | Why |`): that one version in `Skip`, in `In`
   the folder or the .NET version (`net10.0`) it failed on, or nothing for all of them, and the error or the issue in
   `Why`. A vulnerable version is never skipped. The next run tries the next version again; once the pin is past the version a row names,
   delete the row. A row that names neither an error nor an issue goes.
7. Report what moved (from, to, and what its notes say matters), what was skipped and why, the security fixes, the
   packages template-diff would bring, and what you couldn't check, then commit and open the pull request the way
   **ai-dlc** says.
