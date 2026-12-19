//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.TypeScript;

/// <summary>
/// How the project builds its TypeScript and SCSS and how C# and JavaScript call each other, stop by stop, read from the code
/// each stop points at, in the template's conditions of what each part describes.
/// </summary>
public static class TypeScriptTourFacts
{
    public static readonly GuideStop Pipeline = new("pipeline", "The pipeline", BitIconName.Build, "One dotnet build runs the whole pipeline",
        "Before C# compiles, Client.Core installs its npm packages, checks and bundles its TypeScript, and compiles its SCSS.",
        [
            new GuideText("There's no separate front-end build to remember. `Boilerplate.Client.Core.csproj` adds a target, `BeforeBuildTasks`, that runs first whenever Client.Core builds, which every app's build does: it installs the npm packages, builds `app.js` from `Scripts/` and `app.css` from `Styles/` and the components' `.razor.scss` files."),
            new GuideVisual(TypeScriptVisuals.Pipeline),
            new GuideCode(TypeScriptFacts.BeforeBuild),
            new GuideList(
                "It runs before the build gathers the static web assets (`app.js`, `app.css`) and the scoped CSS (the `.razor.css` files), so even the first build of a fresh clone ships them.",
                "MSBuild lists the project's files before any of them is generated, which is why the target adds them to `Content` itself.",
                "The IDE's design-time builds, which only refresh IntelliSense, skip it.",
                "It's a split pipeline: `tsc` only checks the types and writes nothing, `esbuild` bundles the `.ts` files straight into `app.js`, and `sass` turns SCSS into CSS. Each step is the next stops' subject."),
            new GuideText($"Every app loads the same bundle, from `{TypeScriptFacts.AppJsUrl}`: Server.Web's `App.razor`, Client.Web's and Client.Maui's `index.html`; the Windows and Linux apps use Client.Maui's. The generated `app.js`, its `.map` and every `.css` are ignored by git: the build makes them.")
        ],
        new("typeerror", "A .ts file has a type error that esbuild alone would bundle without a word. What does dotnet build do?",
        [
            new("fails", "It fails, with tsc's error", true, "tsc runs first, and a failing command stops the build before esbuild writes app.js."),
            new("bundles", "It builds, and the error shows in the browser", false, "esbuild doesn't check types, but tsc runs before it, on every .ts in Scripts."),
            new("warns", "It builds, with a warning", false, "tsc exits with an error, and MSBuild's Exec turns that into a failed build.")
        ]));

    public static readonly GuideStop Npm = new("npm", "npm packages", BitIconName.Package, "npm packages: the build installs them",
        "package.json lists the tools the build needs, and the build runs npm install when it changes.",
        [
            new GuideCode(TypeScriptFacts.PackageJson),
            new GuideTable(["Package", "What it does"],
            [
                ["`typescript`", "the compiler, `tsc`, used to check the types only (`noEmit`): it writes no `.js`"],
                ["`esbuild`", "a very fast bundler: transpiles the TypeScript and joins every module into one `app.js`; it doesn't check types, `tsc` does"],
                ["`sass`", "compiles `.scss` files to `.css`"]
            ]),
            new GuideText("All three are `devDependencies`: they run at build time and nothing of them reaches the browser. `engines` asks for Node.js 24 or newer on every machine that builds the project."),
            new GuideCode(TypeScriptFacts.InstallTarget),
            new GuideText("`npm install` creates `node_modules` with every package. The target's `Inputs` and `Outputs` make it incremental: it runs only when `package.json` or `package-lock.json` is newer than the copy npm keeps in `node_modules`, so a teammate's new package is installed by your next build. Commit both files; `node_modules` stays out of git.")
        ],
        new("pull", "A teammate added an npm package. You pull and build. Do you run npm install first?",
        [
            new("no", "No: the build runs it, since package.json changed", true, "InstallNodejsDependencies runs whenever package.json or package-lock.json is newer than node_modules."),
            new("yes", "Yes: the build never installs packages", false, "It does: InstallNodejsDependencies is the first thing BeforeBuildTasks calls."),
            new("clean", "Delete node_modules first, then build", false, "No need: npm install brings node_modules up to date with the lock file.")
        ]));

    public static readonly GuideStop Bundle = new("bundle", "tsc and esbuild", BitIconName.TypeScriptLanguage, "Check the types, then bundle",
        "tsc checks every file in Scripts against tsconfig.json; esbuild then bundles index.ts and all it imports into app.js.",
        [
            new GuideCode(TypeScriptFacts.JavaScriptTarget),
            new GuideText("Two tools, because each does one thing well: `tsc` checks the types across every file, `esbuild` joins the modules and npm packages into one small file but never checks a type. Running `tsc` with `noEmit` first keeps the safety; `esbuild` then writes the output."),
            new GuideCode(TypeScriptFacts.Tsconfig),
            new GuideTable(["Setting", "What it does here"],
            [
                ["`noEmit: true`", "`tsc` only checks; it writes no `.js` files. esbuild bundles"],
                ["`strict: true`", "turns on every strict check, `null` and implicit `any` included"],
                ["`target: \"ES2019\"`", "the language level the types are checked at"],
                ["`lib: [\"DOM\", \"DOM.Iterable\", \"ES2019\"]`", "the APIs `tsc` knows: the browser's and ES2019's, nothing newer"],
                ["`module: \"ESNext\"`", "modern `import` and `export`"],
                ["`moduleResolution: \"bundler\"`", "finds imports the way esbuild does"],
                ["`isolatedModules`, `verbatimModuleSyntax`", "refuse what a bundler that reads one file at a time, like esbuild, can't compile right, and keep `import type` apart from real imports"],
                ["`include: [\"Scripts\"]`", "every `.ts` in `Scripts` is checked, imported or not"]
            ]),
            new GuideList(
                "`--bundle` follows `Scripts/index.ts`'s imports and joins them, and the npm packages they import, into one file.",
                "`--target=safari15,firefox100,chrome95` is the oldest browsers the output must run in: esbuild rewrites newer syntax for them. It never adds a missing API, so what `lib` lets you call has to exist in those browsers. To use a newer API, add its year to `lib` (like `ES2022`) once every one of them has it.",
                "`--minify` makes it small; `--sourcemap` writes `app.js.map` next to it, so the browser's developer tools show and debug the original `.ts` files.",
                "Every environment gets the same `app.js`, so a Release publish after a Debug build never ships stale JavaScript.",
                "Incremental: it runs only when a `.ts` file (the `TypeScriptFiles` items), `tsconfig.json`, `package.json` or `package-lock.json` is newer than `app.js`.")
        ],
        new("at", "tsc says Property 'at' does not exist on type 'number[]', though your browsers have Array.at. Why?",
        [
            new("lib", "lib stops at ES2019, and at() came later", true, "tsc knows only the APIs lib lists; raise it once every browser in esbuild's --target has the API."),
            new("strict", "strict mode forbids it", false, "strict checks nulls and types, not which APIs exist: that's lib."),
            new("esbuild", "esbuild's --target is too old for it", false, "The error is tsc's, and esbuild never adds or refuses an API; it only rewrites syntax.")
        ]));

    public static readonly GuideStop Styles = new("styles", "SCSS", BitIconName.FileSass, "SCSS: compiled in the same build",
        "sass compiles Styles/app.scss into app.css, and each component's .razor.scss into a .razor.css beside it.",
        [
            new GuideCode(TypeScriptFacts.CssTarget),
            new GuideList(
                "`Styles/app.scss:wwwroot/styles/app.css` compiles the app's global styles into `wwwroot/styles/app.css`.",
                "`Components:Components` compiles every `.razor.scss` in `Components` into a `.razor.css` next to it, which Blazor then scopes to its component like any `.razor.css`.",
                "`--style compressed` writes minified CSS; `--update` rewrites only the files whose source changed.",
                "`LogStandardErrorAsError` turns anything sass prints as an error or warning into a build error, so a broken style stops the build; `--silence-deprecation=import` keeps Sass's warning about `@import`, which the styles use, from doing that."),
            new GuideText("A `.razor.css` is generated, so when its component is renamed or deleted it would stay behind on every other machine and break the scoped CSS step. `Directory.Build.props` deletes such orphans before every build:"),
            new GuideCode(TypeScriptFacts.ResidualCss),
            new GuideText("How to write a component's styles, with the theme's tokens, is the Blazor pages board's subject (`/boards/blazor-pages`).")
        ],
        new("rename", "You rename MyCard.razor and its .razor.scss to InfoCard. A teammate pulls; their old MyCard.razor.css is still there. What happens?",
        [
            new("deleted", "The build deletes it, since no MyCard.razor is beside it", true, "DeleteResidualRazorCssFiles removes every .razor.css whose .razor is gone, before the CSS is scoped."),
            new("fails", "Their build fails until they delete it by hand", false, "That's what would happen without DeleteResidualRazorCssFiles in Directory.Build.props."),
            new("served", "It's served as a stray stylesheet", false, "It never gets that far: the build deletes it first.")
        ]));

    public static readonly GuideStop CallJs = new("calljs", "C# calls JS", BitIconName.JavaScriptLanguage, "C# calls JavaScript by its name on window",
        "index.ts puts the App class on window, and C# calls App's static methods through IJSRuntime.",
        [
            new GuideText("Blazor's `IJSRuntime` calls a JavaScript function by its path from `window`. esbuild wraps the bundle so nothing in it is global, so `index.ts` puts the classes C# needs on `window` itself, and imports the scripts that only set things up, like `events.ts`, for their side effects:"),
            new GuideCode(TypeScriptFacts.IndexTs),
            //#if (ads == true)
            new GuideText("With ads, it also imports `Ads` from `./Ads.ts` and puts it on `window` the same way, for `AdsService`'s `Ads.init` and `Ads.watch`."),
            //#endif
            new GuideText("`App.ts` holds the methods C# calls, each `public static`, since `window.App` is the class itself, not an instance:"),
            new GuideCode(TypeScriptFacts.AppTs),
            new GuideText("Client.Web's `WebAppUpdateService` calls it when an update must be applied now: `InvokeVoidAsync` for a function whose result it doesn't need, `InvokeAsync<T>` for one that returns a value."),
            new GuideCode(TypeScriptFacts.WebAppUpdate),
            new GuideText("A call that more than one place needs gets a typed method of its own in `IJSRuntimeExtensions.cs`, a C# 14 extension block on `IJSRuntime`, so callers write `await JSRuntime.Something()` instead of repeating a string:"),
            new GuideCode(TypeScriptFacts.JsRuntimeExtensions),
            //#if (captcha == "reCaptcha")
            new GuideText("The path can reach any global, not only `app.js`'s: `GoogleRecaptchaGetResponse` calls Google's own reCAPTCHA script."),
            new GuideCode(TypeScriptFacts.Recaptcha),
            //#endif
            new GuideCallout(true, "Not while pre-rendering", "On the server's pre-render there's no browser to call. Call JavaScript from an event handler or `OnAfterFirstRenderAsync`, not `OnInitAsync`; `JSRuntime.IsInitialized()` tells you which case you're in. Every component that inherits `AppComponentBase` has `JSRuntime` already."),
            new GuideCallout(false, "Check bit Butil first", "Before you write interop for a browser feature, look in `Bit.Butil`, which the project references: it already wraps the clipboard, storage, the keyboard, the screen, the network and more in C#.")
        ],
        new("static", "You add getLocale() to App without static. InvokeAsync<string>(\"App.getLocale\") fails. Why?",
        [
            new("static", "window.App is the class, so only its static methods are reachable", true, "An instance method needs an instance; make it public static."),
            new("invokable", "It needs [JSInvokable]", false, "[JSInvokable] marks C# methods that JavaScript calls, the other direction."),
            new("rebuild", "app.js wasn't rebuilt", false, "Changing a .ts file is exactly what makes BuildJavaScript run again.")
        ]));

    public static readonly GuideStop CallDotNet = new("calldotnet", "JS calls C#", BitIconName.Sync, "JavaScript calls C# through the bridge",
        "AppJsBridge hands JavaScript a reference to itself once; JavaScript then calls its [JSInvokable] methods.",
        [
            new GuideVisual(TypeScriptVisuals.Bridge),
            new GuideText("`AppJsBridge` is a component `Routes` renders once, outside the key a soft restart changes. After its first render it creates a `DotNetObjectReference` to itself and passes it to `App.registerJsBridge`; each of its `[JSInvokable]` methods is then callable from JavaScript."),
            new GuideCode(TypeScriptFacts.BridgeDotNet),
            new GuideCode(TypeScriptFacts.BridgeTs),
            new GuideText("`PublishMessage` turns a call into a `PubSubService` message, so the browser can tell any C# code something without a bridge method of its own. `events.ts` does it when another tab changes `localStorage`, and `AuthManager` follows a sign-in or sign-out made there:"),
            new GuideCode(TypeScriptFacts.EventsTs),
            new GuideCode(TypeScriptFacts.AuthManagerSubscribe),
            new GuideText("A global from a script outside the bundle, like Blazor's `DotNetObject`, bit Butil's or bit Bswup's, gets its type in `Scripts/typings.d.ts`, so `tsc` can check the code that uses it:"),
            new GuideCode(TypeScriptFacts.Typings)
        ],
        new("bridge", "You add [JSInvokable] ShowHelp() to AppJsBridge. How does your TypeScript call it?",
        [
            new("app", "public static showHelp() { return App.jsBridgeObj?.invokeMethodAsync('ShowHelp'); } in App", true, "jsBridgeObj, the registered DotNetObjectReference, is the way in, and it is private to App, so other scripts call that method.", IsCode: true),
            new("window", "window.AppJsBridge.ShowHelp()", false, "Components aren't on window; JavaScript reaches one only through a DotNetObjectReference.", IsCode: true),
            new("dotnet", "DotNet.invokeMethodAsync('ShowHelp')", false, "That form takes an assembly name and calls a static method; ShowHelp is an instance method of the bridge.", IsCode: true)
        ]));

    public static readonly GuideStop AddPackage = new("package", "Add a package", BitIconName.BoxAdditionSolid, "Add an npm package, end to end",
        "Worked once: canvas-confetti, from npm install to a button in a page.",
        [
            new GuideText("Say a page should burst into confetti when the user finishes something: a job for the browser, and for a package. Each step below is one link of the chain the last stops showed."),
            new GuideText("1. Install it, in `src/Client/Boilerplate.Client.Core`. Running `npm install` yourself writes the package into `package.json` and `package-lock.json`; commit both, and every other machine's build installs it. The package goes in `dependencies`, since it runs in the browser; its types, which it doesn't ship, in `devDependencies`. esbuild bundles whatever is imported either way, so the split only documents what reaches the browser. Many packages ship their own types and need no `@types` package: `uuid` does, and `@types/uuid` is only a deprecated stub."),
            new GuideCode(TypeScriptFacts.ConfettiInstall),
            new GuideCode(TypeScriptFacts.ConfettiPackageJson),
            new GuideText("2. Call it from `App.ts`, in a `public static` method. esbuild bundles what it imports into `app.js`."),
            new GuideCode(TypeScriptFacts.ConfettiAppTs),
            new GuideText("3. Give C# a typed method in `IJSRuntimeExtensions.cs`'s extension block, so no page repeats the function's name as a string."),
            new GuideCode(TypeScriptFacts.ConfettiExtension),
            new GuideText("4. Use it in a page, with its handler wrapped in `WrapHandled` and its code in the `.razor.cs`. Every page inherits `AppPageBase`, and so `AppComponentBase`'s `JSRuntime`."),
            new GuideCode(TypeScriptFacts.ConfettiRazor),
            new GuideCode(TypeScriptFacts.ConfettiCodeBehind),
            new GuideText("5. Build. The build installs the package, checks the types and bundles it into `app.js`."),
            new GuideCode(TypeScriptFacts.ConfettiBuild),
            new GuideCallout(true, "Every page pays for it", "What `index.ts` imports, directly or not, lands in `app.js`, which every app downloads on its first visit. Weigh a big package against how many pages use it.")
        ],
        new("types", "After npm install some-chart, tsc fails: Could not find a declaration file for module 'some-chart'. What do you do?",
        [
            new("types", "npm install --save-dev @types/some-chart, or declare the module in typings.d.ts if there's none", true, "The package ships no types; strict mode refuses an implicit any.", IsCode: false),
            new("strict", "Set strict to false in tsconfig.json", false, "That silences it by dropping the strict checks for every file in Scripts."),
            new("esbuild", "Add the package to esbuild's command in the .csproj", false, "esbuild already bundles whatever index.ts imports; the error is tsc's, about types.")
        ]));

    public static readonly GuideStop NewFile = new("newfile", "A new .ts file", BitIconName.FileCode, "A new TypeScript file: your turn",
        "The same chain for your own code: export it, import it into the bundle, reach it from C#.",
        [
            new GuideText("Put the file in `Scripts/` and export what it offers:"),
            new GuideCode(TypeScriptFacts.MyHelpers),
            new GuideText("Then predict what's still missing before C# can call it, and check against this:"),
            new GuideList(
                "esbuild bundles only what `index.ts` reaches through its imports. A file nothing imports is checked by `tsc`, since `include` covers `Scripts`, but never reaches `app.js`.",
                "Call it from a `public static` method of `App` (import it in `App.ts`), so C# reaches it as `App.yourMethod`; or, to reach it on its own, import it in `index.ts` and put it on `window`:",
                "Add a typed method to `IJSRuntimeExtensions.cs` if more than one place calls it, then build."),
            new GuideCode(TypeScriptFacts.MyHelpersImport)
        ],
        new("orphan", "You add Scripts/MyHelpers.ts and an InvokeAsync(\"myHelper\") call. The build passes, the call fails. Why?",
        [
            new("import", "Nothing imports MyHelpers.ts from index.ts, so it isn't in app.js", true, "esbuild follows index.ts's imports; tsc checked the file, which is why the build passed."),
            new("tsc", "tsc skipped the new file", false, "tsconfig.json includes all of Scripts, so tsc checked it."),
            new("default", "It needs export default", false, "Named exports bundle the same way; what's missing is the import, and putting it on window.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Pipeline, Npm, Bundle, Styles, CallJs, CallDotNet, AddPackage, NewFile];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Build, "Every dotnet build runs npm install, tsc, esbuild and sass in Client.Core before C# compiles."),
        new(BitIconName.Package, "The build installs npm packages when package.json or package-lock.json changes; commit both."),
        new(BitIconName.TypeScriptLanguage, "tsc only checks (noEmit, lib ES2019); esbuild bundles index.ts and its imports into one minified app.js with a source map."),
        new(BitIconName.FileSass, "sass writes app.css and a .razor.css beside each .razor.scss; orphaned .razor.css files are deleted."),
        new(BitIconName.JavaScriptLanguage, "C# calls App's public static methods by name through IJSRuntime, after the first render, best through a typed extension."),
        new(BitIconName.Sync, "JavaScript calls C# through AppJsBridge's [JSInvokable] methods, or publishes a PubSubService message."),
        new(BitIconName.BoxAdditionSolid, "A package: npm install it (and its @types if it has none), call it from App.ts, wrap it in C#, build."),
        new(BitIconName.FileCode, "A new .ts file reaches app.js only once index.ts imports it, directly or through App.ts.")
    ];
}
