//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.TypeScript;

/// <summary>A step of the build that runs before C# compiles: what it reads, the tool, what it writes, and when it runs.</summary>
public sealed record TypeScriptBuildStep(string Target, string Tool, string[] Inputs, string[] Outputs, string Note, bool WritesNothing = false);

/// <summary>A call across the line between C# and the browser's JavaScript: from which side, what each side writes, and what it is for.</summary>
public sealed record TypeScriptBridgeRow(bool ToJavaScript, string DotNet, string JavaScript, string Note);

/// <summary>
/// What the TypeScript, build and JavaScript interop board shows, read from the code it points at. The excerpts are the
/// project's code, trimmed to the lines a block is about; the worked example's are the code a reader adds.
/// </summary>
public static class TypeScriptFacts
{
    public const string ClientCoreCsprojFile = "src/Client/Boilerplate.Client.Core/Boilerplate.Client.Core.csproj";
    public const string PackageJsonFile = "src/Client/Boilerplate.Client.Core/package.json";
    public const string TsconfigFile = "src/Client/Boilerplate.Client.Core/tsconfig.json";
    public const string IndexTsFile = "src/Client/Boilerplate.Client.Core/Scripts/index.ts";
    public const string AppTsFile = "src/Client/Boilerplate.Client.Core/Scripts/App.ts";
    public const string EventsTsFile = "src/Client/Boilerplate.Client.Core/Scripts/events.ts";
    public const string TypingsFile = "src/Client/Boilerplate.Client.Core/Scripts/typings.d.ts";
    public const string JsRuntimeExtensionsFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IJSRuntimeExtensions.cs";
    public const string AppJsBridgeFile = "src/Client/Boilerplate.Client.Core/Components/Layout/AppJsBridge.razor.cs";
    public const string AuthManagerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AuthManager.cs";
    public const string WebAppUpdateServiceFile = "src/Client/Boilerplate.Client.Web/Infrastructure/Services/WebAppUpdateService.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string ServerAppRazorFile = "src/Server/Boilerplate.Server.Web/Components/App.razor";
    public const string WebIndexFile = "src/Client/Boilerplate.Client.Web/wwwroot/index.html";
    public const string MauiIndexFile = "src/Client/Boilerplate.Client.Maui/wwwroot/index.html";
    //#if (ads == true)
    public const string AdsServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AdsService.cs";
    //#endif

    /// <summary>The address every app loads the bundle from: Client.Core's wwwroot, served as a static web asset.</summary>
    public const string AppJsUrl = "_content/Boilerplate.Client.Core/scripts/app.js";

    public static readonly GuideExcerpt BeforeBuild = new(ClientCoreCsprojFile, """
        <TypeScriptFiles Include="**\*.ts" Exclude="node_modules\**\*.ts" />

        <Target Name="BeforeBuildTasks" BeforeTargets="ResolveProjectStaticWebAssets;ResolveScopedCssInputs" Condition=" '$(DesignTimeBuild)' != 'true' ">
            <CallTarget Targets="InstallNodejsDependencies" />
            <CallTarget Targets="BuildJavaScript" />
            <CallTarget Targets="BuildCssFiles" />
            <ItemGroup>
                <Content Include="**\*.razor.css;wwwroot\scripts\app.js;wwwroot\styles\app.css" Exclude="@(Content);@(None);node_modules\**;bin\**;obj\**" />
            </ItemGroup>
        </Target>
        """, [3, 4, 5, 6, 8]);

    public static readonly GuideExcerpt PackageJson = new(PackageJsonFile, """
        {
            "engines": {
                "node": ">=24"
            },
            "devDependencies": {
                "esbuild": "0.28.2",
                "sass": "1.108.2",
                "typescript": "7.0.2"
            }
        }
        """, [3, 6, 7, 8]);

    public static readonly GuideExcerpt InstallTarget = new(ClientCoreCsprojFile, """
        <Target Name="InstallNodejsDependencies" Inputs="package.json;package-lock.json" Outputs="node_modules\.package-lock.json">
            <Exec Command="npm install" StandardOutputImportance="high" StandardErrorImportance="high" />
        </Target>
        """, [1, 2]);

    public static readonly GuideExcerpt Tsconfig = new(TsconfigFile, """
        "compilerOptions": {
            "strict": true,
            "target": "ES2019",
            "module": "ESNext",
            "moduleResolution": "bundler",
            "verbatimModuleSyntax": true,
            "isolatedModules": true,
            "useDefineForClassFields": true,
            "resolveJsonModule": true,
            "lib": [ "DOM", "DOM.Iterable", "ES2019" ],
            "esModuleInterop": true,
            "skipLibCheck": true,
            "forceConsistentCasingInFileNames": true,
            "noEmit": true
        },
        "include": [ "Scripts" ],
        "exclude": [ "node_modules" ]
        """, [2, 3, 10, 14, 16]);

    public static readonly GuideExcerpt JavaScriptTarget = new(ClientCoreCsprojFile, """
        <Target Name="BuildJavaScript" Inputs="@(TypeScriptFiles);tsconfig.json;package.json;package-lock.json" Outputs="wwwroot\scripts\app.js">
            <Exec Command="node_modules/.bin/tsc" StandardOutputImportance="high" StandardErrorImportance="high" />
            <Exec Command="node_modules/.bin/esbuild Scripts/index.ts --bundle --target=safari15,firefox100,chrome95 --outfile=wwwroot/scripts/app.js --minify --sourcemap" StandardOutputImportance="high" StandardErrorImportance="high" />
        </Target>
        """, [2, 3]);

    public static readonly GuideExcerpt CssTarget = new(ClientCoreCsprojFile, """
        <Target Name="BuildCssFiles">
            <Exec Command="node_modules/.bin/sass Components:Components Styles/app.scss:wwwroot/styles/app.css --style compressed --silence-deprecation=import --update --color" StandardOutputImportance="high" StandardErrorImportance="high" LogStandardErrorAsError="true" />
        </Target>
        """, [2]);

    public static readonly GuideExcerpt ResidualCss = new(BuildPropsFile, """
        <Target Name="DeleteResidualRazorCssFiles" BeforeTargets="ComputeCssScope">
            <ItemGroup>
                <RazorCssFiles Include="**\*.razor.css*" />
                <ResidualRazorCssFiles Include="@(RazorCssFiles)" Condition="!Exists('%(RecursiveDir)%(FileName)')" />
            </ItemGroup>
            <Delete Files="@(ResidualRazorCssFiles)" />
        </Target>
        """, [4, 6]);

    public static readonly GuideExcerpt IndexTs = new(IndexTsFile, """
        import './bswup';
        import './theme';
        import './events';
        import { App } from './App';
        import { WebInteropApp } from './WebInteropApp';

        // Expose classes on window global
        (window as any).App = App;
        (window as any).WebInteropApp = WebInteropApp;
        """, [4, 8]);

    public static readonly GuideExcerpt AppTs = new(AppTsFile, """
        export class App {
            // ...

            public static async tryUpdatePwa(autoReload: boolean) {
                const bswup = window.BitBswup; // https://bitplatform.dev/bswup
                if (!bswup) return;

                // ...
                if (autoReload) {
                    if (await bswup.skipWaiting()) return; // Use new service worker if available and reload the page.
                }
                // ...
            }
        }
        """, [1, 4]);

    public static readonly GuideExcerpt WebAppUpdate = new(WebAppUpdateServiceFile, """
        public partial class WebAppUpdateService : IAppUpdateService
        {
            [AutoInject] private IJSRuntime jsRuntime = default!;

            public async Task ForceUpdate()
            {
                const bool autoReload = true;
                await jsRuntime.InvokeVoidAsync("App.tryUpdatePwa", autoReload);
            }
        }
        """, [8]);

    public static readonly GuideExcerpt JsRuntimeExtensions = new(JsRuntimeExtensionsFile, """
        namespace Microsoft.JSInterop;

        public static partial class IJSRuntimeExtensions
        {
            extension(IJSRuntime jsRuntime)
            {
                // ...

                /// <summary>
                /// The return value would be false during pre-rendering
                /// </summary>
                public bool IsInitialized()
                {
                    return jsRuntime is not null && jsRuntime.IsRuntimeInvalid() is false;
                }
            }
        }
        """, [1, 5, 12]);

    //#if (captcha == "reCaptcha")
    public static readonly GuideExcerpt Recaptcha = new(JsRuntimeExtensionsFile, """
        public ValueTask<string> GoogleRecaptchaGetResponse()
        {
            return jsRuntime.InvokeAsync<string>("grecaptcha.getResponse");
        }
        """, [3]);
    //#endif

    public static readonly GuideExcerpt BridgeDotNet = new(AppJsBridgeFile, """
        protected override async Task OnAfterFirstRenderAsync()
        {
            await base.OnAfterFirstRenderAsync();

            dotnetObj = DotNetObjectReference.Create(this);
            // ...
            await JSRuntime.InvokeVoidAsync("App.registerJsBridge", dotnetObj, androidAppWebOtpService?.IsSupported is true, androidAppPhoneNumberHintService?.IsSupported is true);
        }

        [JSInvokable(nameof(PublishMessage))]
        public async Task PublishMessage(string message, string? payload)
        {
            PubSubService.Publish(message, payload);
        }
        """, [5, 7, 10, 13]);

    public static readonly GuideExcerpt BridgeTs = new(AppTsFile, """
        export class App {
            private static jsBridgeObj: DotNetObject;

            public static registerJsBridge(dotnetObj: DotNetObject, hasAndroidAppWebOtp: boolean, hasAndroidAppPhoneNumberHint: boolean) {
                App.jsBridgeObj = dotnetObj;
                // ...
            }

            public static publishMessage(message: string, payload: unknown) {
                return App.jsBridgeObj?.invokeMethodAsync('PublishMessage', message, payload);
            }
        }
        """, [2, 5, 10]);

    public static readonly GuideExcerpt EventsTs = new(EventsTsFile, """
        window.addEventListener('storage', handleStorage);

        // Fires only in the other tabs, so they follow a sign-in or sign-out made in this one (See AuthManager).
        function handleStorage(e: StorageEvent) {
            if (e.storageArea !== window.localStorage) return;

            App.publishMessage('LOCAL_STORAGE_CHANGED', e.key);
        }
        """, [7]);

    public static readonly GuideExcerpt AuthManagerSubscribe = new(AuthManagerFile, """
        unsubscribeLocalStorageChanged = pubSubService.Subscribe(ClientAppMessages.LOCAL_STORAGE_CHANGED, async payload =>
        {
            if (payload is string key && IAuthTokenProvider.IsTokenStorageKey(key) is false)
                return;

            await NotifyActiveAccountChanged(softRestartOnSwitch: true);
        });
        """, [1]);

    public static readonly GuideExcerpt Typings = new(TypingsFile, """
        // Blazor types:
        declare interface DotNetObject {
            invokeMethod<T>(methodIdentifier: string, ...args: any[]): T;
            invokeMethodAsync<T>(methodIdentifier: string, ...args: any[]): Promise<T>;
            dispose(): void;
        }
        """, [2, 4]);

    // The worked example: a package the project doesn't have, added end to end.

    public static readonly GuideExcerpt ConfettiInstall = new("A terminal, in src/Client/Boilerplate.Client.Core", """
        npm install canvas-confetti
        npm install --save-dev @types/canvas-confetti
        """, []);

    public static readonly GuideExcerpt ConfettiPackageJson = new(PackageJsonFile, """
        {
            "engines": {
                "node": ">=24"
            },
            "devDependencies": {
                "@types/canvas-confetti": "^1.9.0",
                "esbuild": "0.28.2",
                "sass": "1.108.2",
                "typescript": "7.0.2"
            },
            "dependencies": {
                "canvas-confetti": "^1.9.4"
            }
        }
        """, [6, 12]);

    public static readonly GuideExcerpt ConfettiAppTs = new(AppTsFile, """
        import { AndroidAppWebOtp } from './AndroidAppWebOtp';
        import { AndroidAppPhoneNumberHint } from './AndroidAppPhoneNumberHint';
        import confetti from 'canvas-confetti';

        export class App {
            // ... existing members ...

            public static celebrate() {
                confetti({ particleCount: 120, spread: 70 });
            }
        }
        """, [3, 8, 9]);

    public static readonly GuideExcerpt ConfettiExtension = new(JsRuntimeExtensionsFile, """
        extension(IJSRuntime jsRuntime)
        {
            // ... existing members ...

            public ValueTask Celebrate()
            {
                return jsRuntime.InvokeVoidAsync("App.celebrate");
            }
        }
        """, [5, 7]);

    public static readonly GuideExcerpt ConfettiRazor = new("Your page's .razor", """
        <BitButton OnClick="WrapHandled(Celebrate)">Celebrate</BitButton>
        """, []);

    public static readonly GuideExcerpt ConfettiCodeBehind = new("Your page's .razor.cs", """
        private async Task Celebrate()
        {
            await JSRuntime.Celebrate();
        }
        """, [3]);

    public static readonly GuideExcerpt ConfettiBuild = new("A terminal", """
        cd src/Server/Boilerplate.Server.Web
        dotnet build
        """, []);

    public static readonly GuideExcerpt MyHelpers = new("src/Client/Boilerplate.Client.Core/Scripts/MyHelpers.ts", """
        export function myHelper(): string {
            return "Hello from TypeScript!";
        }
        """, [1]);

    public static readonly GuideExcerpt MyHelpersImport = new(IndexTsFile, """
        import { myHelper } from './MyHelpers';

        (window as any).myHelper = myHelper;
        """, [1, 3]);

    /// <summary>What runs before C# compiles, in order (BeforeBuildTasks).</summary>
    public static readonly TypeScriptBuildStep[] BuildSteps =
    [
        new("InstallNodejsDependencies", "npm install", ["package.json", "package-lock.json"], ["node_modules"],
            "only when either file changed"),
        new("BuildJavaScript, first", "tsc", ["Scripts/**/*.ts", "tsconfig.json"], ["nothing"],
            "checks the types; an error stops the build", WritesNothing: true),
        new("BuildJavaScript, then", "esbuild", ["Scripts/index.ts and all it imports"], ["wwwroot/scripts/app.js", "app.js.map"],
            "bundles and minifies; only when a .ts or its settings changed"),
        new("BuildCssFiles", "sass", ["Styles/app.scss", "Components/**/*.razor.scss"], ["wwwroot/styles/app.css", "*.razor.css beside each"],
            "compressed; rewrites only what changed")
    ];

    /// <summary>Where each app loads the bundle.</summary>
    public static readonly string[][] LoadedBy =
    [
        ["Server.Web", "Components/App.razor"],
        ["Client.Web", "wwwroot/index.html"],
        ["Client.Maui", "wwwroot/index.html"],
        ["Client.Windows", "Client.Maui's index.html"],
        ["Client.Linux", "Client.Maui's index.html"]
    ];

    /// <summary>The calls between C# and the browser that the project makes.</summary>
    public static readonly TypeScriptBridgeRow[] Bridge =
    [
        new(true, "jsRuntime.InvokeVoidAsync(\"App.tryUpdatePwa\", true)", "App.tryUpdatePwa(autoReload)",
            "C# calls a static method of App, by its name on window"),
        new(true, "JSRuntime.InvokeVoidAsync(\"App.registerJsBridge\", dotnetObj, ...)", "App.jsBridgeObj = dotnetObj",
            "once, when Routes renders AppJsBridge: JavaScript keeps a handle on it"),
        new(false, "[JSInvokable] PublishMessage(message, payload)", "App.jsBridgeObj.invokeMethodAsync('PublishMessage', ...)",
            "JavaScript calls a [JSInvokable] method through that handle"),
        new(false, "PubSubService.Subscribe(LOCAL_STORAGE_CHANGED, ...)", "App.publishMessage('LOCAL_STORAGE_CHANGED', key)",
            "so any C# code can hear what the browser says")
    ];

    public static readonly BoardSource[] Sources =
    [
        new(ClientCoreCsprojFile),
        new(PackageJsonFile),
        new(TsconfigFile),
        new(BuildPropsFile),
        new(IndexTsFile),
        new(AppTsFile),
        new(EventsTsFile),
        new(TypingsFile),
        new(JsRuntimeExtensionsFile),
        new(AppJsBridgeFile),
        new(AuthManagerFile),
        new(WebAppUpdateServiceFile),
        //#if (ads == true)
        new(AdsServiceFile),
        //#endif
        new(ServerAppRazorFile),
        new(WebIndexFile),
        new(MauiIndexFile),
        new("esbuild's documentation", "https://esbuild.github.io/api/", "2026-12-05"),
        new("canvas-confetti on npm, the worked example's package", "https://www.npmjs.com/package/canvas-confetti", "2026-12-05"),
        new("Ask your own question", "https://bitplatform.dev/ask")
    ];
}
