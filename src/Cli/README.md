# bit CLI

Create [bit Fabric](https://bitfabric.co) projects that are ready to run on Windows, macOS and Linux, translate `.resx` files with an LLM, decode stack traces minified by Bit.Minifier, and write the profiles that compile Blazor WebAssembly apps ahead of time.

```bash
dotnet tool install --global Bit.Cli --version 12.0.0-pre-04
bit new MyApp
```

Or run it without installing anything:

```bash
dnx Bit.Cli --version 12.0.0-pre-04 -- new MyApp
```

It needs a .NET 10 SDK or later. `dnx` asks once before it downloads the package.

## bit new

`bit new` creates a project from [bit Boilerplate](https://bitfabric.co) and gets it ready, so the first run works:

1. Takes the project name and options from its arguments. The [create project page](https://bitfabric.co/new) builds the whole command. A name that is also the name of a type in bit Boilerplate's code, like `App` or `Program`, is refused, because its namespace would hide that type and the project wouldn't build. When a newer bit is out, the run continues with it, see [Staying up to date](#staying-up-to-date).
2. Checks this machine, lists what the project needs and is missing, and installs what you tick: the .NET SDK the template's `global.json` pins, nuget.org as a package source when it's missing or disabled, Node.js, a container runtime that is free for commercial use (Podman on Windows, Colima with the docker CLI on macOS, Docker Engine on Linux; a Docker you already have is used as it is), WSL and the Windows Virtual Machine Platform that Podman runs on, Git, the Aspire CLI, the HTTPS development certificate, VS Code, the GitHub CLI when you ask for a GitHub repository, bit's own cloudflared, which `bit share` runs, so the first link takes seconds rather than a download, Windows long paths, and for native apps the Windows Hypervisor Platform the Android emulator uses and Windows developer mode, plus, on Linux with the Linux app, the GTK 4, WebKitGTK 6.0, libsecret's `secret-tool` and xdg-utils it runs on. Things already installed aren't shown, and neither is anything that doesn't apply to your operating system. A project that runs without its containers, such as one with SQLite and no Redis, still gets them, but a restart they ask for is a note, not a warning. The development certificate is trusted first, because Windows and macOS ask you to confirm it, three seconds after bit says so, so once that, the administrator prompt and the GitHub sign-in are answered you can leave it to finish. With `--github-repo`, that sign-in comes right after the tools, when it's needed: bit shows the one-time code, opens GitHub's device page in your browser, and Esc skips the sign-in and the repository if it gets stuck. On Windows that one prompt, right after the plan, also covers the build support and the Android SDK when their folders need administrator rights. bit names what the permission is for, and Windows asks three seconds later. The versions come from the project: the .NET SDK from `global.json`, Node.js from `engines.node` in Client.Core's `package.json`, and the Aspire CLI from the AppHost's Aspire version, so an older Aspire CLI is updated to it. A missing Aspire CLI comes from Aspire's own installer, and from `dotnet tool install --global` only when that installer fails and the CLI is still missing. When nvm, fnm or Volta manages Node.js, Node.js is installed or updated through it, so the version it picks is the one that runs. On Windows, a Podman machine that gives containers no memory limits, as one Podman 6.1 or older created does on WSL 3, can't start the project's database: bit moves that machine to WSL's own systemd in place, the way Podman 6.2 creates machines, after updating Podman when it's older than 6.2. The machine keeps its volumes, and the files it replaces stay in `/root/podman-legacy-systemd` inside it. On macOS with a native app, it also checks that Xcode is the one the project's .NET for iOS asks for.
3. Warns, only when it's sure, about hardware that makes development slow: virtualization turned off in the BIOS or UEFI while the project's containers or the Android emulator need it, less than 15 GB of memory, or a project drive that is a hard disk rather than an SSD. Drives are judged only when they're internal and on real hardware; USB drives, virtual disks and virtual machines are left alone.
4. Creates the project, with a development certificate and web push (VAPID) keys of its own.
5. Gives the project an id of its own in `bit.json`, or the one `--project-id` gives, which its license names, and puts it on the public MCP server's address in the AI tools' MCP settings (`project=<id>`). Then initializes git with `main`, the project's only long-lived branch, and commits, and asks bit Fabric for the project's 30-day trial license, which it commits too (see [bit license](#bit-license)). When git doesn't know your name yet, it commits as the GitHub account the GitHub CLI is signed in to, with GitHub's private no-reply address, or, when it isn't signed in, as your user name and `<user name>@users.invalid`, set on this repository only. A project inside another repository goes into that one, unless it is your home folder's. On Windows it also turns on git's own long path support (`core.longpaths`), which Windows long paths don't cover, in this repository only.
6. Checks that `dotnet` picks an SDK the project's `global.json` accepts; when it doesn't, the steps that need one are skipped with a single note instead of failing one by one. With Aspire, it records in the AppHost's user secrets whether Docker or Podman runs the containers, whichever answers, since Aspire would otherwise pick again on every run and prefer a Docker Desktop that has hung over the Podman the containers are on. Then it installs the WebAssembly build support (.NET's `wasm-tools` workload), restores NuGet packages and builds the web app's `Web.slnf`, which also generates the CSS and JS and builds the Workbench and the landing page, so their first start later doesn't wait for a build. When a build fails with Razor errors, it restarts the C# compiler server and builds once more: a compiler server that has gone bad reports Razor errors in files that are fine, and keeps doing so for every build until it restarts. Then it installs the Chromium that Playwright runs the UI tests with.
7. Adds the `Initial` EF Core migration and commits it on its own. The app applies migrations when it starts.
8. Fixes the code style of the whole `.slnx` with `dotnet format style`, without restoring it again, and the white space of every file, which the project's CI checks, with `dotnet format whitespace`, so a project whose build support isn't installed, such as the MAUI one in a web-only setup, gets its white space fixed too. Without the packages it fixes only the white space. It commits that on its own.
9. With `--github-repo`, creates a private repository named after the project on github.com and pushes `main` to it, which GitHub then makes its default branch. It makes `main` the default branch with the GitHub CLI too, points the local `origin/HEAD` at it, and warns when GitHub kept another default branch. Every change is made on a branch of its own off `main`. Pushing the tag `test-<short commit id>` deploys that commit to the Test environment, and pushing the tag `v<Version>` on `main` deploys that version to Production; a merge into `main` deploys nothing.
10. Points git at the project's `.githooks` folder, in this repository only, so its `pre-commit` and `pre-push` hooks keep secrets, keys and large files out of its commits and private content out of a public repository (see [bit hook](#bit-hook)). It comes after bit's own commits and push. The first commit records the hooks as executable, which `dotnet new` doesn't keep, so git runs them on macOS and Linux too.
11. Installs Claude Code in VS Code, and bit's own extension, whose tab lets you pick another AI and installs it. Copilot is built into VS Code, so it isn't one of them; bit's extension hides it once, until you pick it. bit checks in VS Code that each one is really there afterwards, tries the missing ones once more, and names any it couldn't install.
12. Marks the folder as trusted for VS Code, Claude Code, Copilot CLI, Codex and Gemini CLI, so the project's tasks and MCP servers work without prompts. That works even when VS Code was just installed and has never run.
13. Opens the project in VS Code, or the IDE you pick, before the project's first start, so when that start takes long or gets stuck, your AI agent is already there to help. All that's left is signing in to Claude or Copilot.
14. Starts the project once with Aspire, `aspire start`, so the container images are pulled and the containers and the database are made, and the next start, from your IDE or its AI agent, is fast. It waits until the servers are healthy and every container that starts with them has started, and while it waits, shows which resources are still starting or unhealthy, stops waiting as soon as one fails to start, and gives up after 30 minutes when none has failed and they still aren't healthy, keeping the images it pulled. Then it stops the project, unless another `aspire start` of it, such as your AI agent's, took over: Aspire stops the running one first, so bit leaves that one running. A project that runs already isn't started again. It asks `aspire doctor` first whether Aspire can use Docker or Podman. Without one, a project whose servers wait for a container (SQL Server, PostgreSQL, MySQL or Redis) isn't started, with why and how to fix it, and any other project has nothing to get ready, so it isn't started either. bit opens no browser: run the project from your IDE, or with `bit run`. Without Aspire, and in CI, nothing starts.
15. Once any native app is picked, installs their build support (.NET's MAUI workload) and the Android SDK, checks on macOS that Xcode is the one the project's .NET for iOS asks for, restores the whole `.slnx`, and builds each project that `Web.slnf` leaves out: Client.Maui, with every app it targets on this OS, Client.Windows and Client.Linux. The IDE is open meanwhile, and the app may be running from it: a running app locks its build output on Windows, so bit builds only these projects rather than the whole solution again, and the running app's output is left alone.

A step that fails stops only the steps that need it, and the summary lists the commands that finish the rest. The first run takes ten minutes or more, mostly downloads, build support, the first build and the first start.

```bash
bit new Contoso.Shop
bit new Contoso.Shop --database PostgreSQL --module Admin --redis
bit new Contoso.Shop --platforms web,android
bit new Contoso.Shop --yes --no-open --no-trust
```

### Options

Every option of the bit Boilerplate template works the same way:

| Option | Values | Default |
|---|---|---|
| `--framework` | `net10.0`, `net11.0` | `net11.0` |
| `--database` | `Sqlite`, `SqlServer`, `PostgreSQL`, `MySql`, `Other` | `Sqlite` |
| `--filesStorage` | `Local`, `S3`, `AzureBlobStorage`, `Other` | `Local` |
| `--api` | `Integrated`, `Standalone` | `Integrated` |
| `--module` | `None`, `Admin`, `Sales` | `None` |
| `--captcha` | `None`, `reCaptcha` | `None` |
| `--theme` | `Fluent2`, `Material`, `Glass`, `Basic` | `Fluent2` |
| `--aspire` | `true`, `false` | `true` |
| `--multitenant` | `true`, `false` | `true` |
| `--notification` | `true`, `false` | `true` |
| `--cloudflare` | `true`, `false` | `true` |
| `--redis` | `true`, `false` | `false` |
| `--signalR` | `true`, `false` | `true` |
| `--offlineDb` | `true`, `false` | `false` |
| `--sentry` | `true`, `false` | `false` |
| `--appInsights` | `true`, `false` | `false` |
| `--ads` | `true`, `false` | `false` |
| `--brouter` | `true`, `false` | `true` |
| `--sample` | `true`, `false` | `false` |
| `--apiServerUrl` | a URL | |
| `--webAppUrl` | a URL | |
| `--landingPageUrl` | a URL | |

And these of its own:

| Option | What it does |
|---|---|
| `-o, --output <dir>` | Create the project there. Default: `./<name>`. It has to be empty, but for the `.git` of a repository you just made and cloned. Without `-o`, when the terminal is in a system folder (like `C:\Windows\System32`, where some start) or one bit can't write to, it is `~/source/repos/<name>`. |
| `--platforms web,android,ios,macos,windows,linux` | Platforms to set up and build on this machine now. Every project has all of them; the web app is always set up. Android, iOS, macOS or Windows means building the whole solution, which adds several GB of build support and minutes of build, so it can wait for `bit setup`; Linux builds only its own app, which needs no build support. iOS and macOS build on Windows and on a Mac, Windows builds on Windows, and Android and Linux build everywhere. Running the iOS app from Windows needs a Mac on the network, the macOS app runs on macOS, and the Linux app runs on Linux. |
| `--tools node,docker,...` | Tools to install when missing. Default: the ones the project needs. `none` installs nothing. |
| `--ide code\|vs\|rider\|none` | Open the project in this IDE. Default: VS Code; `none` in CI, and in a dev container or Codespace, which opens the folder itself. bit installs and sets up VS Code only; Visual Studio and Rider are opened when they're already installed. |
| `--template-version <version>` | The bit Boilerplate version. Default: the CLI's own version. |
| `--template-package <nupkg or folder>` | Create from a local Bit.Boilerplate package, or from the template's folder in a bitfabric checkout, the way this repository's CI does. |
| `--project-id <guid>` | Give the project this id instead of a new one, for a project made again on every run that keeps one identity, such as a demo deployed from the template. Only the id changes: the project's license still has to be one issued for this id and its first commit, see [bit license](#bit-license). |
| `--github-repo` | Create a private GitHub repository for the project and push to it. |
| `--no-update` | Create it with this bit even when a newer one is out. |
| `-y, --yes` | Install the tools the project needs and create it without asking. Windows' permission prompt, `sudo`'s password and the GitHub sign-in still show when there's a terminal. |
| `--non-interactive` | Never ask, for `sudo`'s password or administrator permission either; fail when a required value is missing. |
| `--dry-run` | Show the plan and change nothing. |
| `--no-setup` | Only create the project: nothing is installed, restored, built or opened, unless `--ide` names an IDE. Run `bit setup` in its folder later. |
| `--no-tools`, `--no-certificate`, `--no-git`, `--no-workloads`, `--no-restore`, `--no-build`, `--no-browsers`, `--no-format`, `--no-migration`, `--no-trust`, `--no-open`, `--no-run` | Skip that step. |
| `-p, --property <name=value>` | An MSBuild property for the restore and the build, e.g. `-p:EnforceCodeStyleInBuild=true`. Repeat it for more. `bit setup` takes it too. |

## bit setup

Gets an existing project ready on this machine, such as a teammate's project on their computer, or yours on another one, or adds a platform later:

```bash
bit setup https://github.com/contoso/Contoso
bit setup
bit setup --platforms android
```

Given a repository's address, `https://host/owner/name` or `git@host:owner/name`, it clones the project first, into the folder `bit new` would create it in: `./<name>`, or `~/source/repos/<name>` when that's a system folder or one bit can't write to. It installs git first when it's missing, and on github.com the GitHub CLI too: when the clone fails without a sign-in, as it does for a private repository on a computer that hasn't signed in to GitHub yet, it signs in in your browser and clones again. On any other host, and over SSH, git asks for what it needs itself. When that folder is already a clone of the same repository, it sets it up instead of cloning it again, so running the same line twice does no harm; any other folder of that name stops it. bitfabric.co/setup gives the line that installs .NET and bit CLI and runs `bit setup` with your repository's address, for a computer that has neither yet.

Without an address it works in the current folder, or in the folder you name. With a native platform, it first checks that the app id in Client.Maui's project file, or Client.Linux's for the Linux app alone, is one the native apps can have. It installs missing tools, points git at the repository's `.githooks` the way `bit new` does, installs the WebAssembly build support, restores and builds the web app, installs Playwright's Chromium for the UI tests, trusts the folder for VS Code and the AI coding tools, installs the VS Code extensions the project recommends when VS Code is installed, and opens the project in VS Code when it's installed, except in CI, a dev container or a Codespace, which open the folder themselves. Then it starts the project once with Aspire, the way `bit new` does, to get its containers ready. The native apps' build support, packages and build come last, with VS Code open.

| Option | What it does |
|---|---|
| `--ide <code\|vs\|rider\|none>` | Open the project in this IDE before its first start. Default: VS Code, when it's installed. |
| `--no-trust` | Don't mark the folder as trusted for VS Code and the AI coding tools. CI never does. |
| `--no-open` | Don't open an IDE. |

It takes `bit new`'s `--platforms`, `--tools`, `--yes`, `--non-interactive`, `--no-tools`, `--no-workloads`, `--no-restore`, `--no-build`, `--no-browsers`, `--no-run` and `-p` as well.

## bit run

Builds and starts the project in the current folder:

```bash
bit run
bit run android
bit run ios
bit run linux
```

- Without a platform, it starts the project: `aspire start` with Aspire, or a build and `dotnet run` of the servers without it. It opens the app in your browser, and the Aspire dashboard with Aspire, and keeps it running until you close the terminal or press Ctrl+C. For a link to the app that opens on your phone or another computer, run [bit share](#bit-share) with `--allowed-mail` and your email in another terminal.
- `android` uses a connected device or a running emulator. Without one, it gets the Android emulator ready in the Android SDK the build uses: it installs the emulator when it's missing, and when there's no virtual device yet, a Google APIs system image for this machine's CPU (x86_64 or arm64-v8a) at the Android version the app targets, and a virtual device, `bit_android_<version>`, with 8 GB of storage for debug installs. On Windows, when the SDK's folder needs administrator rights for that, Windows asks once. It starts the device, waits up to 10 minutes for it to boot, and turns off its autofill and stylus handwriting, because Google's "Save password?" and the keyboard's stylus sheets cover the app and take Back presses. Then it builds, installs and starts the app with `dotnet build -t:Run`.
- `ios` runs the app in the iOS simulator and `macos` on the Mac, both on macOS only. `windows` builds and starts Client.Windows, on Windows only.
- `linux` builds and starts Client.Linux, on Linux only, in your desktop session: it needs `WAYLAND_DISPLAY` or `DISPLAY`. It checks first that GTK 4 and WebKitGTK 6.0 are installed, and warns when `secret-tool`, which the app's secure storage uses, or `xdg-open`, which opens its links, isn't. The app's output is left out of the terminal, and it runs until you close it.
- When this machine can't build or run that app yet, it says so and leaves the installing to `bit setup --platforms <platform>`.
- The apps use the project's server, so start that too, with `bit run` in another terminal.
- `-p, --property <name=value>` passes an MSBuild property to the build.

In VS Code, bit Boilerplate's **Run the Android app** task runs `bit run android`.

## bit codespace

Runs the project on GitHub Codespaces, from your terminal:

```bash
bit codespace
bit codespace --branch cart
bit codespace code
bit codespace stop
bit codespace delete
```

- It works in the project's git repository, whose `origin` is on github.com, through the GitHub CLI: it installs the GitHub CLI when it's missing, the way `bit setup` does, and signs you in in your browser. Codespaces need the sign-in's `codespace` scope, which `gh auth login` doesn't ask for, so bit asks GitHub for it in the browser the first time.
- Each branch has one codespace. bit reuses the codespace that has the branch checked out, preferring one that runs, starts it when it's stopped, and creates one only when there's none, so running the project again doesn't pay for another machine or wait for another first setup. `--codespace <name>` picks another of the repository's codespaces. A new codespace gets the smallest machine with a prebuild ready, which starts in a minute instead of setting the project up first, or else the smallest machine GitHub offers for the dev container's `hostRequirements`; `--machine` picks one.
- A codespace checks out what GitHub has, so bit offers to push the branch's commits that GitHub doesn't have, and pushes them without asking with `--yes`. A branch GitHub doesn't have at all can't run in a codespace before it's pushed. Changes that aren't committed stay on your machine, and bit says so.
- In the codespace, on a new one, it waits for the dev container's `bit setup` to finish, brings the branch up to date when that's a fast-forward, and runs `bit run` in your terminal. It forwards the ports of the app, of a standalone api and of the Aspire dashboard to the same ports on your machine, so the `localhost` addresses `bit run` shows, and the app's own `ServerAddress`, work as they do locally, and opens the app in your browser once it answers (`--no-open` doesn't). Ctrl+C stops it.
- The codespace keeps running until it's idle for its timeout, 30 minutes unless you changed it in your GitHub settings, and GitHub deletes a stopped one after its retention period. `bit codespace stop` stops it at once, and `bit codespace delete` deletes it, after asking, and saying when it has changes that aren't committed or pushed. `bit codespace code` opens it in VS Code, or with `--web` in VS Code for the Web, creating it first when there's none.
- bit runs the project through the codespace's SSH server, which bit Boilerplate's dev container has (`ghcr.io/devcontainers/features/sshd`). Codespaces reads the dev container from `.devcontainer` at the repository's root, where `bit new` puts the project.

## bit share

Gives an address on this machine a public https link that opens on any other device, such as your phone or a teammate's computer:

```bash
bit share 5000
bit share https://localhost:5001/boards
bit share 5000 --allowed-mail alice@example.com
bit share 5030 --hostname dev.example.com
```

- It takes a port, which stands for `http://localhost:<port>`, or an address, and keeps a path in the link. It prints the link once it opens and its name resolves, waiting up to 20 seconds for DNS, with a QR code of it in a terminal for a phone's camera, and keeps it open until you press Ctrl+C or close the terminal. The next `bit share` gets another link.
- `--allowed-mail` opens the link only to those email addresses, or to a whole domain's as `*@example.com`, each after a code Cloudflare emails them, and keeps a visitor signed in for four hours. Repeat it, or separate them with commas. It needs no account. bit checks Cloudflare's sign-in itself, on this machine, as `cloudflared`'s own `--allowed-mail` does, whose session ends seconds after the sign-in today ([cloudflare/cloudflared#1752](https://github.com/cloudflare/cloudflared/issues/1752)).
- `--hostname` puts the link on a name of your own domain in Cloudflare, which stays the same from one run to the next, as Sign in with Apple needs. It needs a Cloudflare account: the first time, cloudflared's own sign-in opens Cloudflare in your browser, where you pick the domain, and cloudflared keeps the key it gets in `~/.cloudflared`. bit then runs a tunnel of yours named `bit-share-<name>`, which cloudflared creates with the name's DNS record the first time and reuses after. A name that already has a DNS record is refused rather than replaced. It doesn't go with `--allowed-mail`: a link on your own domain is limited with Cloudflare Access, in your Cloudflare account.
- Without `--allowed-mail`, anyone who has the link can open it while it's open, so give it only to the people it's for. It works while this machine is on and something answers at the address.
- Today the link is a Cloudflare quick tunnel ([TryCloudflare](https://try.cloudflare.com)), which needs no account and is meant for trying things out, under Cloudflare's terms and with no uptime guarantee. bit runs its own `cloudflared`, checked against the SHA-256 of its release, with settings of its own rather than the ones in `~/.cloudflared` and with its automatic updates off. `bit new` and `bit setup` install it with the project's other tools; when it isn't there yet, `bit share` downloads it first and shows how far the download got. It ends with bit, even when bit is stopped by its process id.
- The first time, Windows Firewall may ask about `cloudflared`. Cancel is fine: the link needs no incoming connections.
- An https address on this machine is reached without checking its certificate: a development certificate, which `cloudflared` can't check on Windows, and the connection never leaves the machine.

## bit diff

Shows what changed in bit Boilerplate between two versions, for your project:

```bash
bit diff
bit diff 10.6.2 10.7.0
bit diff --template-package ../bitfabric/src/Boilerplate/Bit.Boilerplate
```

- It creates the project with each version, the old one first, into one git repository in your home folder, so the second commit is exactly the upgrade, and writes it as `bit-diff.patch` in that repository too. Your project isn't touched.
- In a project, it takes the name, the version and the options from the project's `bit.json`, where the template records them. Pass `from`, `to`, `--name` or any option of `bit new` to change them. `to` defaults to this bit's own version.
- An option a version doesn't have is left out for that version, and said so.
- Both sides get the project's own .NET version. `--framework` gives only the newer side another one, so `bit diff --framework net11.0` shows what moving a .NET 10 project to .NET 11 changes.
- What the template picks at random on every run, like ports, GUIDs, dates and the seeded accounts' password, differs between the two, and so does what `bit new` adds after creating a project.
- The repository goes to `~/.bitplatform/diff/<name>-<from>-<to>`, or `-o <folder>`. Delete it with `bit remove <folder> --yes` when you're done.

The project's `template-diff` skill, for the AI coding tools, runs it and applies the changes to your code.

## bit pipeline

Fills in the secrets a project's GitHub Actions workflows use, and locks down who can start them:

```bash
bit pipeline
bit pipeline --check
bit pipeline --env Production
bit pipeline --rotate-certificate
bit pipeline --env Production --yes --apns-key AuthKey_2X9R4HXF34.p8 --apple-team-id A1B2C3D4E5
```

- It reads the secrets from the workflows themselves, so a pipeline you changed is read as it is. It follows the reusable workflows they call, in the repository or in another one, with the inputs and secrets they're given, and finds the environment each job deploys to, like `environment: ${{ inputs.ENV_NAME }}` with `ENV_NAME: Production` from its caller.
- It creates the environments that don't exist yet, and stores each secret in the environment of the jobs that use it, or in the repository for a job without one. A secret the repository already has counts as set everywhere.
- It creates what it can: a VAPID key pair (`PUBLIC_VAPIDKEY`, `PRIVATE_VAPIDKEY`), an app certificate (`APP_CERTIFICATE`), the passwords of the database and Redis containers the server's Docker Compose project runs (`DATABASE_PASSWORD`, `REDIS_CACHE_PASSWORD`, `REDIS_PERSISTENT_PASSWORD`, in letters and digits) and an Android signing key (`ANDROID_RELEASE_KEYSTORE_FILE_BASE64` and its two passwords), whose fingerprint it adds to the project's `assetlinks.json`. With an App Store Connect API key you give it, it also creates the iOS app's signing, as `bit keys apple` does, with the capabilities the app's entitlements need turned on for its bundle id, once for every environment that needs it, and adds the app to `apple-app-site-association.json`. It asks for the rest; `@file` reads the value from a file, and an empty answer skips it. `--yes` skips what only you can give.
- Values go to the GitHub CLI through its input, never on a command line, and bit keeps a copy of the keys it creates in `~/.bitplatform/keys`, since GitHub doesn't give a secret back. Google Play only takes updates signed with the same key, so save the keystore and its password somewhere safe too.
- It lets only collaborators open pull requests, makes the workflows' `GITHUB_TOKEN` read-only and unable to approve pull requests, and turns on Dependabot alerts. It leaves the environments' branch and tag rules to you. On a public repository it also makes every outside contributor's workflows wait for approval, and warns when a workflow runs on a self-hosted runner. `--yes` turns them on without asking; `bit new --github-repo` sets the pull request and Dependabot ones when it creates the repository.
- For push notifications and Sign in with Apple, which need files only you can make at Google and Apple, it asks for each file in every environment whose deployment reads a secret per setting through `toJSON(secrets)`, as bit Boilerplate's does, when the project's server has the settings. An empty answer skips it, and the options give them without asking, even where they're set:
  - `--firebase-service-account <file>`: the Firebase service account key the server sends Android pushes with, stored as `SERVERAPI__ADSPUSHFIREBASE__PROJECTID`, `__PRIVATEKEYID`, `__PRIVATEKEY` (its line breaks written as `\n`, since the deployment refuses one), `__CLIENTEMAIL`, `__CLIENTID` and `__CLIENTX509CERTURL`.
  - `--google-services-json <file>`: the Android app's `google-services.json`, stored in base64 as `GOOGLE_SERVICES_JSON_FILE_BASE64`, with a warning when it has no app for the environment's `APP_ID`.
  - `--apns-key <file>`: the APNs key's `AuthKey_<key id>.p8`, stored as `SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEY` (its body on one line), `__P8PRIVATEKEYID` and `__TEAMID`.
  - `--sign-in-with-apple-key <file>` and `--apple-services-id <id>`: Sign in with Apple's key and Services ID, stored as `SERVERAPI__AUTHENTICATION__APPLE__PRIVATEKEY`, `__KEYID`, `__TEAMID` and `__CLIENTID`. It prints the domain and return URL the Services ID needs for the environment.

  The key id comes from the `.p8` file's name. The team id comes from `--apple-team-id` or the App Store signing created in the same run, and is asked for otherwise, offering the App ID prefix of the app's entry in `apple-app-site-association.json`. A setting stored as `SERVERWEB__...` counts as set, and is replaced under that name.
- `--check` changes nothing: it lists the secrets and these settings, and exits with code 3 when a secret is missing or a setting is off. `APP_CERTIFICATE_RETIRED`, `SERVERWEB_SETTINGS` and `SERVERAPI_SETTINGS` are optional, and never asked for; push notifications' and Sign in with Apple's are optional too.
- `--rotate-certificate` gives each environment a new app certificate and keeps the old one as `APP_CERTIFICATE_RETIRED`, so tokens it signed keep working.

It needs the GitHub CLI, signed in with admin rights on the repository. For another pipeline, `bit keys` creates the same keys for you to store yourself.

## In CI

`bit new` and `bit setup` prepare CI machines too, so a pipeline needs no steps of its own for Node.js, workloads, Playwright or the development certificate. The pipelines bit Boilerplate ships install bit once per job and run it before they publish:

```bash
dotnet tool install --global Bit.Cli --version 12.0.0-pre-04
bit setup --platforms android --no-browsers --yes
```

A CI build job lets bit build too, with its own MSBuild properties, and skips the browsers it won't test with:

```bash
bit setup --platforms android --no-browsers --yes -p:EnforceCodeStyleInBuild=true
```

A job that publishes lets bit build first too, so its CSS and JS are generated before `dotnet publish`. A web job passes `-p:Configuration=Release` and its `-p:Version`, so the publish reuses that build; a native job builds Debug, and its Release publish reuses the same JavaScript, which bit Boilerplate always minifies, with a source map.

In CI, bit installs what a build and its tests need and leaves alone what only a developer's machine needs:

- Docker or Podman, WSL, the Aspire CLI and Windows features aren't installed, and the project isn't started.
- The HTTPS development certificate is trusted on Linux only. There it's trusted for some clients, and the step notes that .NET's own HTTPS calls also need `~/.aspnet/dev-certs/trust` in `SSL_CERT_DIR`; any other failure is a warning.
- MAUI's `InstallAndroidDependencies` completes the runner's Android SDK, so a pipeline needs no `sdkmanager` step.
- Playwright's Chromium comes with its system libraries. Its download and theirs each have 5 minutes and a second try, so one that hangs doesn't hold the job. A pipeline that tests on Firefox or WebKit too installs it after `bit setup`, with the script the tests' build writes: `pwsh src/Tests/bin/Debug/<framework>/playwright.ps1 install --with-deps firefox`.

## bit doctor

```bash
bit doctor
bit doctor --fix
```

Checks the tools a project needs, inside a project for that project's own needs. With `--fix` it asks which of the missing ones to install, or, with `--yes` or without a terminal, installs the ones it recommends; then it checks again and lists what is left to you. On Windows it also checks that Podman's machine gives containers memory limits, and `--fix` repairs a machine that doesn't, keeping its volumes. It exits with code 3 when something the project can't be built and run without is missing. What's only recommended, such as cloudflared, or a container runtime for a project that runs without one, doesn't fail it.

## bit trust

```bash
bit trust
```

Marks the git repository around the current folder as trusted for VS Code, Claude Code, Copilot CLI, Codex and Gemini CLI, e.g. after cloning a project.

## bit extension

```bash
bit extension install
bit extension serve
```

bit's VS Code extension greets a project in VS Code: it says what VS Code is, lets you pick your AI and install its official extension, or bring your own model through Copilot, lists the progress, pages and boards of the project's Workbenches, and the pages and boards of every branch, fetched now and then and read with git even where no folder has it checked out, in one list you can search, faded where their Workbench isn't running, shows examples to ask that AI, the same ones bit shows while it works, opens its chat for you to write in, never typing there itself, and offers VS Code's language, theme and size. Its pages come in every language bit Boilerplate ships: the one you pick on them, or else VS Code's, or else your computer's. bit carries it, and `bit new`, `bit setup` and `bit extension install` put it into VS Code with the extensions the project recommends, Codex among them. Installing an AI from its tab also trusts the project's folder for it, as `bit trust` does, even before that AI has run once.

Its pages are served by `bit extension serve`, which the extension starts once per VS Code window: Blazor Server on `127.0.0.1` at a free port, at an address with a random token that only the extension gets, on its first line. They are the bit of the project's own version, like every other command in a project (The bit a project works with). Set `BIT_CLI_VSCODE` to the VS Code command line tool to use instead of the one bit finds, such as VS Code Insiders' `code-insiders`.

## bit clean

```bash
bit clean
bit clean ../Contoso.Shop-cart
```

Deletes what can be made again in a folder, any folder: a project, a git worktree nobody works in for now, or a repository in another language. It frees the space and leaves what git doesn't ignore, and the next build starts from scratch. The project's `Clean.bat` and `Clean.sh` run it.

- On Windows, when there is something to delete, it first stops every app that runs from the folder, like the app itself, its Aspire AppHost, or Node.js and Sass from `node_modules`, but not one that runs from a repository or worktree inside it. macOS and Linux don't lock open files, so there nothing is stopped.
- Deletes the folders builds, test runs and tools write: `bin`, `obj`, `node_modules`, `.vs`, `TestResults`, `AppPackages`, `artifacts`, `aspire-output`, `.meteor` and `.playwright-mcp`, and other languages' `dist`, `build`, `out`, `target`, `coverage`, `.gradle`, `__pycache__`, `.next` and the like. In the folder of a .NET solution (`*.slnx`), also the files builds write next to the project's own: the CSS that Sass compiles, the JavaScript that TypeScript compiles or a build copies, their `.map` files, `*.csproj.user` and `*.proj.Backup.tmp`.
- Deletes only what git ignores, so a file git tracks, like `service-worker.js`, stays, and so does a new one you haven't added yet. Git-ignored files that aren't build outputs, like `.env`, stay too. Where git can't tell, as outside a git repository or in a folder it ignores as a whole, it deletes only what is certain, like `bin` and `obj` beside a project file and `node_modules` beside a `package.json`. A repository or worktree inside the folder, like one an AI agent made in `.claude/worktrees`, is left alone. In a repository where git doesn't answer, nothing is deleted, and the command fails with what git said.
- In a git repository it then deletes the empty folders, which git doesn't keep, but for the ones it ignores, like those of a database's data folder, and it says how much it deleted.
- It refuses the folders `bit remove` never deletes, like your home folder or a drive's root.
- When a file is still in use on Windows, it asks Windows which processes hold it. A build process among them (`dotnet`, `MSBuild`, `VBCSCompiler`, WinUI's `XamlCompiler`, or a tool one of them started) is stopped, that one process and no other build server, and the rest is deleted once more. Any other app that holds them, such as an IDE, keeps running and is named.
- It doesn't run `dotnet clean`: deleting `bin` and `obj` removes what it would, without needing each project's workloads.

Run `bit setup` afterwards to restore and build again.

## bit rename

```bash
bit rename Contoso.Shop
```

Renames the project everywhere its name appears: files, folders, namespaces, the solution, database names and the app id.

- In a git repository it needs your changes committed or stashed first, so you can review the rename with `git diff` and undo it with `git checkout .` and `git clean -fd .` in the project's folder. Files git ignores, like `.env`, keep the new name then. Outside git it asks first, or needs `--yes`.
- Stops the same apps `bit clean` stops, and deletes `bin`, `obj` and `.vs`, which hold the old name. A build process that holds one of their files is stopped and the deletion retried, like `bit clean` does.
- For a project named `MyApp`, it replaces `MyApp` where a name starts with it, as in `MyApp.Server`, `Projects.MyApp_Server_Api` and the database name `MyAppDb`, and `myapp` in the app id `com.companyname.myapp` and in names like `myapp-e2e`; for a name with dots, also the same name with underscores. `TheMyApp`, `MyApps`, `MyAppService`, a `myapp` variable and a later part of a dotted name, like the `App` of `Microsoft.AspNetCore.App`, stay as they are.
- Refuses a new name that is also the name of a type in the project's code, like `App`, and a project whose own name is one, since it can't tell the two apart. Rename that type first. It also refuses a name that would leave the native apps with an invalid app id.
- Skips `.git`, `node_modules`, the repositories and worktrees inside the project, binary files and files over 64 MB. Every file keeps its encoding and line endings.
- The development database is named after the project, so the app starts with a new one. The old one keeps its data. Only a SQLite file inside the project is renamed with it.
- It refuses the folders `bit remove` never deletes, like your home folder.
- Leaves the project's own folder named as it was, since your terminal is usually in it. Rename it after closing the editors and terminals that use it.

Then review the changes with `git diff`, and run `bit setup` to restore and build.

## bit copy

```bash
bit copy Contoso.Shop
```

Starts a new project from a copy of the one it runs in: it cleans this project as `bit clean` does, copies it, renames the copy as `bit rename` does, and gives the copy an id, a license, keys and ports of its own.

- The copy goes beside the project, in a folder with the new name. A folder that exists and isn't empty is refused before anything happens, and so is a name `bit rename` refuses, or the project's own.
- What comes along is what git tracks and the new files it doesn't ignore, as they are on the disk, so also changes you haven't committed; when there are some, bit says so. `.git`, build outputs, ignored files like `.env`, user secrets, submodules and other repositories inside the project don't. The project has to be in a git repository, which is how bit tells its files from the rest.
- The copy is a git repository of its own, with a first commit and a trial license like those of a project `bit new` makes.
- What `bit new` makes at random for each project is new in the copy: the id in `bit.json` and the AI tools' MCP settings, the id of the user secrets, the ports, and the development certificate and web push keys. The database names and the native apps' id follow the new name.
- Still the first project's, and yours to change, is what you set: the web addresses, the services' keys in the `appsettings` files, and an app id that doesn't end with the project's name. So is the seeded accounts' password, whose hash is in the migrations. The copy has no GitHub repository; once you make one, `bit pipeline` fills in its secrets.
- The project itself stays as it was, but for what `bit clean` deletes. When something fails before the copy is whole, bit deletes the copy and says why.

Then run `bit setup` in the copy to restore and build.

## bit remove

```bash
bit remove
bit remove ../Contoso.Shop --yes
bit remove ../Contoso.Shop-cart --yes
```

Deletes a folder for good, any folder: a project, a repository `bit diff` created, a git worktree. On Windows that fails while an app, a build process or Node.js still holds its files, so:

- It asks first, and says what would be lost: changes that aren't committed, commits that aren't pushed, and, when the folder holds the repository itself, its other branches' commits that aren't pushed, its stashes and its other worktrees. What git ignores, like `.env` files and local databases, goes too. The repositories directly in a folder that isn't one itself are named, not checked. Without a terminal to ask in, it needs `--yes`, which needs the folder's name: `bit remove . --yes` deletes the current one.
- It never waits more than 10 seconds in all, for git, for the apps it stops or for the files they hold; the time you take to answer its question doesn't count. Reading what would be lost takes 3 of them at most, and when git doesn't answer by then, it says it couldn't check everything.
- It stops the apps that run from the folder, the same way `bit clean` does, then deletes the folder, read-only files like git's included. When a file is still in use, it stops the build process that holds it, if one does, like `bit clean` does, and tries again. While another app holds a file or is in the folder, such as an editor or another terminal, it keeps trying for that app to let go, and once it's done waiting, it stops that app too. It never stops the terminal it runs in, Windows Explorer, or what WSL, the containers and the virtual machines run on, such as `wslhost`, Docker Desktop and Podman's `gvproxy`, and the failure names an app it couldn't stop.
- An app that is only in the folder keeps nothing but the empty folder, so it leaves the ones that more than this folder's work runs in: the Android emulator, Firefox, an AI agent like Claude Code or Codex, an IDE like Visual Studio or Rider, Office and Notepad, Windows Terminal, and a database server or Ollama. It names them, and you delete the empty folder after closing them. [SparedApps.cs](Bit.Cli/Projects/SparedApps.cs) has the whole list.
- When Windows lets only an administrator delete the folder, such as an app's folder in Program Files, it asks for that permission once and deletes the rest with it; answering Windows' prompt doesn't count in the 10 seconds. Without a terminal, or when you decline, it says the folder needs administrator rights.
- When deleting takes longer than that, as for a folder with a lot of build output, it moves the folder aside at once, to a hidden `.bit-remove-<id>` folder next to it, and that is deleted in the background, by `rd` on Windows and `rm` elsewhere, after bit is done.
- When the folder is a linked git worktree (`git worktree add`), it also takes it off its repository's worktrees, the way `git worktree remove` does, so its branch can be deleted or checked out elsewhere and its path used again. Only that worktree: `git worktree prune` isn't needed, and isn't run, since it also clears every other worktree of the repository whose folder is gone. The branch stays in the repository, and when it has commits that no remote has, it says so first.
- When the terminal it runs in is in the folder, everything in it is deleted and the empty folder stays. Delete it after leaving it. The same goes for a folder `podman machine start` or Docker Desktop was started in: delete the empty folder after the next restart.
- It never deletes a drive's root or where one is mounted, your home folder, a folder of your account like Documents or AppData, a system folder like Program Files, bit's own folder or the .NET it runs on, or a folder that holds one of them. Run in a git worktree, it doesn't delete the folder that holds that worktree's repository either.
- A project's Aspire containers and volumes stay in Docker. Remove them in Docker when you no longer need their data.

## bit worktree

```bash
bit worktree add jane/42/cart-discounts
bit worktree list
bit worktree remove cart-discounts --yes --delete-branch
```

Gives each task a git worktree of its own, so several tasks, chats or AI agents work side by side without switching a branch under one another, a running app or the Workbench:

- `add <branch>` fetches origin and creates the worktree in `<repository>.Worktrees/<the branch's last part>`, next to the repository's main working tree, so `bit worktree add jane/42/cart-discounts` in `Contoso` makes `Contoso.Worktrees/cart-discounts`. A new branch starts off origin's default branch (`--from` picks another) and tracks nothing, so its first push decides where it goes; a branch this repository or origin already has is checked out instead. `--path` puts the worktree elsewhere.
- It copies the local files git ignores that the app and the AI tools read from the main working tree into the new one: `.env` files, `*.local.json` (like `.claude/settings.local.json`) and the Firebase config files. Build output isn't copied, and neither are the files of a repository or worktree inside the main working tree, like one an AI agent made in `.claude/worktrees`.
- `list` shows every worktree with its branch, its changes that aren't committed, its commits that aren't pushed, and its branch's pull request on GitHub when the GitHub CLI is signed in.
- `remove <worktree>` takes its folder, the folder's name or its branch, and deletes it the way `bit remove` does: it says what would be lost, stops the apps and builds that run from the worktree or keep its files in use, like a running Workbench, deletes the folder, and takes it off the repository's worktrees. A worktree whose folder is already gone just leaves the list, unless it's locked, as one on a drive that isn't connected should be: `git worktree unlock` comes first. The branch stays, unless `--delete-branch` deletes it too: it asks first when commits exist only there, and prints the `git branch` command that brings the branch back. It never removes the repository's main working tree.
- `add` and `remove` both fetch origin and bring the main working tree up to origin's default branch when it is on that branch, as `git pull` would, so the next chat opened on the repository reads what the merged pull requests changed, its `AGENTS.md` and skills among them. git leaves it as it is when it has commits origin doesn't, or a change not committed that the new commits would overwrite, and bit worktree says so.

## bit hook

```bash
bit hook pre-commit
echo "refs/heads/main $(git rev-parse main) refs/heads/main $(git rev-parse origin/main)" | bit hook pre-push origin https://github.com/contoso/Contoso.git
```

The checks of the two git hooks a project has from the day it is made. `bit new` and `bit setup` point git at the project's `.githooks` folder (`git config core.hooksPath .githooks`, in the repository's own config and relative, so every worktree runs its own branch's hooks), whose `pre-commit` and `pre-push` run these. They leave hooks the repository already runs alone, such as Git LFS's in `.git/hooks` or another `core.hooksPath`, and say how to switch. Each check says nothing when all is well, and exits with 3 to stop git, with what it found and where, never a secret's value.

- `pre-commit` stops a commit that stages what must not be committed: a `.env` file (`.env.example` and the like are fine), a private key or key store (`*.key`, `*.pfx`, `*.p12`, `*.p8`, `*.jks`, `*.keystore`, `*.ppk`, SSH keys), anything under `.playwright-mcp/` or `aspire-output/`, a file over 10 MB, and a line that adds a private key or a token of AWS, GitHub, GitLab, Slack, OpenAI, Anthropic, Google, Stripe, Azure Storage, npm, NuGet, SendGrid, Hugging Face or a Telegram bot. The paths in the allowlist of the repository's `.gitleaks.toml`, which gitleaks reads too and `.github/secret_scanning.yml` repeats, such as `appsettings.Development.json`, are left alone, and so is a line that says `gitleaks:allow`.
- `pre-push` runs the same check on every commit it pushes that the remote doesn't have yet, so a commit made with `--no-verify`, or by a tool that skips hooks, is caught before it leaves. It reads the refs it pushes from standard input, a line for each, as git gives them to a pre-push hook, so run by hand it needs them there, as above; with none, it has nothing to check. When the remote is public, it also stops a commit that adds a line starting with `bit:private`, alone or in a comment such as `@* bit:private *@` or `<!-- bit:private -->`, even when a later commit of the same push takes it out again: once pushed, a commit stays readable through its pull request. github.com and gitlab.com say whether a repository is public, asked without a sign-in, and the answer is kept for a day, or for 15 minutes when it isn't public. Any other host, and no answer, count as public; `git config remote.<name>.public false` says a remote isn't.

The hooks are POSIX `sh` scripts that run bit once. Without `bit` on the PATH, or with a bit older than `bit hook`, they let git go on and say the commit or push wasn't checked, so they never stop work because of bit itself.

## bit migration

```bash
bit migration add AddProductRating
bit migration remove
bit migration bundle --runtime linux-x64
```

Runs EF Core's `dotnet ef` for the project, in any folder of it, with the `dotnet-ef` version that matches the project's EF Core packages:

- `add <name>` adds a migration for the server's database to Server.Api, and `remove` removes the last one, as long as the development database doesn't have it yet. The app applies new migrations when it starts in Development.
- `bundle` builds `efbundle` in Server.Api: one executable that applies the migrations to a deployed database. `--runtime` is the machine it runs on: `linux-x64` by default, or e.g. `win-x64` or `osx-arm64`.
- The project names above are where the template puts things. bit finds them in the code, so a project whose folders were renamed, moved or merged still works: the database's project is the one whose `.cs` files declare `AppDbContext`, EF Core's tools start it with the ASP.NET Core project that is it or references it, and new migrations go where the existing ones are. When one of these is missing, bit says which, with the EF Core command to run by hand.
- `add` then runs `dotnet format` on the new migration's files alone, so it follows the project's code style.
- A project that was never restored, such as a fresh clone or a new worktree, is restored first, since EF Core's tools read it before they build it.
- When `dotnet ef` fails, bit shows its errors and the command to run it again. A project created with `--database Other` has no database provider until you add one, and bit says so.

## bit db

```bash
bit db reset
bit db open
```

Works on the project's development database, in any folder of the project. bit finds it in the AppHost's code, not by the template's names:

- `reset` deletes the database, after naming it and asking, or with `--yes`, so the app's next start creates it, applies the migrations and seeds it. With Aspire, it stops the app when it runs, then deletes the database server's container and the data volumes Aspire made for this AppHost, `<apphost>-<hash>-<resource>-data`, or with a suffix the AppHost adds after it, such as `-data-pg19` for a PostgreSQL major, where the hash comes from the AppHost's path, so another clone's or worktree's database stays. For SQLite it deletes the database's file in the temp folder, which every clone and worktree of the project on this computer uses. The AppHost's other volumes, like Keycloak's and Redis', stay. Without Aspire, it deletes the SQLite file the server's development settings name, or EF Core's tools drop the database they name.
- `open` starts DbGate next to the running app, with the database and Redis already connected, and opens it in your browser (`--no-open` only prints its address). Start the app first with `bit run`. Without Aspire, it prints the connection string to open in any database tool.

## bit api

```bash
bit api check
bit api release
```

Keeps a bit Boilerplate project's api working for the app versions its users still run, since the apps in the stores don't all update the day the server does:

- A Debug build of Server.Api writes its OpenAPI document to `openapi/current.json`, which git ignores. A release keeps a copy as `openapi/<version>.json`, for the `<Version>` in `src/Directory.Build.props`.
- `check` builds Server.Api and compares `openapi/current.json` with the document of every kept version the server still supports: from the lowest minimum in `SupportedAppVersions` in Server.Api's `appsettings.json` and `appsettings.Production.json`, where a platform without one supports the server's whole major version. It exits with code 3 when a change breaks one of them, lists each change once with the endpoints it touches, and names the version `SupportedAppVersions` would have to rise to for those apps to update instead. `--no-build` compares the document the last build wrote.
- `release` runs the same check, and changes nothing when it fails. Otherwise it keeps `openapi/<version>.json`, which it never replaces with another api, and deletes the documents of versions below the lowest supported one.
- `release` and `check --release` fail when a `SupportedAppVersions` minimum is above `<Version>`, since the server would make the apps it ships update at once.
- `check --release` also requires `openapi/<version>.json` to describe the api, as on a commit Production deploys. Only summaries and descriptions may differ, so a reworded comment needs no new version. bit Boilerplate's CI runs `bit api check` on every pull request, and its Production CD runs `bit api check --release`.
- The comparison is [oasdiff](https://github.com/oasdiff/oasdiff)'s (Apache-2.0). bit downloads one pinned release to `~/.bitplatform/tools` and runs it only when the archive's SHA-256 matches the one bit records. On top of oasdiff's rules, removing a response property breaks: ASP.NET Core marks few properties as required, and an app that reads one gets a default value instead.

## bit check

```bash
bit check
bit check --fix
bit check --filter "TestCategory=UITest"
bit check --all-tests
```

Checks a change before its pull request, in any folder of the project, as the project's CI would:

1. The code style of the C# files the change touches, with `dotnet format style --severity error --verify-no-changes`: the rules a build with `EnforceCodeStyleInBuild` fails on, like file-scoped namespaces, and the order of the usings `.editorconfig` asks for. `--fix` fixes them instead. bit Boilerplate's own source is left out, since sorting its usings would break its `//#if` blocks.
2. The formatting of the project's own files, with `dotnet format whitespace --verify-no-changes`: not the files git ignores or those of a git worktree inside the project's folder, like the ones an AI agent makes in `.claude/worktrees`. `--fix` formats the code instead.
3. The api, with [bit api check](#bit-api), when the project has Server.Api. `--no-api` skips it.
4. The tests that cover the change. bit compares the branch with where it left origin's default branch (`--base` picks another), takes the changes that aren't committed too, and runs, in each test project, the test classes that changed or that name a type or a component a changed file declares, like `ProductControllerTests` for a change to `ProductController.cs`. `--filter` runs other tests instead, `--all-tests` all of them, and `--no-tests` none. A test project in which the filter selects no test is skipped, and the check fails when `--filter` selects no test in any of them. End-to-end test projects, which run against a deployed app, are left out, and so are the test projects under `src/Internal`, which never ship. The tests passed and failed are counted from the results file a test project writes with `--report-trx`, as bit Boilerplate's do, so a test that `[Retry]` runs again counts once, by its last try.

It exits with code 3 when a check fails and lists what to fix, or says the change is ready for a pull request.

## bit outdated

```bash
bit outdated
bit outdated --check
bit outdated --newest
```

Lists the versions the project pins that have a newer one out, with the file and line of each pin, and changes nothing. It reads the project's own files, not build output, `node_modules`, the files git ignores or a git worktree inside the project's folder, like the ones an AI agent makes in `.claude/worktrees`: NuGet packages and MSBuild SDKs (`Directory.Packages.props`, project files, `global.json`'s `msbuild-sdks`, `dotnet-tools.json`), npm packages (`package.json`), GitHub Actions (`uses:` in the workflows, read from the version comment of a pin by commit) and the .NET SDK in `global.json`, which is compared within its own .NET version, since moving to the next one is the template's upgrade (`bit diff`). A stable pin is compared with stable versions, whatever their major. A pin on a prerelease is compared with prereleases until a stable newer than it is out, and then with stable versions; `--prerelease` compares every pin with prereleases. bit platform's own packages (`Bit.*`) are compared with the versions bit Fabric's release notes list, prereleases included, rather than with every version on nuget.org, and are left unchecked, with a warning, when bit Fabric can't be reached. An action pinned to a major version, like `@v5`, already takes that version's newer releases. A NuGet package whose newer major supports only newer .NET versions than the project's, by the groups of its nuspec, as EF Core 11 does .NET 11 alone, is passed over for the newest one that supports it. It asks nuget.org, bit Fabric, the npm registry, GitHub and Microsoft's release index, with the GitHub CLI's sign-in when there is one. `--check` exits with code 3 when a pin that isn't held is outdated.

**In a project bit Boilerplate made**, the NuGet packages it brought, direct and transitive, move no higher than the versions that bit Boilerplate version restores on the project's .NET version: its package caps, which bit Fabric keeps (`api.bitfabric.co/api/v1/ReleaseNotes/GetPackageCaps/<version>`) and writes when the version is published, by restoring projects made with its `bit new` with every option that brings a package. bit Fabric and the demos run those versions before a release is announced, so a broken one, such as a MAUI patch, never reaches a project through bit outdated, and newer ones come with the next bit Boilerplate, through `bit diff`. That includes bit platform's own packages that bit Boilerplate brought, which move with it. A version above a cap that the project pins already stays: bit outdated never offers a lower one. The packages the project added itself move as above, and `Bit.*` ones to the newest bit Fabric lists. Without an answer from bit Fabric, or for a version it keeps no caps for, nothing tells the two apart, so bit outdated checks no NuGet package and says why. `--newest` moves bit Boilerplate's packages to their newest too, as bit platform's own repositories do, since bit Fabric and the demos are the first to run a newer one. bit outdated reads the project's version and .NET version from its `bit.json`.

**A vulnerable version** never stays. When NuGet's audit data (the vulnerability data nuget.org publishes for `dotnet restore`) names the version a pin would end on, bit outdated offers the nearest version above it that it doesn't, past the caps and any skip, and marks it as a security fix with the advisory. A move off a pin the audit data names is marked as a security fix too, whatever version it goes to.

**A version that failed** is a row of `.github/dependency-holds.md`, the one next to the workflows bit outdated reads. bit outdated passes over that version, lists the pin as held with the reason, and `--check` doesn't fail on it. Only that version is skipped: a newer one is offered again, and once every pin it covers is past it, bit outdated says the row can go:

```markdown
| Package | Skip | In | Why |
|---|---|---|---|
| Microsoft.Extensions.* | 11.0.1 | net10.0 | A .NET 10 project fails with CS0757. |
```

- **Package**: a package, an action or `dotnet-sdk`; `*` matches any part of the name.
- **Skip**: the one version that failed.
- **In**: a folder, from the folder that holds `.github`, or a .NET version such as `net10.0`, which takes the pins of that version's group in `Directory.Packages.props` (`Condition="'$(framework)' == 'net10.0'"`), as bit Boilerplate's own has, or every pin of a project made for it; empty for all of it.

bit Boilerplate ships the rows it needs, and its `dependency-update` skill adds one when a version fails and deletes it once the pin is past it.

## bit translate

Fills in the missing translations of `.resx` files with an OpenAI-compatible LLM, and keeps the existing ones:

```bash
bit translate
bit translate --language fa --language de
bit translate --check
bit translate --dry-run
```

It reads `Bit.ResxTranslator.json` from the current folder or the nearest one above it (or `--config <file>`):

```jsonc
{
  "DefaultLanguage": "en",
  "SupportedLanguages": [ "nl", "fa", "sv", "hi", "zh", "es", "fr", "ar", "de" ],
  "ResxPaths": [ "/src/**/*.resx" ],
  "OpenAI": {
    "Model": "gpt-4.1-mini",
    "Endpoint": "https://api.openai.com/v1",
    "ApiKey": null
  }
}
```

- `ResxPaths` are globs relative to the config file's folder, for the base `.resx` files.
- Put the key in the `OpenAI__ApiKey` environment variable rather than in the file. `OpenAI__Model` and `OpenAI__Endpoint` work too. Without a key it fails when a translation is missing, and succeeds when none is.
- Any OpenAI-compatible endpoint works: OpenAI, Azure AI Foundry (`https://YOUR_AZURE_FOUNDRY.services.ai.azure.com/openai/v1`), Google AI Studio (`https://generativelanguage.googleapis.com/v1beta/openai`), xAI (`https://api.x.ai/v1`).
- An optional `ChatOptions` section sets the model's options, such as `"Temperature": "0"`. If the model doesn't support that temperature, bit translate asks again without it.
- Strings go in batches of 250. A translation that drops or renumbers a `{0}` placeholder is asked for once more, and left out if it's still wrong, which fails the run; the next run tries it again. Characters XML can't hold are removed from each translation.
- `--check` calls no model and exits with code 3 when anything is missing, for CI.

In a pipeline:

```yaml
- name: Install the bit CLI
  run: dotnet tool install --global Bit.Cli --version 12.0.0-pre-04

- name: Translate .resx files
  env:
    OpenAI__ApiKey: ${{ secrets.OPENAI_APIKEY }}
  run: bit translate
```

## bit decode

Reads a stack trace of an app minified by [Bit.Minifier](https://github.com/bitfoundation/bitplatform/tree/develop/src/Toolings/Minifier) back into the names its source has:

```bash
bit decode bit-minifier.map trace.txt
bit decode < trace.txt
```

Without a map, the newest `obj/**/bit-minifier.map` under the current folder is used. Without a trace file, the trace is read from standard input.

The map's first line names the Bit.Minifier that wrote it, and `bit decode` runs that version from the NuGet cache, restoring it first when it isn't there, so a map is always read the way it was written.

## bit keys

Creates the keys and certificates a bit Boilerplate project signs and encrypts with:

```bash
bit keys vapid
bit keys certificate --production -o ../keys
bit keys certificate --rotate -o ../keys
bit keys android
bit keys apple --issuer-id 57246542-96fe-1a63-e053-0824d011072a --key-id 2X9R4HXF34 --private-key AuthKey_2X9R4HXF34.p8
bit keys apple --issuer-id 57246542-96fe-1a63-e053-0824d011072a --key-id 2X9R4HXF34 --private-key AuthKey_2X9R4HXF34.p8 --sign-in-with-apple
```

`bit keys vapid` prints a new key pair for web push notifications: the public key goes in `AdsPushVapid:PublicKey` of Client.Web, the private key in `AdsPushVapid:PrivateKey` of the server.

`bit keys certificate` creates the `AppCertificate.crt` and `.key` the server signs tokens and encrypts its Data Protection keys with, RSA 3072 with SHA-256:

- In a project, without options, a development one (`OU=Development`) in Server.Api's folder. `--production` makes one for a deployed app (`OU=Production`, valid for a year), and refuses a folder where git would commit its private key.
- `--rotate` renames the current pair to `AppCertificate.<date>.crt` and `.key`, which the server keeps trusting for what it signed, and creates a new one with the same subject.
- `--pfx` also writes `AppCertificate.pfx` behind a generated password. `--list` shows the folder's certificates, which one is active, their key ids and when they expire.

`bit keys android` creates the keystore that signs the Android app for Google Play: an RSA 2048 key valid for 30 years under the project's name as its alias, with one generated password for the keystore and the key. It goes to `~/.bitplatform/keys/<project>` or `-o <file>`, never into the repository, and in a project its SHA-256 fingerprint is added to `assetlinks.json` for the app's id, in every `.well-known` folder [the project has](#the-parts-of-a-project). Google Play only takes updates signed with the same key, so save it and its password somewhere safe.

`bit keys apple` creates the signing the CD needs to publish the iOS app, without a Mac, through the App Store Connect API:

- It needs a team API key with the Admin role, made in App Store Connect under Users and Access, Integrations: its issuer id, its key id and the `AuthKey_<key id>.p8` file App Store Connect lets you download once.
- Registers the bundle id for iOS when the team doesn't have it yet. In a project's folder the bundle id is the `ApplicationId` of its Client.Maui project; elsewhere pass `--bundle-id`.
- Turns on the capabilities the app's entitlements need that the bundle id lacks, a new one or one the team already has, before it creates the profile: a profile grants only the entitlements whose capability its bundle id has on, and App Store Connect refuses an app signed with others. The entitlements are those of the `.plist` the iOS app's Release build signs with, the `CodesignEntitlements` the project's Client.Maui sets for iOS outside Development (`Platforms/iOS/Entitlements.Production.plist` in bit Boilerplate), or `--entitlements <file>`. `aps-environment` needs `PUSH_NOTIFICATIONS`, `com.apple.developer.associated-domains` needs `ASSOCIATED_DOMAINS`, `com.apple.developer.applesignin` needs `APPLE_ID_AUTH`, `com.apple.security.application-groups` needs `APP_GROUPS`, and so on for the capabilities App Store Connect lists. It names the ones it turned on, warns about an entitlement it knows no capability of, and says so when it had no entitlements to check, outside a project without `--entitlements`. Turning on `APP_GROUPS`, `ICLOUD` or `APPLE_PAY` doesn't assign the app groups, iCloud containers or merchant ids the entitlements name, which the App Store Connect API can't do: assign them to the bundle id on the [Apple Developer site](https://developer.apple.com/account/resources/identifiers/list), then edit and save the profile there, since a profile carries only what its bundle id had when it was made.
- Creates a new private key, an Apple Distribution certificate for it, and an App Store provisioning profile for the bundle id and that certificate, named `<bundle id> App Store` or `--profile-name`. A profile with that name is replaced. When the profile can't be created, the new certificate is revoked again.
- Writes `<bundle id>.p12`, the certificate with its private key behind a generated password, and `<bundle id>.mobileprovision` to the current folder or `-o <folder>`. It never overwrites a `.p12`, which may be the only copy of a certificate's private key.
- Prints the password, only this once, the team id, and the CD secret or variable each value goes in: `APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_BASE64` (the `.p12` in base64), `APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD`, `APPSTORE_API_KEY_ISSUER_ID`, `APPSTORE_API_KEY_ID`, `APPSTORE_API_KEY_PRIVATE_KEY`, `IOS_CODE_SIGN_PROVISION` and `APP_ID`.
- `--sign-in-with-apple` also makes the bundle id a primary App ID with Sign in with Apple (`APPLE_ID_AUTH` with `PRIMARY_APP_CONSENT`) before the profile is made, which bit Boilerplate's Sign in with Apple needs although the app's entitlements don't ask for it: it is Apple's web flow, whose Services ID needs a primary App ID. The App Store Connect API can't create a Services ID or a key, so it prints what to do for them at the Apple Developer site: the Services ID to add, its primary App ID, and each GitHub environment's domain and return URL (`<SERVER_API_ADDRESS or SERVER_ADDRESS>/signin-apple`), read with the GitHub CLI when it's signed in to the repository.

Apple allows a team only a few distribution certificates. When the team has them all, `bit keys apple` lists them: revoke one that no build signs with anymore in the [Apple Developer site](https://developer.apple.com/account/resources/certificates/list) and run it again. Apps already in the App Store keep working.

## bit aot-profile

Writes the profile that profile-guided AOT compiles a Blazor WebAssembly app with. Compiling every method ahead of time makes the app fast but its download much bigger. With a profile, only the methods the app really runs are compiled and the rest stay on the interpreter, so the download stays small and the code that runs is still compiled.

```bash
bit aot-profile src/Client/MyApp.Client.Web/MyApp.Client.Web.csproj -o app.aotprofile -p:InvariantGlobalization=true
dotnet publish src/Client/MyApp.Client.Web/MyApp.Client.Web.csproj -c Release -p:RunAOTCompilation=true -p:InvariantGlobalization=true -p:WasmAotProfilePath=app.aotprofile
```

1. Publishes the project in Release on the interpreter, with Mono's AOT profiler in it. Pass the `-p` properties the AOT publish gets: both publishes then trim alike and, with Bit.Minifier, minify to the same names, and the profile names methods by those names.
2. Starts it. A server project runs on a free local port. A standalone Blazor WebAssembly app is served from its `wwwroot` by the browser itself at `--origin`, `http://localhost:5000` by default; pass the address the app is deployed at when its API only accepts requests from there. At that address, a request for a file the publish lacks, like a call to an API the app reaches at its own address, goes on to that address.
3. Opens it in a headless Chromium, Chrome or Edge without its service worker and waits for .NET to start on the start page (`--path`, `/` by default); an `InteractiveAuto` app's first visit runs on the server and only downloads .NET, so the page is loaded once more to run it on WebAssembly. That page runs the startup every page shares, like the DI setup, the layout and the first render, which is what the profile is for: each page more adds its own code, and so makes the download bigger. `--max-pages <n>` follows the app's links to more pages, and warns when it stops with pages left that the visited ones link to. Then it does the `--step`s, each a path, `click:<css selector>`, `key:<key>`, `wait:<milliseconds>` or `file:<path>|<css selector>`, which gives that file input the file as if it were picked in the browser's dialog. A page only loaded runs what it renders; code that runs on what the user does, like reading a dropped file or a switch flipped, gets into the profile only through steps that do it. A page or step that reloads the app is left out and the visit starts over without it; a link into another language, like `/fa-IR/...`, leaves out every page of that language. Mono's profiler writes the profile once, the first time anything reads a .NET exception's stack trace: when a page or step does that, bit keeps what was written, warns, and loads the next page (or path step) as a new document, whose runtime profiles afresh, so the pages after it are still in the profile; the clicks, keys and files between it and that page are not.
4. Writes the profile: every method that ran, every `[UnmanagedCallersOnly]` method, which the compiled app calls directly and can't run without, every method with more than 8 parameters (not counting `this`), and with `--include <assembly>` every method of that assembly, run or not. Compiled code can't call a method with that many parameters on the interpreter unless the build made a wrapper for its exact signature, and an interface call sets up every method sharing its slot, called or not: EF Core's command logger, left on the interpreter, stops the app with a Mono assertion at `interp.c` the first time it runs a command. Such methods are few, so compiling them all costs little. A method of a generic type is compiled for every instantiation of that type the profile has a method of; a generic method, only for the instantiations that ran, since nothing in the assembly says which ones the app makes. It also adds every virtual method of the generic classes a method ran in, and of their generic base classes, for the same type arguments when at least one of them is a reference type or a generic struct of one, like `KeyValuePair<string, string>`. Mono's profiler leaves out what runs in an instance over an array, like the `Dictionary<string, byte[]>` a prerendered app's persisted component state is read into, and such an instance runs on the code the instances over reference types share: compiled in part, the app could call from compiled code into an interpreted override, which fails with `function signature mismatch` and stops the app before it's interactive. The other way round, the interpreter calls compiled code through a wrapper for the callee's signature, and two kinds of callee have none: one that passes or returns by value a struct holding an `[InlineArray]`, like the `BitVector256` every `SearchValues` of chars is built with, and an `[UnsafeAccessor]` method, like the setters System.Text.Json's source generator writes for init-only properties. Code the run never reached that calls one stops the app with a Mono assertion at `interp.c` (Mono's AOT log says `AOT NOT FOUND: (wrapper other) object:gsharedvt_out_sig` right before it) - a feature first used after the run, like an AI chat reading its first answer. So it adds every method whose IL calls one, wherever the run went: compiled, it calls the callee directly. A caller that is a generic method is added only for the instantiations the profile has of its class's other generic methods with as many type parameters; one with no such sibling in the profile, and a generic method of a generic type, isn't added, so a step that runs it while the profile is collected is the way to get it compiled. On .NET 11.0.0 the build can also lack the wrapper for a generic method it compiled for reference types, which nothing here finds ([dotnet/runtime#138806](https://github.com/dotnet/runtime/issues/138806)): Bit.BlazorUI.AI's components, first rendered after the run, call Bit.BlazorUI's cascade that way, so bit compiles Bit.BlazorUI.AI whole whenever the app has it, as if `--include` named it. Each count it prints is how many of that kind the profile holds, whether the run had already put them there or not.

The app needs no change for it. The browser is Playwright's Chromium when it's installed (`bit setup` installs it for a bit Boilerplate project's UI tests), then Chrome, then Edge, or `--browser <path>`. The publish goes to the temp folder and is deleted at the end.

Collect the profile in the job that publishes the app, right before the AOT publish, rather than keeping one in the repository: a profile describes one build of the app.

## bit license

A project made with `bit new` has a license in its `bit.json`, from bit Fabric, which bit checks before every command that works on the project. The check needs no network and reads nothing about your computer: the license is signed text that names the project's id (`projectId` in `bit.json`) and the first commit of its git history, and bit checks the signature with the public keys it carries, the id, and that the commit is in this repository's history.

```bash
bit license                 # the project's license, or its trial when it has none, and the link to its license page
bit license bfl1.ey...      # saves a license in bit.json, once bit has checked that it's this project's
bit license --same-project  # the license names another repository's first commit: this is the same project in a new one
bit license --new-app       # ... or a new app, which gets an id of its own
```

- `bit new` gives the project its id before the first commit, and right after it asks bit Fabric for a 30-day trial, which it commits in `bit.json`. Nobody signs in for it. The request names the project's id, name and first commit, the bit and bit Boilerplate versions, while telemetry isn't off the options the project was made with (see [Telemetry](#telemetry)), and in CI which CI it runs in, which bit Fabric only uses to count those trials apart: the trial, and the check, are the same in CI as anywhere else. Without a connection, `bit new` finishes anyway and says so in one line, and the project has no license yet. `bit license` then asks for the trial again. When bit Fabric refuses one, such as a second trial for the same repository, bit prints its reason.
- `bit new --project-id <id>` gives the project that id instead of a new one, for a project made again on every run that keeps one identity. The id alone gives nothing: when bit Fabric already has a trial for it, that trial names the first commit of the project it was made for, so bit doesn't keep it, and the project needs a license of its own. The template's demos, which CI makes with `bit new` on every deploy, start their history with an empty commit that is the same in every run, and save the demo's license with `bit license`.
- A trial is silent for its first 14 days. Then each command says when it ends, with the link, and once it has ended, the commands that need a license stop with the link.
- The link, `https://app.bitfabric.co/license?...`, opens a page where you sign in and get the project its license, free for your first project. When someone is at the terminal (not in CI, not an AI agent, input not redirected), the link of a command that stops also carries a one-time code: bit waits there for up to 10 minutes, saves the license in `bit.json` as soon as it's issued for that code and goes on with the command. Otherwise it only prints the link, and the page shows the `bit license <license>` line to run. Commit `bit.json` then, so your team and CI have the license too.
- A license says when it is 30 days from its end, with the link to renew it, and once it has ended bit keeps working for 14 more days, saying so with each command.
- A license that was changed, belongs to another project, or is of a kind only a newer bit knows counts as none, and the commands stop with the link that gets this project its own.
- A license whose first commit isn't in this repository's history stops them too, and `bit license` asks which it is. The same project in a new repository keeps its id and gets a new license. A new app, made from a copy, gets an id of its own in `bit.json` and the AI tools' MCP settings, and a trial; one made with [bit copy](#bit-copy) has them from the start. Where nobody can answer, `--same-project` or `--new-app` does. `git replace` and the old grafts file don't count when bit looks for the commit.
- When a license wouldn't help, bit gives no link and says what to do first: install git, commit the project, get the rest of a shallow clone's history, or set this computer's date, when it's before the day the license was issued.
- In a shallow clone without the first commit, such as most CI checkouts, bit says once per command that `git fetch --unshallow` lets it check, and goes on.
- A command that stops for the license exits with 1. These never check: `bit new`, `bit setup`, `bit update`, `bit license`, `bit about`, `bit telemetry`, `bit trust`, `bit decode`, `bit remove`, `bit worktree`, `bit share`, `bit hook`, `bit extension`, `--help` and `--version`. A project on bit Boilerplate 11.0.0-pre-24 or later is checked with or without a `projectId`: without one, its commands stop and say that `bit license` gives it one. A project on an older bit Boilerplate, which never had an id, bit Boilerplate's own source folder (the one with `.template.config/template.json`) and a folder without a `bit.json` have nothing to check.

## The parts of a project

bit finds a project's parts where bit Boilerplate puts them. A project that renamed, moved or split one names it with an option, and a command that finds no part where it looked says so and names the option, instead of leaving that step out.

| Part | Where bit looks | Option | On |
|---|---|---|---|
| The project | The current folder. `copy`, `migration`, `db`, `api`, `check`, `outdated`, `keys certificate`, `keys android` and `pipeline` take the nearest folder with a `*.Web.slnf` or `*.slnx`, it or one above it | `--project <folder>` | `run`, `doctor`, `migration`, `db`, `api`, `check`, `outdated`, `keys certificate`, `keys android`, `keys apple`, `pipeline`, `diff`. `setup`, `clean` and `rename` take the folder as an argument |
| Server.Api | `src/Server/<name>.Server.Api` | `--server-api <csproj>` | `setup`, `run`, `migration`, `db`, `api`, `check`, `keys certificate`, `pipeline` |
| Server.Web | `src/Server/<name>.Server.Web` | `--server-web <csproj>`, repeatable | `setup`, `run` |
| The Aspire AppHost | `src/Server/<name>.Server.AppHost` | `--apphost <csproj>` | `setup`, `run`, `doctor`, `db` |
| Client.Core | `src/Client/<name>.Client.Core` | `--client-core <folder>` | `setup`, `doctor` |
| The web apps | Every Blazor WebAssembly project under `src/Client` | `--web <csproj>`, repeatable | `setup`, `doctor` |
| Client.Maui | `src/Client/<name>.Client.Maui` | `--maui <csproj>` | `setup`, `run`, `rename`, `keys android`, `keys apple`, `pipeline` |
| Client.Windows | `src/Client/<name>.Client.Windows` | `--windows <csproj>` | `setup`, `run` |
| Client.Linux | `src/Client/<name>.Client.Linux` | `--linux <csproj>` | `setup`, `run` |
| `assetlinks.json` and `apple-app-site-association.json` | Every `wwwroot/.well-known` folder under `src/Client` that has one of the two | `--well-known <folder>`, repeatable | `keys android`, `pipeline` |
| The api's documents | `openapi`, in the project's folder | `--openapi <folder>` | `api` |
| The app's version | `<Version>` in `src/Directory.Build.props` | `--version <version>` | `api` |

- A project that isn't at the template's path is still found when the project's `.slnx` lists one whose file name ends the same way, like `backend/Shop.Server.Api.csproj` for Server.Api. The option is for the rest: one with another name, or one of several.
- An option that takes a `.csproj` takes its folder too, when the folder has one `.csproj` or one with the folder's name, and a relative path is from the current folder, or else from the project's. A path that isn't there stops the command.
- With more than one `--server-web`, `bit run` and `bit setup` start them all without Aspire, and open the first. `dotnet run` builds a server an option names, which may be outside the `.Web.slnf` bit built. With Aspire they wait for each one's resource, which bit reads from the AppHost: the `AddProject` call that names the project. The template's names, `serverweb` and `serverapi`, stand only for the template's own servers.
- `bit keys android` and `bit pipeline` add the Android key's fingerprint, and `bit pipeline` the iOS app, to every `.well-known` folder, since a project may serve more than one web app. When they find none, or don't know the app's id, they say that the app's links won't verify, and `bit pipeline` gives the fingerprint or the app to add by hand.

## Staying up to date

`bit new` creates every project from the newest bit Boilerplate, a prerelease as well as a release. As it starts, it looks up the newest bit: the newest version bit Fabric's release notes list (`api.bitfabric.co/api/v1/ReleaseNotes/GetVersions`, the list the `GetBitFabricReleases` tool reads too) that this machine's NuGet sources have. A version on NuGet that the list leaves out, such as a prerelease with a problem, is never one bit moves to, and without an answer from bit Fabric, within 5 seconds, bit stays as it is this time. When a newer one is out, it installs it next to itself in `~/.bitplatform/cli`, and the same command carries on with it in the same terminal, so nothing is asked twice. When the run ends, the installed global tool updates to that version in the background, with its log in `~/.bitplatform/logs`.

- `--template-version <version>` hands the run to the bit of that version, which knows that template best, and leaves the installed bit as it is.
- It never happens in CI, with `--template-package`, under `dnx`, which runs the version you ask it for, or in a build from source, so CI and local builds always run the code they were built from.
- `--no-update`, or `BIT_CLI_NO_UPDATE=1`, keeps the bit you have, and `BIT_CLI_VERSION=<version>` creates it with that bit, as `--template-version` does.
- `bit update` updates the installed bit on request. `bit update --check` only prints the newest version, changing nothing: bit Boilerplate and the `Bit.*` packages ship under the same version, so it is the newest release a project can move to, the one its skills read.
- In a project's folder every command keeps bit up to date as well, as the next section describes.

### The bit a project works with

In a project's folder, or any folder under it, bit runs the project's commands with the newest bit that works with the project. Before it runs a command it reads the nearest `bit.json`, which records the bit Boilerplate version the project is on:

- A bit older than that version is too old for the project, which may rely on what bit only got in that version. It gets a newer one right away.
- A bit that works with the project looks for a newer one once a day.
- A bit can also be too new. A change that stops bit from working with projects made from an older bit Boilerplate records it in bit: from which bit version on, a project has to be on which bit Boilerplate version at least. In a project older than that, the newest bit from before that change runs the commands, until the project is upgraded. The list is `OldestProjects` in `ProjectBit.cs`, and a line names the next version, the one the change ships in.
- A project can name the newest bit it runs with by hand, for a bit that turns out not to work with it before bit knows:

```json
"cli": {
    "maxVersion": "11.4.0"
}
```

When another bit is the one to run the command, bit takes it from `~/.bitplatform/cli` when it is already there, otherwise from this machine's NuGet sources, one version bit Fabric's release notes list (as above; a version older than the list's first, which it doesn't speak for, comes from NuGet alone). Without an answer from bit Fabric, only a bit already in `~/.bitplatform/cli` runs it, and the same command carries on with it in the same terminal, with the same exit code. When that one is newer than yours, the installed global tool also updates to it once the run ends, so the next command runs directly. When it is older, yours stays installed, and only that project's commands run with the older one.

When the project is on an older bit Boilerplate than the newest bit, bit says so with every command, and `bit diff` shows what changed.

### Locking a bit

A team can hold a project on one bit, so nothing moves it:

```bash
bit update --lock 11.3.0
bit update --lock
bit update --unlock
BIT_CLI_VERSION=11.3.0 bit run
```

- `bit update --lock <version>` writes it into the nearest `bit.json`, as `"cli": { "version": "11.3.0" }`; without a version, it locks the bit that runs it. Commit `bit.json`, so the whole team and CI run it too. `bit update --unlock` takes it out.
- In that project every command runs with that bit, from `~/.bitplatform/cli` or NuGet as above, in CI and under `BIT_CLI_NO_UPDATE` too. No newer bit is looked for, and the installed one isn't updated by it. When it can't be downloaded, the command stops rather than run with another bit.
- `BIT_CLI_VERSION=<version>` runs one command with that bit, in any folder, before a project's lock: `$env:BIT_CLI_VERSION = '11.3.0'` in PowerShell.
- A version the project's bit Boilerplate doesn't work with, one older than it or past its `maxVersion`, is refused, both when it is locked and when a command would run with it, with what the project needs.
- `bit diff` runs with the locked bit too: unlock, or lock a newer one, to move the project to a newer bit Boilerplate.

- `bit diff` always runs with the newest bit of all, and looks for it every time. It upgrades the project to the version of the bit that runs it, so an older one would stop at its own version.
- Every command does this except `bit new`, which always takes the newest bit, and `bit remove`, `bit worktree`, `bit decode`, `bit trust`, `bit share`, `bit update`, `bit about` and `bit telemetry`, which don't read the project. `bit --version` and `--help` are the installed bit's own.
- It happens before bit reads the command, so a command or an option that only the other bit knows still reaches it, exactly as it was typed.
- `bit setup`, `bit clean`, `bit rename` and a command with `--project` go by the folder they're given, not the one they run in. `bit setup` with a repository's address checks right after cloning it.
- bit looks the other bit up, and downloads it, from its own folder, so the project's `global.json` and `NuGet.config` have no say in it: it works before the project's .NET SDK is installed.
- A stable bit moves to a prerelease as well: bit Fabric's release notes list only the prereleases a project may move to, so the newest one they list that NuGet has is the newest bit, whatever bit you have.
- When a bit the project needs can't be found or downloaded, such as without a connection, bit says so and goes on with the one you have. It doesn't try again for 15 minutes, so the commands in between don't wait for it. The same goes for a newer bit that was found and couldn't be downloaded, while a look that finds nothing newer isn't repeated until the next day. An update of the installed bit that didn't get through is tried again an hour later.
- Ctrl+C is the other bit's to handle, as if you had run it yourself, and a SIGTERM sent to bit is passed on to it.
- In CI, under `dnx`, in a `--tool-path` install and with `BIT_CLI_NO_UPDATE=1`, bit runs the version you gave it: it never looks for a newer one, and only says so when the project needs another one. A build from source doesn't check.
- A copy a project used stays in `~/.bitplatform/cli` for 30 days after its last use. `bit new` deletes the others once the installed bit is at least as new. A copy that turns out to be broken is removed, and the next command gets it again.

## What it changes on your machine

- **Tools** you tick, with `winget` on Windows, Homebrew on macOS, installed when it's missing, and apt, dnf or pacman on Linux; ticking one accepts its license terms. Node.js comes from NodeSource's package source on Debian and Ubuntu, and Docker Engine from Docker's own; with pacman the whole system is updated too. A Node.js version manager you already have installs Node.js instead, and makes it the default. bit shows the commands that need `sudo` before it asks for your password, and every command is in its log, in `~/.bitplatform/logs`.
- **The telemetry of a tool bit installs**, turned off, never that of a tool you already had: `gh config set telemetry disabled` for the GitHub CLI, `brew analytics off` for Homebrew, before it installs anything else, `ASPIRE_CLI_TELEMETRY_OPTOUT=true` for the Aspire CLI and `DOTNET_CLI_TELEMETRY_OPTOUT=1` for a .NET SDK: among your user's environment variables on Windows, and on macOS and Linux in your shell's profile, the one Aspire's installer has just added its `PATH` line to, once, however often bit installs it. The .NET SDK's variable covers the SDKs you already had too, and leaves bit's own telemetry as it is. VS Code keeps its own, which its settings turn off.
- **The .NET SDK** a project pins, next to the SDKs you already have: with `winget` on Windows (Microsoft's `dotnet-install.ps1` when winget doesn't list that build yet), Microsoft's installer package on macOS after checking it's signed by Microsoft, and Microsoft's `dotnet-install.sh` on Linux. Where your `dotnet` is in a folder of your own, the script puts the SDK there, without administrator rights.
- **VS Code extensions**: Claude Code and the ones the project's `.vscode/extensions.json` recommends when it has that file, only the missing ones, with `code --install-extension`.
- **Playwright's Chromium**, in Playwright's own browser folder, with the driver the project's tests were built with.
- **A container runtime**, when you tick it: on Windows, Podman for your user only, its WSL machine, and a sign-in entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` that starts that machine; on macOS, Colima, the docker CLI and buildx, with Colima started at sign-in by `brew services`; on Linux, Docker Engine, which starts with the computer, and your user joins its `docker` group, whose members can do what root can.
- **Windows settings**, when you tick them: long paths, the Virtual Machine Platform for WSL, and for the native apps developer mode and the Windows Hypervisor Platform.
- **The HTTPS development certificate**, made and trusted for your user with `dotnet dev-certs https --trust`, so your browser opens `https://localhost`.
- **nuget.org**, added or turned on among your user's package sources when no other feed is turned on.
- **Podman's machine on Windows**, only when it gives containers no memory limits and you tick its repair: Podman, `crun` and `containers-common` inside it are updated, its `/etc/wsl.conf` turns on WSL's systemd, `/root/bootstrap` becomes Podman 6.2's, and `/usr/local/bin/enterns` and `/etc/profile.d/enterns.sh` move to `/root/podman-legacy-systemd`, next to copies of the old `wsl.conf` and `bootstrap`. `999-wsl3-systemd-cgroups.conf` in the machine's `/etc/containers/containers.conf.d`, which Podman 6 shares with `%APPDATA%\containers\containers.conf.d`, has Podman use systemd's cgroups. The machine restarts, so its running containers stop; its volumes and images stay.
- **The Android SDK and Java**, for the Android app, through .NET for Android's `InstallAndroidDependencies`, into the ones its build already finds. On a machine with neither, the SDK goes into `~/Android/Sdk` (`~/Library/Android/sdk` on macOS, `%LOCALAPPDATA%\Android\Sdk` on Windows) and Java into `~/android-toolchain/jdk`, where .NET for Android looks for them.
- **The Android emulator**, only when `bit run android` finds no device: the emulator and a system image in the Android SDK, and a virtual device in `~/.android/avd`.
- **Container images** the project's AppHost uses, which Docker or Podman pulls during the first Aspire start and keeps.
- **Administrator rights**: on Windows, the steps that need them (long paths, WSL, installers that need admin) run in a second bit that Windows starts as administrator, so Windows asks once. It takes commands only from the bit that started it, gives each one a time limit, ends after the last one, and Ctrl+C stops it. `bit remove` asks for them only when a folder can't be deleted without them, and uses them for that folder alone. On macOS and Linux, `sudo` asks for your password once, before the first step, for the tools, the build support and the browser's libraries that need it. Without a terminal, bit never asks, and lists the commands it leaves to you.
- **A private GitHub repository**, only with `--github-repo`, on the account you sign in with. The GitHub CLI keeps that sign-in, and git uses it to push.
- **Trust entries**, only for the folder `bit new` created or the one you pass to `bit trust`: `projects` in `~/.claude.json`, `trustedFolders` in `~/.copilot/config.json`, `[projects]` in `~/.codex/config.toml`, `~/.gemini/trustedFolders.json`, and VS Code's trust store in `~/.vscode-shared/sharedStorage/state.vscdb` (only while VS Code isn't running). Each file keeps everything else in it. To undo, delete the entry, or use each tool's own trust settings.
- **bit itself**, when a newer version is out or a project needs another one: a copy for the run in `~/.bitplatform/cli`, then, when that copy is newer, `dotnet tool update --global Bit.Cli` once the run ends.
- **Secrets, environments and pull request and Actions settings** of your GitHub repository, only with `bit pipeline`, after you confirm or with `--yes`.
- **oasdiff**, for `bit api`, and **cloudflared**, for `bit share`, in `~/.bitplatform/tools`. `bit new` and `bit setup` install cloudflared with the other tools, unless `--tools` leaves it out or `--no-tools` is given, and CI never gets it. cloudflared reports its own crashes to Cloudflare through Sentry, which it has no setting to turn off.
- **The project's development database**, only with `bit db reset`, after you confirm or with `--yes`: its container and data volume, or its SQLite file.
- **Worktrees**, with `bit worktree`: `add` creates a folder next to the repository and a branch in it, and `remove` deletes one.
- **Its own folder**, `~/.bitplatform`: `settings.json`, `projects.json` with the settings you made for one project, the template cache, logs, the repositories `bit diff` creates, and in `keys` the keys `bit pipeline` and `bit keys android` create, which only your user can read on macOS and Linux.

## Telemetry

bit sends the bit platform team what it needs to fix failed runs and see how bit is used: whether each step worked and how long it took, error codes like `NU1301`, which check refused a command, like `folder-not-empty` or `name-missing`, the type and stack trace of a crash, the OS, .NET and bit versions, the bit version a run was handed over from, whether it runs in CI, through `dnx` or for a coding agent, which hardware warnings it showed, and the template options, platforms, tools and IDE you pick, and translation volumes. A random ID, made on the first run, ties one machine's runs together, and a run in a project carries the `projectId` of its `bit.json`, the id its license names, so the bit platform team can help the team that holds it. Turning it off, with `bit telemetry off` or `bit telemetry errors`, the same, leaves out everything but a failed run's error report, which bit sends at every setting.

It never sends project names, paths, user or machine names, file contents, `.resx` text, prompts, API keys, environment variable values, feed URLs, git remotes, exception messages or the output of the tools it runs.

Each run is also counted in two metrics, which carry only fields of those error reports and aren't sent while telemetry is off:

- `bit.cli.command.duration`: how long a command took, with the command, how it ended (`succeeded`, `failed`, `wrong_usage`, `check_failed` or `canceled`), the check that refused it, like `no-license`, the OS, whether it was the machine's first run, and the CI or coding agent it ran for.
- `bit.cli.step.duration`: how long each step took, with the step, like `restore`, and how it ended (`succeeded`, `warning`, `skipped` or `failed`).

Neither carries the random ID, so they count runs, not machines.

A trial request to bit Fabric, from `bit new` or `bit license`, carries the project's name, which its license names. While telemetry isn't off, it also carries the template options, the choices and yes/no options but never an address you typed, and bit Fabric keeps them with the trial, with the country the request came from, so they show which parts of bit Boilerplate projects use, and where. The link that gets a project its license carries the options of its `bit.json` the same way, so a project licensed without a trial has them too, and both name the bit and bit Boilerplate versions.

Every run that fails, or has a step fail, is sent whole, at every setting. While telemetry isn't off, one in twenty of the runs that go fine is sent, the same one to both endpoints below, and counts for twenty; the two metrics count every run.

| To | Do |
|---|---|
| see the setting and why | `bit telemetry` |
| change it | `bit telemetry off` (or `errors`, the same) or `bit telemetry all` |
| change it for one project only | `bit telemetry off --project` in the project, or `--project <folder>` |
| follow VS Code | VS Code's own telemetry setting below `all` turns bit's off on that computer, in a terminal too, once bit's VS Code extension has seen it, and back on when it returns to `all` |
| drop a setting and follow the one above it | `bit telemetry default`, or `bit telemetry default --project` |
| turn it off in CI or a container | `BIT_CLI_TELEMETRY=off`, or `DO_NOT_TRACK=1` |
| see exactly what is sent | `BIT_CLI_TELEMETRY=log` prints every item to stderr as it sends it, every run included |
| cap it for a tool that runs bit for you | `BIT_CLI_TELEMETRY_MAX=errors` or `all`: bit's VS Code extension sets it from VS Code's own telemetry setting |

When more than one is set, this order decides: `DO_NOT_TRACK`, then `BIT_CLI_TELEMETRY`, then VS Code's setting at off, then the project's own setting, then yours, then the default, all, and `BIT_CLI_TELEMETRY_MAX` caps whichever decides. A run that turns telemetry off is sent as one with it off: only its error report, if it fails.

The data goes to Azure Monitor (Application Insights) and to bit Fabric's own OpenTelemetry endpoint (`https://bitfabric.co/v1/traces` and `/v1/metrics`), both the bit platform team's. A run waits a second at most for it to leave, two for a long command, a run in CI or one that failed, and nothing is kept on disk to send later. bit reads none of the `OTEL_*` or `APPLICATIONINSIGHTS_*` variables you set for your own app. A build without a telemetry endpoint, like a local one, sends nothing there; a new project's trial request still carries its template options to bit Fabric, as above.

### A project's own setting

`bit telemetry --project` keeps it in `~/.bitplatform/projects.json`, not in the project, so every clone and worktree of the project shares it and nothing is committed. The "Send bit's reports" switch on bit's VS Code extension's page changes the same setting:

```json
{
  "projects": {
    "project:4b0f5c9e-2f7a-4c1e-9a6d-1f2e3d4c5b6a": { "telemetry": "off", "name": "Shop" },
    "git:/home/me/src/shop/.git": { "telemetry": "errors", "name": "shop" }
  }
}
```

- A project is found from the folder a command works in: the nearest `bit.json` at or above it, and the nearest `.git`.
- Its key is `project:` and the `projectId` of that `bit.json`, lower-case with hyphens. A project without one goes by `git:` and its clone's git common directory: what `git rev-parse --path-format=absolute --git-common-dir` prints, with `/` between its parts, no `/` at the end, links left as they are, and lower-case on Windows.
- bit looks the project up by its id first, then by its git directory. Setting it writes under the id when there is one and takes it off the git key.
- `telemetry` is `errors` (or `off`, the same) or `all`; `name` only helps you read the file. bit keeps every other entry and field as it finds them.

## Where this build comes from

```bash
bit about
```

shows the version, the commit and the GitHub Actions run that built it. Release packages are built from this repository by GitHub Actions, which signs the bit assemblies inside them, `bit.dll` included, and attests the provenance and the SBOM of every package and of those assemblies. On Windows, `bit about` says who signed the `bit.dll` it runs once Windows has checked the signature. For a release, it also asks GitHub whether it holds a build attestation for that exact `bit.dll`, and prints the command that verifies it fully:

```bash
gh attestation verify ~/.dotnet/tools/.store/bit.cli/<version>/bit.cli/<version>/tools/net10.0/any/bit.dll --repo bitfoundation/bitfabric --signer-workflow bitfoundation/bitfabric/.github/workflows/cd-release.yml
```

## Exit codes

When a step fails, bit says right under it what it was doing: the exact command it ran, in which folder, with the environment variables it set, or for an API what it was asking for. That's enough to do the step by hand, or to tell an AI agent what to do, while bit can't.

| Code | Meaning |
|---|---|
| 0 | Done |
| 1 | A step failed |
| 2 | Wrong usage, or a value is missing |
| 3 | A check failed: `bit check`, `bit translate --check`, `bit doctor`, `bit pipeline --check`, `bit api`, `bit outdated --check` |
| 130 | Canceled |

In a terminal, bit shows its progress with a spinner and in the window's title. With `TERM=dumb` it writes plain lines instead and asks nothing, as it does without a terminal, such as for a screen reader.

## Coming from the old tools

| Before | Now |
|---|---|
| `dnx Bit.ResxTranslator` | `dnx Bit.Cli --version 12.0.0-pre-04 -- translate`, or `bit translate` |
| `dnx Bit.Minifier.Cli --decode map trace` | `dnx Bit.Cli --version 12.0.0-pre-04 -- decode map trace`, or `bit decode map trace` |
