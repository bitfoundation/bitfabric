# Workarounds

Code that works around a defect in a library, a tool or the platform this app builds on, until the defect is fixed where it lives. Each entry says what goes wrong, where the workaround lives, the upstream report, and how to tell the workaround can go. When an upgrade brings the fix, remove the workaround and its entry together.

<!-- One section per workaround:

## What goes wrong, as a user or a developer sees it

- **Symptom:** what goes wrong, and where.
- **Cause:** the defect, in the library's own terms.
- **Workaround:** what it does, and the files it lives in.
- **Upstream:** the report, or why there is none yet.
- **Remove when:** how to tell the fix has arrived, and how to check it.
-->

## A page that calls NotFound() while it streams stays on its loading state

- **Symptom:** a page that calls `NavigationManager.NotFound()` while its prerendered html streams, for an item that doesn't exist, could stay on its loading state, with `Cannot read properties of undefined (reading 'enhancedNavigationStarted')` in the browser's console. It happened when the html had fully arrived before `Blazor.start` ran.
- **Cause:** `Blazor.start` of .NET 10 and 11 handles the streamed not-found message before it attaches enhanced navigation, which that message needs.
- **Workaround:** `src/Client/Boilerplate.Client.Core/Scripts/blazorStart.ts` removes that message before each `Blazor.start`, so the app starts and shows not-found itself.
- **Upstream:** fixed for .NET 12 by https://github.com/dotnet/aspnetcore/pull/70526, and not in 10.0.16 or 11.0.1.
- **Remove when:** the project moves to .NET 12, or a release of its .NET version attaches enhanced navigation first. To check, remove the line, turn the shared response cache off and open such a page for an item that doesn't exist, with a Playwright route that holds `bit-bswup.js` back for two seconds, so the html is complete before `Blazor.start` runs: not-found must still show.

<!--#if (aspire == true && redis == true)-->

## Published Redis runs without persistence

- **Symptom:** in the Docker Compose project `aspire publish` writes, the persistent Redis that holds Hangfire's jobs and the distributed lock runs with `appendonly no`, so a restart of its container loses them. Running the app with `aspire start` is not affected.
- **Cause:** Aspire publishes Redis as `/bin/sh -c "redis-server ..."` and writes every `WithArgs` value after that string, where the shell takes them as its own positional parameters and `redis-server` never sees them.
- **Workaround:** `PublishAsComposeRedis` in `src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/DockerComposePublishingExtensions.cs` folds the arguments into the `-c` string, the way run mode does.
- **Upstream:** https://github.com/microsoft/aspire/issues/21400 (Aspire 13.6.4, reported 2026-10-29), fixed by https://github.com/microsoft/aspire/pull/21447 for Aspire 17.1.
- **Remove when:** Aspire's published Redis passes `WithArgs` on to `redis-server`. To check, remove `PublishAsComposeRedis`, publish and deploy, then `CONFIG GET appendonly` on the persistent Redis must still answer `yes`.

## Published DbGate can't open a Redis whose password has a `/`

- **Symptom:** on the server, DbGate doesn't open a Redis whose password has a `/`, `?`, `#` or `%` in it, and says `Invalid URL`.
- **Cause:** CommunityToolkit.Aspire.Hosting.Redis.Extensions 17.0.0 gives DbGate the Redis resource's `UriExpression`, which encodes the password (`{PasswordParameter:uri}`), but Aspire's Docker Compose publishing (17.0.2) writes the parameter's placeholder without that encoding (`redis://:${REDIS_PERSISTENT_PASSWORD}@redis-persistent:6379`), so Docker Compose puts the password into the URL as it is.
- **Workaround:** `bit pipeline` creates a deployment's Redis passwords from letters and digits, and the deploy skill (`.github/agents/deploy.agent.md`) and the CI/CD board's secrets table (`src/Workbench/Components/Pages/Boards/CiCd/CiCdFacts.cs`) keep the ones set by hand to the same, which the passwords Aspire generates in run mode already are.
- **Upstream:** https://github.com/microsoft/aspire/issues/23461. The toolkit's own part, a `rediss://` URL written by hand and Aspire's certificate not trusted in run mode, is fixed in CommunityToolkit.Aspire 17.0.0 (https://github.com/CommunityToolkit/Aspire/issues/2343).
- **Remove when:** a published compose file encodes a parameter that a `uri` format takes. To check, run `aspire publish` and read DbGate's `URL_redis_persistent` in `docker-compose.yaml`: it must not hold the bare `${REDIS_PERSISTENT_PASSWORD}`, and DbGate run on that file with a Redis password that has a `/` in it must open it. The letters and digits rule stays even then, since StackExchange.Redis can't take a comma in a password; only its mention of DbGate goes.
<!--#endif-->
<!--#if (aspire == true)-->

## The dashboard's Rebuild fails in MSBuild's multithreaded mode

- **Symptom:** on Aspire 17, the dashboard's Rebuild of `serverweb`, `landingpage` or `clientwebwasm` fails on every OS. The first build of `aspire start` isn't affected while the AppHost adds its projects with `AddProject`; with `AddDotnetProject`, Aspire builds them together before it starts them, and that build fails the same way.
- **Cause:** Aspire 17 runs those builds in MSBuild's multithreaded mode (`-mt`). There MSBuild 18.12, which SDK 11.0.101 ships, stops at the `MergeStringsParts` inline task of `src/Strings.targets` with `MSB0001: ... Roslyn Code Task Factory created a task but returned null/empty assembly path`: `RoslynCodeTaskFactory` reuses the task as compiled for a build without `-mt`. The WebAssembly SDK of .NET 11.0.0 stops there too, at `ReadWasmProps`, which .NET 11.0.1's no longer builds with `JsonToItemsTaskFactory`; a machine whose `wasm-tools` workload is still 11.0.0 gets it with `dotnet workload update`.
- **Workaround:** `WithSingleProcessRebuild` in `src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/SingleProcessBuildExtensions.cs` takes `-mt` off the builds of the project it is called on: the dashboard's Rebuild of it, and the builds it waits for before it starts. `src/Server/Boilerplate.Server.AppHost/Program.cs` calls it on `serverweb`, `landingpage` and `clientwebwasm`.
- **Upstream:** https://github.com/dotnet/msbuild/issues/15213, fixed by https://github.com/dotnet/msbuild/pull/15214 in MSBuild 18.13. The WebAssembly SDK's: https://github.com/microsoft/aspire/issues/20709, fixed in .NET 11.0.1 by https://github.com/dotnet/runtime/pull/137426. Aspire 17.1 adds an `Aspire:Dotnet:DisableMultithreadedBuild` setting (https://github.com/microsoft/aspire/pull/22607).
- **Remove when:** the SDK `global.json` asks for ships MSBuild 18.13 or later, or the project is on Aspire 17.1, whose setting can take its place. To check, build `src/Client/Boilerplate.Client.Web` once without `-mt` and then with it: the second build must succeed. Then remove `SingleProcessBuildExtensions.cs` and its calls, and the dashboard's Rebuild of `serverweb` must succeed.

## The app host keeps the obsolete `AddProject`

- **Symptom:** on Aspire 17, every `AddProject` in the app host warns CS0618: it is obsolete, and `AddDotnetProject` takes its place.
- **Cause:** a project added with `AddDotnetProject` doesn't hot reload under `aspire start`, which `aspire.config.json` runs with watch on (`defaultWatchEnabled`): Aspire's watcher isn't implemented for that resource model yet.
- **Workaround:** `src/Server/Boilerplate.Server.AppHost/Program.cs` keeps `AddProject`, each call between `#pragma warning disable CS0618` and its `restore`, so the build shows no warning. bit CLI finds the app host's resources by those `AddProject` calls too.
- **Upstream:** not reported, since Aspire's migration guide says so itself, in its "Check workflows before migrating" note (https://aspire.dev/integrations/dotnet/migrate-dotnet-project-resource/#why-migrate).
- **Remove when:** Aspire's watch supports `AddDotnetProject`, and the guide drops that warning. To check, add `Aspire.Hosting.Dotnet`, move `serverweb` to `AddDotnetProject`, run `aspire start` and change a text in a `.razor` page: the page must update without a restart.

## `dotnet run` of the app host goes through `aspire run`, which refuses it

- **Symptom:** on Aspire 17, `dotnet run` in `src/Server/Boilerplate.Server.AppHost` stops at once with "The --no-build option cannot be used when watch mode is enabled."
- **Cause:** a C# app host on the `Aspire.Hosting.AppHost` package hands `dotnet run` to `aspire run --project <app host> --no-build`, and the Aspire CLI refuses `--no-build` while `aspire.config.json` turns watch on (`defaultWatchEnabled`).
- **Workaround:** the app host's project file sets `_AspireSuppressCliRunHook`, so `dotnet run` starts the app host itself, as it did on `Aspire.AppHost.Sdk`; its build still takes DCP and the dashboard from the installed Aspire CLI.
- **Upstream:** [microsoft/aspire#22996](https://github.com/microsoft/aspire/issues/22996).
- **Remove when:** the Aspire CLI runs its own `dotnet run` hand-off with watch on. To check, remove the property and run `dotnet run` in the app host's folder: the dashboard must start.
<!--#endif-->

## Microsoft's WinForms BlazorWebView shows an empty window on Native AOT

- **Symptom:** a Windows app on Microsoft's WinForms BlazorWebView, published with Native AOT, opens an empty window and logs `NotSupportedException: COM Interop requires ComWrapper instance registered for marshalling` from `CoreWebView2Environment.CreateAsync`.
- **Cause:** that control drives WebView2 through Microsoft.Web.WebView2's COM wrapper, which needs the built-in COM interop Native AOT doesn't have.
- **Workaround:** `Boilerplate.Client.Windows` hosts Blazor in a WinForms control of its own over WebView2Aot, whose WebView2 bindings are generated for `ComWrappers` (`Infrastructure/WebView`: `WindowsBlazorWebView`, `WindowsWebViewManager`, `WindowsFormsDispatcher`, adapted from MAUI's Windows BlazorWebView). Microsoft.Web.WebView2 stays only for `WebView2Loader.dll`.
- **Upstream:** https://github.com/MicrosoftEdge/WebView2Feedback/issues/5238, open.
- **Remove when:** Microsoft.Web.WebView2's WinForms control runs on Native AOT; the app can then go back to Microsoft's WinForms BlazorWebView. To check, publish a WinForms app with that control and Native AOT: `CreateAsync` must return.

## The trimmed Windows 7 build never finishes

- **Symptom:** a trimmed CoreCLR publish of `Boilerplate.Client.Windows` stays in "Optimizing assemblies for size" for more than 25 minutes.
- **Cause:** ILLink takes time exponential in the depth of an interface chain, and WebView2Aot's `ICoreWebView2_29 : ICoreWebView2_28, …` is 29 deep.
- **Workaround:** the project trims only in the Native AOT build, whose compiler doesn't have the defect: the Windows 7 build (`-p:PublishAot=false`) isn't trimmed, so it is bigger, and .NET's own assemblies keep their precompiled code and Microsoft's signatures.
- **Upstream:** https://github.com/dotnet/runtime/issues/136766, with the fix in https://github.com/dotnet/runtime/pull/136767.
- **Remove when:** an ILLink release has the fix; the Windows 7 build may then trim again (`PublishTrimmed` with `TrimMode` `partial`). To check, publish it with `-p:PublishTrimmed=true -p:TrimMode=partial`: the trimmer must finish in a few minutes.

## The sign-in form moves while the page loads

- **Symptom:** on the sign-in page, the email field and everything under the subtitle move a few pixels down and back while the page turns interactive.
- **Cause:** for one frame, the icon of an icon-only `BitButton` is drawn with another font, whose ascent and descent make its `1em` line taller, and `.bit-btn-icn` sets no height of its own, so the button grows from 24px to 27px. The info button beside the subtitle sits on the line's baseline, which moves with the icon's font too, or at its middle, which moves with the subtitle's font: on a device without Segoe UI, bit BlazorUI's own copy of it arrives after the first paint.
- **Workaround:** in `SignInPanel.razor`, the info button's icon takes `height:1em` through `Styles`, and the button sits at `vertical-align:top`. `SignInHoldsStillWhileItLoadsTests` fails without them.
- **Upstream:** https://github.com/bitfoundation/bitplatform/issues/15940
- **Remove when:** a bit BlazorUI release gives `.bit-btn-icn` the icon size as its height. To check, take `Styles` off the button and run `SignInHoldsStillWhileItLoadsTests` a few times: it must keep passing.

## The sign-in hint stays open on a phone

- **Symptom:** on a phone, a tap on the info button beside the sign-in subtitle shows its hint, and no later tap hides it, not even one on the button. On a narrow screen the hint also runs past the screen's edge in most languages.
- **Cause:** `BitTooltip` takes a tap for a touch's hover rather than a click, and with `TouchHideDelay` 0 nothing hides a tooltip shown that way: a tap outside hides only one a click showed. Its surface is centered under its anchor and isn't kept inside the screen.
- **Workaround:** in `SignInPanel.razor` the tooltip has `ShowOnHover="false"`, so a tap toggles it the way a click does, and it holds the whole subtitle with `Alignment="BitPlacement.Start"`, so it opens where the line starts. `SignInFitsAPhoneTests` fails without them.
- **Upstream:** https://github.com/bitfoundation/bitplatform/issues/15941
- **Remove when:** a bit BlazorUI release toggles a `ShowOnClick` tooltip at a tap and hides it at a tap outside. To check, take `ShowOnHover="false"` off and run `SignInFitsAPhoneTests`: it must pass.

<!--#if (offlineDb == true)-->

## What a device changed offline is never saved, on a database that retries

- **Symptom:** the server answers every push of a device with `503`, so the device keeps its changes and says it's offline. The log says `Sync push for 'todo-items' failed in the authority`, with an `ObjectDisposedException` of `AppDbContext`.
- **Cause:** `InTransactionAsync` of Bit.Bsync.Server.EntityFrameworkCore 12.0.0-pre-02 takes the execution strategy of a context it disposes before running it. A strategy that retries (`EnableRetryOnFailure`) reads that context when it starts; the default one doesn't, so SQLite is not affected.
- **Workaround:** `GetDbContextFactory` in `src/Server/Boilerplate.Server.Api/Features/OfflineSync/OfflineSyncExtensions.cs` gives the sync contexts whose strategy doesn't retry. Nothing is lost by it: a device sends again what failed. `OfflineTodoDevicesTests` fails without it on every database but SQLite.
- **Upstream:** https://github.com/bitfoundation/bitplatform/issues/16024
- **Remove when:** a Bit.Bsync.Server.EntityFrameworkCore release keeps that context until the strategy ends. To check, leave the strategy as it is in `GetDbContextFactory` and run `OfflineTodoDevicesTests` on PostgreSQL: it must pass.

## Adding a photo to an offline to-do item disconnects the page, on Blazor Server

- **Symptom:** the page stops answering, then reconnects without the photo. The server's log says `Did not receive any data in the allotted time`. It happens with a photo larger than the buffer of the connection.
- **Cause:** `BmageImageLoader` of Bit.Bmage 12.0.0-pre-02 calls the browser before it reads the stream it was given. The browser already sends the file, so the answer to that call waits behind bytes nobody reads.
- **Workaround:** `ShrinkImage` in `src/Client/Boilerplate.Client.Core/Infrastructure/Services/ImageEditorService.cs` reads the whole file into memory first. `APhotoAddedOnBlazorServer_Should_ReachTheServer` fails without it.
- **Upstream:** https://github.com/bitfoundation/bitplatform/issues/16025
- **Remove when:** a Bit.Bmage release reads the stream before it calls the browser. To check, give `FromStream` the picked file's own stream and run that test: it must pass.

<!--#endif-->

## A dialog opened from a panel comes up beneath it

- **Symptom:** Delete in the panel of a background job opened its confirmation dimmed and unreachable behind the panel, and so did the prompt that asks a user to confirm it's them.
- **Cause:** bit BlazorUI's `BitPanel` layers at `--bit-zin-overlay` (1200) and `BitDialog` and `BitModal` at `--bit-zin-modal` (1100), so one that isn't rendered inside the panel lands behind it.
- **Workaround:** `Styles/app.scss` sets `--bit-Panel-z-index` just below the dialogs.
- **Upstream:** https://github.com/bitfoundation/bitplatform/issues/16063
- **Remove when:** a Bit.BlazorUI release layers dialogs over panels. To check, drop the rule, open a job on the Background jobs page and press Delete: the dialog must be on top.

<!--#if (module == "Sales")-->
## A list keeps the old filter's items when the filter changes before its first page

- **Symptom:** a category picked while the store's first products are still loading would show the products of the whole store under that category's name.
- **Cause:** `BitInfiniteScrolling` of Bit.BlazorUI.Extras 12.0.0-pre-02 ignores a changed `ResetKey` until its first page has arrived, and then keeps that page.
- **Workaround:** `ProductsSection.razor.cs` calls the list's `RefreshDataAsync`, which cancels the page on its way, instead of setting `ResetKey`.
- **Upstream:** https://github.com/bitfoundation/bitplatform/issues/16061
- **Remove when:** a Bit.BlazorUI.Extras release starts over for a `ResetKey` that changes during the first load. To check, set `ResetKey` to the category and the search instead of calling `RefreshDataAsync`, and pick a category on a slow connection before the products show: only its products must appear.

<!--#endif-->
