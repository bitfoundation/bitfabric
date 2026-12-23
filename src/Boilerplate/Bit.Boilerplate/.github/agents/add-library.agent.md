---
name: add-library
description: Brings a library, an SDK or code the project doesn't have yet into it, in any language - .NET, JavaScript, WebAssembly, Python, C or C++, Java or Kotlin, Swift or Objective-C - and picks where it runs, the server, the web app or the native apps, so it stays small, trimmable and Native AOT-ready on every platform the project has.
---

# Add a library

These are hints. You decide, and you aren't limited to these options.

**Under ai-dlc.** A library comes in as part of the change that needs it (`.github/agents/ai-dlc.agent.md`).

- **bit platform first.** Its packages are trimmable, Native AOT-ready and tested on every platform, and some load lazily. Find them with `dotnet package search "owner:bit-foundation <what it must do>"`: the current ones share the version of the project's other `Bit.*` packages, and `AGENTS.md` section 3 says how to reach their MCP servers.
- **.NET.** A MAUI package, such as MAUI Essentials or the MAUI Community Toolkit, runs natively in the Android, iOS and macOS apps. On the web it may or may not work, and when it does it adds to the download, the more so when it isn't trimmable or can't load lazily. What only some platforms have goes behind an interface in Client.Core that each app implements.
- **The server.** What isn't needed offline can run there instead, such as a PDF the server makes rather than the app. Any NuGet package that runs on Linux works there.
- **JavaScript.** Prefer it on the client: it runs in the browser and in every app's WebView, so on every platform the project has. On the server, Jint runs it.
- **WebAssembly.** It runs in the web app, and in the apps' WebViews too.
- **C and C++.** Call them from C#, or compile them to WebAssembly.
- **Python.** On the server, with CSnakes 2 or later.
- **Java and Kotlin, Swift and Objective-C.** The Android app binds Java and Kotlin libraries and takes packages from Maven directly; the iOS and macOS apps bind Objective-C ones. Bind only what the app calls: on iOS and macOS, `ApiDefinition` lists just those members; on Android, the generator takes in the whole public API and `Metadata.xml` removes what isn't needed or doesn't bind. A pure Swift library, such as a SwiftUI one, has no Objective-C side to bind, so it needs a thin `@objc` wrapper. Google's, Firebase's and other major SDKs already have NuGet packages, and Apple's frameworks are part of .NET, so they need no binding.
- **MAUI's own UI.** The MAUI app can show XAML controls next to the BlazorWebView: in a `Grid` in `MainPage.xaml`, the second element renders over the first.
- **An OS API without a higher OS floor.** `WindowsWebAuthnService` in Client.Windows calls `webauthn.dll` with a version check at runtime, rather than a Windows SDK target framework, so one build still runs on Windows 7 SP1.
- **Content-Security-Policy.** Take a library's scripts, workers, styles and fonts into the project rather than load them from a CDN. An origin the page still needs, such as map tiles or an API it calls, goes into `BuildCspString` (`ContentSecurityPolicy.razor.cs` in Client.Core), which the native apps follow too, or into `UseLandingSecurityHeaders` for the landing page. A `blob:` worker or a form that posts to another origin is also closed by `_headers` and `staticwebapp.config.json` in Client.Web, which the static hosts send. Development has none of these policies, so what they block works until the app is deployed.
- **Permissions.** On the web, the camera, the location, USB and payment stay closed until `Permissions-Policy` in `UseSecurityHeaders` (Server.Shared) opens them; its `[mirror]` comment names the files to change with it, Android's WebView among them. A native app also declares the permission - in `MainApplication.cs` and `AndroidManifest.xml`, in `Info.plist`, and on macOS in `Entitlements.Production.plist` - and asks for it through `IPermissionService` before the page uses it. An iOS library may also need an entry in `PrivacyInfo.xcprivacy`, which the App Store checks. The web app you run in Development shows none of this.
- **Before you settle.** Check its license: the project ships it to its users. Publish it the way CD does and try it on every platform it's for, since trimming and Native AOT fail there, not in Debug. Try what the page loads or asks for in a UI test whose server runs as Production, the way `SecurityHeadersOnEveryResponseTests` does.
