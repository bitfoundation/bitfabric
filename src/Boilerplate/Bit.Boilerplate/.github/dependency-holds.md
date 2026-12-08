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
| Xamarin.Firebase.Messaging | 126.0.1 |  | Through Play Services Basement 118.12.0 it brings `Xamarin.AndroidX.Fragment` 1.9.0, while MAUI 11.0.10 brings `Fragment.Ktx` 1.8.9.4, and R8 fails the Android build with `FragmentKt is defined multiple times`. |
| Xamarin.Firebase.Messaging | 125.1.3 |  | Through Play Services Basement 118.11.0 it brings `Fragment` 1.9.0, as 126.0.1 does. |
| Xamarin.Firebase.Messaging | 125.1.2 |  | Through Play Services Basement 118.11.0 it brings `Fragment` 1.9.0, as 125.1.3 does. |
| Xamarin.Firebase.Messaging | 125.1.1.1 |  | Through Play Services Basement 118.10.0.3 it brings `Fragment` 1.9.0, as `Xamarin.GooglePlayServices.Auth.Api.Phone` 118.3.1.1 does. |
| Xamarin.GooglePlayServices.Auth.Api.Phone | 118.3.1.1 |  | Through Play Services Basement 118.10.0.3 it brings `Fragment` 1.9.0, as `Xamarin.Firebase.Messaging` 126.0.1 does. |
| Microsoft.Extensions.* | 11.0.1 | net10.0 | Their 11.x builds bring `Microsoft.Extensions.Logging.Abstractions` 11 into .NET 10 server projects, whose targets file turns the framework's logging generator back on, and the build fails with CS0757. |
| Microsoft.Extensions.* | 11.0.0 | net10.0 | The same, for the packages whose newest is 11.0.0. |
| CommunityToolkit.Datasync.* | 10.2.0 | net10.0 | The client brings `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5, while `Bit.Bsqlite` for .NET 10 asks for `SQLitePCLRaw.core` [2.1.13, 3.0.0), and the restore fails with NU1107. |
| Microsoft.Agents.AI | 1.29.0 | net10.0 | It asks for `Microsoft.Extensions.AI` 11.0.1, while the .NET 10 group stays on 10.11.1 (the `Microsoft.Extensions.*` rows), and the restore fails with NU1605. |
| Microsoft.Agents.AI.Hosting | 1.29.0-preview.261207.1 | net10.0 | The same, through `Microsoft.Agents.AI` 1.29.0. |
| Microsoft.Maui.Controls | 11.0.20 |  | It asks for `Microsoft.Extensions.*` 11.0.1, which nuget.org doesn't have before .NET 11.0.1 ships, and the restore fails with NU1102. |
| Microsoft.AspNetCore.Components.WebView.* | 11.0.20 |  | They ask for `Microsoft.AspNetCore.Components.WebView` 11.0.1, which nuget.org doesn't have before .NET 11.0.1 ships, and the restore fails with NU1102. |
