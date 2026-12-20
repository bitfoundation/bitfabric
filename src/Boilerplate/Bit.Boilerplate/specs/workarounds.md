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

<!--#if (aspire == true && redis == true)-->

## Published Redis runs without persistence

- **Symptom:** in the Docker Compose project `aspire publish` writes, the persistent Redis that holds Hangfire's jobs and the distributed lock runs with `appendonly no`, so a restart of its container loses them. Running the app with `aspire start` is not affected.
- **Cause:** Aspire publishes Redis as `/bin/sh -c "redis-server ..."` and writes every `WithArgs` value after that string, where the shell takes them as its own positional parameters and `redis-server` never sees them.
- **Workaround:** `PublishAsComposeRedis` in `src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/DockerComposePublishingExtensions.cs` folds the arguments into the `-c` string, the way run mode does.
- **Upstream:** https://github.com/microsoft/aspire/issues/21400 (Aspire 13.6.4, reported 2026-10-29), fixed by https://github.com/microsoft/aspire/pull/21447 for Aspire 17.1.
- **Remove when:** Aspire's published Redis passes `WithArgs` on to `redis-server`. To check, remove `PublishAsComposeRedis`, publish and deploy, then `CONFIG GET appendonly` on the persistent Redis must still answer `yes`.

## DbGate can't open Redis

- **Symptom:** DbGate's Redis connections never open. In run mode its log says `self-signed certificate`; on the server it speaks TLS to a Redis that has none. A password with a `/`, `?`, `#` or `%` in it breaks the connection as well.
- **Cause:** the `WithDbGate` of CommunityToolkit.Aspire.Hosting.Redis.Extensions writes DbGate's Redis URL by hand: always `rediss://`, and with the password as it is, unencoded. In run mode Aspire serves Redis over TLS with the developer certificate, which DbGate doesn't trust, and the published Redis has no TLS at all.
- **Workaround:** `ConfigureDbGate` in `src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs` turns DbGate's certificate check off in run mode only (`NODE_TLS_REJECT_UNAUTHORIZED=0`), and `ConfigureDockerComposePublishing` in `src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/DockerComposePublishingExtensions.cs` rewrites the published URLs to `redis://`. `bit pipeline` creates a deployment's Redis passwords from letters and digits, and the deploy skill (`.github/agents/deploy.agent.md`) and the CI/CD board's secrets table (`src/Workbench/Components/Pages/Boards/CiCd/CiCdFacts.cs`) keep the ones set by hand to the same, which the passwords Aspire generates in run mode already are.
- **Upstream:** https://github.com/CommunityToolkit/Aspire/issues/2343 (CommunityToolkit.Aspire 13.6.1, reported 2026-10-30), after https://github.com/CommunityToolkit/Aspire/issues/1548 was closed as stale without a fix. Fixed by https://github.com/CommunityToolkit/Aspire/pull/2371, in the release after 13.6.1.
- **Remove when:** the toolkit takes the URL from the Redis resource, with its scheme and an encoded password, and DbGate trusts Aspire's certificate. To check, remove the code above, then open each Redis in DbGate with `aspire start`, and on a test server with a Redis password that has a `/` in it. The letters and digits rule stays even then, since StackExchange.Redis can't take a comma in a password; only its mention of DbGate goes.
<!--#endif-->
<!--#if (aspire == true)-->

## Aspire can't build the projects that have a WebAssembly client

- **Symptom:** on Aspire 17, the dashboard's Rebuild of `serverweb`, `landingpage` or `clientwebwasm` fails on every OS: the build stops in the WebAssembly SDK's `ReadWasmProps` task. The first build of `aspire start` isn't affected while the AppHost adds its projects with `AddProject`; with `AddDotnetProject`, Aspire builds them together before it starts them, and that build fails the same way on Linux and macOS, the dev container and Codespaces included.
- **Cause:** Aspire 17 runs those builds in MSBuild's multithreaded mode (`-mt`), and `ReadWasmProps` comes from `JsonToItemsTaskFactory`, which that mode can't host. Aspire 17.0.1 turns `-mt` off only where Windows builds several projects together (https://github.com/microsoft/aspire/pull/22576).
- **Workaround:** `WithSingleProcessRebuild` in `src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/SingleProcessBuildExtensions.cs` takes `-mt` off the builds of the project it is called on: the dashboard's Rebuild of it, and the builds it waits for before it starts. `src/Server/Boilerplate.Server.AppHost/Program.cs` calls it on `serverweb`, `landingpage` and `clientwebwasm`.
- **Upstream:** https://github.com/microsoft/aspire/issues/20709, closed as a runtime bug. The fix, https://github.com/dotnet/runtime/pull/137426, is in `release/11.0` and ships with .NET 11.0.1. Aspire 17.1 adds an `Aspire:Dotnet:DisableMultithreadedBuild` setting (https://github.com/microsoft/aspire/pull/22607).
- **Remove when:** the .NET SDK with dotnet/runtime#137426 (11.0.101, of .NET 11.0.1, or later) is out and `global.json` asks for it, or the project is on Aspire 17.1, whose setting can take its place. To check, remove `SingleProcessBuildExtensions.cs` and its calls: `aspire start` on Linux must reach `serverweb` healthy, and the dashboard's Rebuild of `serverweb` must succeed.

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

## A stopped test server's rate limiters keep it in memory

- **Symptom:** the servers the tests start stay in memory after they stop, so the test process grows with every test and slows down, or runs out of memory on a CI runner.
- **Cause:** ASP.NET Core's `RateLimitingMiddleware` never disposes the `PartitionedRateLimiter`s it holds, and their timers keep the middleware alive, and with it the rest of the server's pipeline.
- **Workaround:** `TrackRateLimiters` in `src/Tests/Infrastructure/AppTestServer.Memory.cs` collects those limiters while the test server builds its pipeline, and `ReleaseLeftovers` disposes them when the server stops.
- **Upstream:** https://github.com/dotnet/aspnetcore/issues/66434, with the fix in https://github.com/dotnet/aspnetcore/pull/69914.
- **Remove when:** the ASP.NET Core version the project runs on has that fix. To check, remove `TrackRateLimiters` and its calls, take a dump of the test process (`dotnet-dump collect`) halfway through a run of the `Identity` tests, and `gcroot` on a stopped server's `WebApplication` must find no path through `RateLimitingMiddleware`.

## A stopped test server's service discovery keeps it in memory

- **Symptom:** the servers the tests start stay in memory after they stop, so the test process grows with every test and slows down, or runs out of memory on a CI runner.
- **Cause:** `AddServiceDiscovery` on an `HttpClient` (Microsoft.Extensions.ServiceDiscovery 11.1.0) makes an `HttpServiceEndpointResolver` for each handler it builds and never disposes it, and the resolver's cleanup timer keeps it alive, and with it the server's services. The app keeps its handlers for its whole life (`SetHandlerLifetime(Timeout.InfiniteTimeSpan)`), so only a process that starts many servers, as the tests do, gathers them.
- **Workaround:** the test server's `TimeProvider` is `TestTimeProvider` (`src/Tests/Infrastructure/Services/TestTimeProvider.cs`), which the resolver makes its timer with, and which stops its timers when the server's services are disposed. `src/Tests/Infrastructure/AppTestServer.cs` registers it.
- **Upstream:** https://github.com/dotnet/extensions/issues/7670 and https://github.com/microsoft/aspire/issues/15673, with fixes proposed in https://github.com/dotnet/extensions/pull/7671 and https://github.com/dotnet/extensions/pull/7944.
- **Remove when:** a Microsoft.Extensions.ServiceDiscovery release disposes its resolvers. To check, remove `TestTimeProvider` and its registrations, and `gcroot` on a stopped server's `WebApplication`, in a dump taken halfway through a run of the `Identity` tests, must find no path through `HttpServiceEndpointResolver`.
<!--#if (signalR == true)-->

## A stopped test server's MCP tools keep it in memory

- **Symptom:** the servers the tests start stay in memory after they stop, so the test process grows with every test and slows down, or runs out of memory on a CI runner.
- **Cause:** the MCP C# SDK (ModelContextProtocol 2.4.1) hands Microsoft.Extensions.AI's `AIFunctionFactory` a new parameter binding callback for each tool it creates, and that callback holds the server's services. The factory caches up to 512 tool descriptors for the whole process, keyed in part by that callback, so the chatbot tools of each server (`WithToolsFromAssembly`) add descriptors no later server reuses, each keeping its server alive.
- **Workaround:** `ReleaseLeftovers` in `src/Tests/Infrastructure/AppTestServer.Memory.cs` clears that cache when a test server stops.
- **Upstream:** https://github.com/modelcontextprotocol/csharp-sdk/issues/1898, with the fix proposed in https://github.com/modelcontextprotocol/csharp-sdk/pull/2062.
- **Remove when:** a ModelContextProtocol release stops holding the services in that callback. To check, remove the cache's clearing, and `gcroot` on a stopped server's `WebApplication`, in a dump taken halfway through a run of the `Identity` tests, must find no path through `ReflectionAIFunctionDescriptor`.
<!--#endif-->
