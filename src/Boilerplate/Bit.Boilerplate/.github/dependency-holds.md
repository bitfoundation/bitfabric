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
| Xamarin.Firebase.Messaging | 126.0.2 |  | Through Play Services Basement 118.12.1 it brings `Fragment` 1.9.1, while MAUI 11.0.20 still brings `Fragment.Ktx` 1.8.9.4, and D8 fails the Android build with `FragmentKt is defined multiple times`. |
| Xamarin.GooglePlayServices.Auth.Api.Phone | 118.3.1.2 |  | Through Play Services Basement 118.12.1 it brings `Fragment` 1.9.1, as `Xamarin.Firebase.Messaging` 126.0.2 does. |
| Xamarin.AndroidX.Credentials.PlayServicesAuth | 1.6.0.3 |  | Through Play Services Auth 122.0.0.1 it asks for `Xamarin.GooglePlayServices.Auth.Api.Phone` 118.3.1.2, held above (the Android restore fails with NU1605), and brings `Fragment` 1.9.1 next to MAUI 11.0.20's `Fragment.Ktx` 1.8.9.4 (NU1608). |
| Xamarin.AndroidX.Credentials.PlayServicesAuth | 1.6.0.2 |  | Through Play Services Auth 121.6.0.2 it asks for `Xamarin.GooglePlayServices.Auth.Api.Phone` 118.3.1.1, held above, and brings `Fragment` 1.9.0, as 1.6.0.3 does with 1.9.1. |
| Microsoft.Extensions.* | 11.0.1 | net10.0 | With them, a .NET 10 server project's build failed with CS0757. dotnet/extensions' packages build there from 11.1.0 (dotnet/extensions#7062), `Microsoft.Extensions.Logging.Abstractions` 11.0.1 included, so the runtime's own 11.0.1 packages are what this row still holds. |
| Microsoft.Extensions.* | 11.0.0 | net10.0 | The same, for the packages whose newest is 11.0.0. |
| Microsoft.Agents.AI.Hosting | 1.29.0-preview.261207.1 | net10.0 | It asks for `Microsoft.Extensions.Hosting` 11.0.0 there, while the Bit packages for .NET 10 ask for `Microsoft.Extensions.*` [10.0.0, 11.0.0), and the restore of a project without Aspire fails with NU1107. |
| Microsoft.Agents.AI | 1.29.0 | net10.0 | It moves with `Microsoft.Agents.AI.Hosting`. |
| CommunityToolkit.Datasync.* | 10.2.0 | net10.0 | The client brings `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5, while `Bit.Bsqlite` for .NET 10 asks for `SQLitePCLRaw.core` [2.1.13, 3.0.0), and the restore fails with NU1107. |
| CommunityToolkit.Datasync.* | 10.2.1 | net10.0 | The client still brings `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5, and the restore next to `Bit.Bsqlite` 11.2.0-pre-01 fails with NU1107, as with 10.2.0. |
