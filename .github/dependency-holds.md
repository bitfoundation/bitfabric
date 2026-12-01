# Held versions

Versions held back on purpose. `bit outdated` shows a pin a row covers as held, with its reason, and `bit outdated --check`
doesn't fail on it. The dependency-update skill adds a row when it holds a version back and deletes it once the reason is
gone.

- **Package**: a package, an action or `dotnet-sdk`; `*` matches any part of the name.
- **Held at**: the version it stays on, or a major or major.minor whose newer releases it still takes. A pin on another
  version isn't held.
- **In**: the folder it applies to, from the folder that holds `.github`; empty for all of it.

| Package | Held at | In | Why |
|---|---|---|---|
| Xamarin.Firebase.Messaging | 125.1.1 | src/Fabric | 125.1.2 brings `Xamarin.AndroidX.Fragment` 1.9.0 while the rest of the graph brings `Fragment.Ktx` 1.8.9, and R8 fails the Android build with `FragmentKt is defined multiple times`. Lift once something else brings `Fragment.Ktx` 1.9.0. |
| Xamarin.GooglePlayServices.Auth.Api.Phone | 118.3.1 | src/Fabric | 118.3.1.1 brings `Fragment` 1.9.0 through `GooglePlayServices.Basement`, the way `Xamarin.Firebase.Messaging` 125.1.2 does. Lift with it. |
| Aspire.* | 13 | src/Fabric | Aspire 17 builds the projects it starts in MSBuild's multithreaded mode, where the WebAssembly SDK's `ReadWasmProps` can't run (microsoft/aspire#20709), so the web app never starts. Lift once it starts under `aspire start` with the newer major. |
| CommunityToolkit.Aspire.* | 13 | src/Fabric | Moves with Aspire. |
| Microsoft.Extensions.* | 10 | src/Cli | bit CLI targets `net10.0`, so it runs wherever a .NET 10 runtime is, and their 11.x builds need .NET 11. |
| Microsoft.Data.Sqlite | 10 | src/Cli | bit CLI targets `net10.0`, as above. |
| System.* | 10 | src/Cli | bit CLI targets `net10.0`, as above. |
| System.CommandLine | 2.0 | src/Cli | 2.0.x ships with .NET 10, 3.x with .NET 11. |
