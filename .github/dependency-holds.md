# Held versions

Versions the dependency update skips on purpose, one row each: a version that failed. `bit outdated` passes over it, shows
the pin as held with its reason, and `bit outdated --check` doesn't fail on it. Only that version is skipped: a newer one is
tried again, and once a pin is past it, `bit outdated` says the row can go. A vulnerable version is never kept by a row. The
dependency-update skill adds a row when a version fails, with what failed, and deletes it once the pin is past it.

- **Package**: a package, an action or `dotnet-sdk`; `*` matches any part of the name.
- **Skip**: the one version that failed.
- **In**: a folder, from the folder that holds `.github`, or a .NET version such as `net10.0`, which takes the pins of that
  version's group in `Directory.Packages.props` (`Condition="'$(framework)' == 'net10.0'"`), or every pin of a project made for
  it; empty for all of it.

| Package | Skip | In | Why |
|---|---|---|---|
| Aspire.* | 17.0.0 | src/Fabric | Aspire 17 builds the projects it starts in MSBuild's multithreaded mode, where the WebAssembly SDK's `ReadWasmProps` can't run (microsoft/aspire#20709, fixed by dotnet/runtime#137426 on `release/11.0` only), so the web app never starts under `aspire start`. |
| Aspire.* | 17.0.1 | src/Fabric | microsoft/aspire#20709 is still open. 17.0.1 adds only microsoft/aspire#22576, which turns the multithreaded mode off for Windows coordinated builds; the dashboard's rebuilds and Linux and macOS builds are unchanged, and dotnet/runtime#137426 ships with the first SDK after 11.0.100. |
| CommunityToolkit.Aspire.* | 17.0.0 | src/Fabric | Moves with Aspire. |
| Xamarin.Firebase.Messaging | 126.0.1 | src/Fabric | Through Play Services Basement 118.12.0 it brings `Xamarin.AndroidX.Fragment` 1.9.0, while MAUI 11.0.10 brings `Fragment.Ktx` 1.8.9.4, and R8 fails the Android build with `FragmentKt is defined multiple times`. |
| Xamarin.Firebase.Messaging | 125.1.3 | src/Fabric | Through Play Services Basement 118.11.0 it brings `Fragment` 1.9.0, as 126.0.1 does. |
| Xamarin.Firebase.Messaging | 125.1.2 | src/Fabric | Through Play Services Basement 118.11.0 it brings `Fragment` 1.9.0, as 125.1.3 does. |
| Xamarin.Firebase.Messaging | 125.1.1.1 | src/Fabric | Through Play Services Basement 118.10.0.3 it brings `Fragment` 1.9.0, as `Xamarin.GooglePlayServices.Auth.Api.Phone` 118.3.1.1 does. |
| Xamarin.GooglePlayServices.Auth.Api.Phone | 118.3.1.1 | src/Fabric | Through Play Services Basement 118.10.0.3 it brings `Fragment` 1.9.0, as `Xamarin.Firebase.Messaging` 126.0.1 does. |
