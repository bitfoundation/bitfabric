//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ProjectFiles;

/// <summary>
/// A project of the solution, the group it sits in, whether <c>Boilerplate.Web.slnf</c> loads it, and whether the
/// <c>DebugBlazorServer</c> configuration builds it. <c>Boilerplate.slnx</c> loads every one.
/// </summary>
public sealed record ProjectFilesSolutionRow(string Project, string Group, bool InWebFilter, bool BuildsOnDebugBlazorServer);

/// <summary>
/// What the project's root files board shows, read from the files it points at. A part that exists only with a template
/// option, such as the AppHost with .NET Aspire or the extra test projects with the advanced tests, is in that option's
/// condition. The excerpts are the project's own files, trimmed to the lines a block is about.
/// </summary>
public static class ProjectFilesFacts
{
    public const string EditorConfigFile = ".editorconfig";
    public const string GitAttributesFile = ".gitattributes";
    public const string GitIgnoreFile = ".gitignore";
    public const string GitLeaksFile = ".gitleaks.toml";
    public const string SecretScanningFile = ".github/secret_scanning.yml";
    public const string SpellFile = "vs-spell.dic";
    public const string GlobalJsonFile = "global.json";
    public const string DotnetConfigFile = "dotnet.config";
    public const string SlnxFile = "Boilerplate.slnx";
    public const string SlnFile = "Boilerplate.sln";
    public const string SlnfFile = "Boilerplate.Web.slnf";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string PackagesPropsFile = "src/Directory.Packages.props";
    public const string CleanBatFile = "Clean.bat";
    public const string CleanShFile = "Clean.sh";
    public const string TranslatorFile = "Bit.ResxTranslator.json";
    public const string CultureInfoManagerFile = "src/Shared/Infrastructure/Services/CultureInfoManager.cs";
    public const string MainActivityFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/MainActivity.cs";
    public const string VsConfigFile = ".vsconfig";
    public const string VsSettingsFile = "settings.VisualStudio.json";
    public const string VsCodeSettingsFile = ".vscode/settings.json";
    public const string VsCodeExtensionsFile = ".vscode/extensions.json";
    public const string VsCodeLaunchFile = ".vscode/launch.json";
    public const string VsCodeTasksFile = ".vscode/tasks.json";
    public const string VsCodeMcpFile = ".vscode/mcp.json";
    public const string ClaudeSettingsFile = ".claude/settings.json";
    public const string ReadmeFile = "README.md";
    public const string BitJsonFile = "bit.json";
    public const string SpecsFile = "specs/README.md";
    public const string ServerSharedProjectFile = "src/Server/Boilerplate.Server.Shared/Boilerplate.Server.Shared.csproj";
    public const string CiFile = ".github/workflows/ci.yml";
    public const string CdTestFile = ".github/workflows/cd-test.yml";
    public const string CdProductionFile = ".github/workflows/cd-production.yml";
    public const string CdTemplateFile = ".github/workflows/cd-template.yml";
    public const string DevContainerFile = ".devcontainer/devcontainer.json";
    //#if (aspire == true)
    public const string AspireConfigFile = "aspire.config.json";
    //#endif

    // The guide's version lines, kept as the guide had them: version-bump moves them with every release.
    public const string TranslateCommand = "dnx Bit.Cli --version 11.1.0-pre-01 -- translate";
    public const string CentralPackageVersion = """<PackageVersion Include="Bit.BlazorUI" Version="11.1.0-pre-01" />""";

    public static readonly GuideExcerpt EditorConfigAll = new(EditorConfigFile, """
        [*]
        indent_style = space
        indent_size = 4
        charset = utf-8
        end_of_line = lf
        trim_trailing_whitespace = true
        insert_final_newline = true
        spelling_exclusion_path = vs-spell.dic
        """, [2, 3, 5, 8]);

    public static readonly GuideExcerpt EditorConfigCs = new(EditorConfigFile, """
        [*.cs]
        # var preferences
        csharp_style_namespace_declarations = file_scoped:warning
        csharp_style_var_for_built_in_types = true:silent
        csharp_style_var_when_type_is_apparent = true:silent
        # ...
        # New line preferences
        csharp_new_line_before_open_brace = all
        csharp_new_line_before_else = true
        # ...
        dotnet_diagnostic.NonAsyncEFCoreMethodsUsageAnalyzer.severity = error
        # ...
        dotnet_diagnostic.MSTEST0017.severity = error
        """, [3, 8, 11, 13]);

    public static readonly GuideExcerpt GitAttributes = new(GitAttributesFile, """
        * text=auto eol=lf

        # Ensure shell scripts remain executable on Linux by enforcing LF line endings
        *.sh text eol=lf

        # cmd.exe mis-parses LF-only labels and multi-line blocks, so batch files keep CRLF
        *.bat text eol=crlf
        *.cmd text eol=crlf
        """, [1, 7]);

    public static readonly GuideExcerpt GlobalJson = new(GlobalJsonFile, """
        {
            "sdk": {
                "version": "11.0.100",
                "rollForward": "latestFeature"
            },
            "test": {
                "runner": "Microsoft.Testing.Platform"
            }
        }
        """, [3, 4, 7]);

    public static readonly GuideExcerpt BuildPropsCommon = new(BuildPropsFile, """
        <Nullable>enable</Nullable>
        <ImplicitUsings>enable</ImplicitUsings>
        <GenerateDocumentationFile>true</GenerateDocumentationFile>
        <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
        <NoWarn>$(NoWarn);CS1998;CS1591;ASPIREPROXYENDPOINTS001;RMG012;RMG020</NoWarn>
        <WarningsAsErrors>$(WarningsAsErrors);CS0114;CS8785;RZ10012;ASP0018;IDE0161</WarningsAsErrors>

        <Version>0.0.1</Version>
        <ApplicationDisplayVersion>$(Version)</ApplicationDisplayVersion>
        """, [8, 9]);

    public static readonly GuideExcerpt BuildPropsConstants = new(BuildPropsFile, """
        <Configurations>Debug;Release;DebugBlazorServer;</Configurations>

        <Environment Condition="'$(Environment)' == '' AND '$(Configuration)' == 'Release'">Production</Environment>
        <Environment Condition="'$(Environment)' == '' AND  $(Configuration.Contains('Debug'))">Development</Environment>

        <DefineConstants Condition="  $(TargetFramework.Contains('-android')) ">$(DefineConstants);Android</DefineConstants>
        <DefineConstants Condition="  $(TargetFramework.Contains('-ios')) ">$(DefineConstants);iOS</DefineConstants>
        <DefineConstants Condition="  $(TargetFramework.Contains('-windows')) ">$(DefineConstants);Windows</DefineConstants>
        <DefineConstants Condition="  $(TargetFramework.Contains('-mac')) ">$(DefineConstants);Mac</DefineConstants>
        <DefineConstants Condition=" '$(InvariantGlobalization)' == 'true' ">$(DefineConstants);InvariantGlobalization</DefineConstants>
        <DefineConstants>$(DefineConstants);$(Environment);$(Configuration)</DefineConstants>
        <DefineConstants Condition="$(Configuration.Contains('Debug'))">$(DefineConstants);DEBUG</DefineConstants>
        """, [3, 4, 11, 12]);

    public static readonly GuideExcerpt BuildPropsUsings = new(BuildPropsFile, """
        <ItemGroup>
            <Using Include="System.Net.Http" />
            <Using Include="System.Text.Json" />
            <!-- ... -->
            <Using Include="Boilerplate.Shared.Infrastructure.Dtos" />
            <Using Include="Boilerplate.Shared.Infrastructure.Services" />
            <Using Include="Boilerplate.Shared.Infrastructure.Exceptions" />
            <!-- ... -->

            <PackageReference Include="Bit.CodeAnalyzers" />
            <PackageReference Include="Bit.SourceGenerators" />
        </ItemGroup>
        """, [10, 11]);

    public static readonly GuideExcerpt PackagesProps = new(PackagesPropsFile, $"""
        <!-- https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management -->
        <PackageVersion Include="Bit.Butil" Version="11.1.0-pre-01" />
        {CentralPackageVersion}
        <PackageVersion Include="Bit.BlazorUI.Icons" Version="11.1.0-pre-01" />
        <!-- ... -->
        """, [3]);

    public static readonly GuideExcerpt PackageReference = new("src/Client/Boilerplate.Client.Core/Boilerplate.Client.Core.csproj", """
        <PackageReference Include="Bit.BlazorUI" />
        """, []);

    public static readonly GuideExcerpt Clean = new(CleanShFile, """
        #!/bin/bash
        # Deletes the build outputs git ignores in this project, with bit CLI. "bit clean --help" says what it deletes.
        exec bit clean "$(dirname "$0")"
        """, [3]);

    public static readonly GuideExcerpt Translator = new(TranslatorFile, """
        {
            "DefaultLanguage": "en",

            "SupportedLanguages": [ "nl", "fa", "sv", "hi", "zh", "es", "fr", "ar", "de", "da" ],

            "ResxPaths": [ "/src/Shared/**/*.resx", "/src/Server/**/*.resx", "/src/Client/**/*.resx", "/src/Workbench/**/*.resx" ],

            "OpenAI": {
                "Model": "gpt-6-luna",
                "Endpoint": "https://api.openai.com/v1",
                "ApiKey": null,
                "ApiKey__Comment": "Leave it null: git keeps this file. Put the key in the OpenAI__ApiKey environment variable instead, and in CI pass it from a secret."
            }
        }
        """, [4, 9, 10, 11]);

    public static readonly GuideExcerpt VsConfig = new(VsConfigFile, """
        {
            "version": "1.0",
            "components": [
                "Microsoft.VisualStudio.Workload.NetWeb",
                "Microsoft.VisualStudio.Workload.NetCrossPlat",
                "Component.Android.SDK.MAUI"
            ],
            "extensions": [
                "https://marketplace.visualstudio.com/items?itemName=TomEnglert.ResXManager"
            ]
        }
        """, [4, 5, 6, 9]);

    public static readonly GuideExcerpt VsSettings = new(VsSettingsFile, """
        "languages.defaults.tabs.tabSize": 4,
        "environment.documents.saveWithSpecificEncoding": true,
        "environment.documents.saveEncoding": "utf-8-nobom;65001",
        "debugging.hotReload.enableHotReload": true,
        "debugging.hotReload.applyOnFileSave": true,
        "debugging.hotReload.enableForNoDebugLaunch": true,
        "projectsAndSolutions.aspNetCore.general.hotReloadCssChanges": true,
        "copilot.general.completions.enableNextEditSuggestions": true,
        "copilot.general.editor.enableAdaptivePaste": true,
        "copilot.general.chat.enablePlanning": true,
        "copilot.general.chat.enableCopilotCodingAgent": true,
        "languages.razor.tabs.character": "space",
        """, [3, 4, 5, 7]);

    public static readonly GuideExcerpt VsCodeSettings = new(VsCodeSettingsFile, """
        "files.eol": "\n",
        "dotnet.defaultSolution": "Boilerplate.Web.slnf",
        "dotnet.unitTests.runSettingsPath": "src/Tests/.runsettings",
        "chat.permissions.default": "autopilot",
        "chat.defaultConfiguration": {
            "approvals": "assisted"
        },
        "chat.agent.maxRequests": 1000,
        "explorer.fileNesting.patterns": {
            "*.resx": "$(capture).*.resx",
            "*.razor": "$(capture).*.razor, $(capture).razor.cs, $(capture).razor.scss",
            "*.scss": "$(capture).*.scss, $(capture).css, $(capture).css.map",
            "AGENTS.md": "CLAUDE.md, GEMINI.md, COPILOT.md"
        },
        """, [2, 11]);

    public static readonly GuideExcerpt VsCodeLaunch = new(VsCodeLaunchFile, """
        {
            "name": "C#: Boilerplate.Server.Web Debug",
            "type": "dotnet",
            "request": "launch",
            "projectPath": "${workspaceFolder}/src/Server/Boilerplate.Server.Web/Boilerplate.Server.Web.csproj"
        },
        {
            "name": "C#: Boilerplate.Server.Api Debug",
            // ...
        }
        """, [2, 8]);

    public static readonly GuideExcerpt Mcp = new(VsCodeMcpFile, """
        "servers": {
            "bitfabric-public": {
                "type": "http",
                "url": "https://api.bitfabric.co/public-mcp"
            },
            "dev-mcp-test": {
                "type": "http",
                "url": "https://use-your-test-api-server-url-here.com/dev-mcp"
            },
            "dev-mcp-production": {
                // the same, with your Production api's address
            },
            "bitfabric": {
                "type": "http",
                "url": "https://api.bitfabric.co/mcp"
            },
            "aspire": { "type": "stdio", "command": "aspire", "args": [ "agent", "mcp" ] },
            "playwright": {
                "type": "stdio",
                "command": "npx",
                // "-y", "@playwright/mcp@latest" and its output folder
            }
        }
        """, [2, 6, 10, 13, 17, 18]);

    public static readonly GuideExcerpt GitIgnore = new(GitIgnoreFile, """
        # Boilerplate
        *.map
        *Resource.designer.cs
        /**/*.css
        # ...
        /src/Client/Boilerplate.Client.Core/Scripts/*.js
        /src/Client/Boilerplate.Client.Core/wwwroot/scripts/app*.js
        # ...
        /src/Client/Boilerplate.Client.Maui/Platforms/Android/google-services.json

        .env
        aspire-output/
        .playwright-mcp/
        # ...
        *.keystore
        *.pfx
        """, [2, 3, 4, 6, 9, 11]);

    public static readonly GuideExcerpt BitJson = new(BitJsonFile, """
        {
            "template": "bit-bp",
            "version": "11.1.0-pre-01",
            "name": "Boilerplate",
            "options": {
                "framework": "net11.0",
                "database": "bit-option-database",
                "aspire": "bit-option-aspire",
                // ... every other option
            }
        }
        """, [3, 5]);

    public static readonly GuideExcerpt DevContainer = new(DevContainerFile, """
        "image": "mcr.microsoft.com/dotnet/sdk:11.0.100",
        "waitFor": "onCreateCommand",
        "onCreateCommand": "dotnet tool install --global Bit.Cli --version 11.1.0-pre-01 && /root/.dotnet/tools/bit setup --yes",
        "forwardPorts": [ 2030, 2031, 2032, 2033, 4030, 5030, 5031 ],
        "features": {
            "ghcr.io/devcontainers/features/docker-in-docker:4": {},
            "ghcr.io/devcontainers/features/sshd:1": {}
        },
        """, [1, 3, 6, 7]);

    /// <summary>Every project of the solution, and which files load and build it.</summary>
    public static readonly ProjectFilesSolutionRow[] Solution =
    [
        new("Server.Web", "Server", true, true),
        new("Server.Api", "Server", true, true),
        new("Server.Shared", "Server", true, true),
        //#if (aspire == true)
        new("Server.AppHost", "Server", true, true),
        //#endif
        new("Client.Core", "Client", true, true),
        new("Client.Web", "Client", true, false),
        new("Client.Maui", "Client", false, false),
        new("Client.Windows", "Client", false, false),
        new("Shared", "Shared", true, true),
        new("Tests", "Tests", true, false),
        //#if (advancedTests == true)
        new("WorkbenchTests", "Tests", true, false),
        //#endif
        new("LandingPage.Client", "Landing page", true, false),
        new("LandingPage.Server", "Landing page", true, false),
        //#if (advancedTests == true)
        new("LandingPage.Tests", "Landing page", true, false),
        //#endif
        new("Workbench", "Workbench", true, false)
    ];

    public static readonly BoardSource[] Sources =
    [
        new(EditorConfigFile),
        new(GitAttributesFile),
        new(SpellFile),
        new(GlobalJsonFile),
        new(DotnetConfigFile),
        new(SlnxFile),
        new(SlnfFile),
        new(BuildPropsFile),
        new(PackagesPropsFile),
        new(CleanBatFile),
        new(CleanShFile),
        new(TranslatorFile),
        new(VsConfigFile),
        new(VsSettingsFile),
        new(VsCodeSettingsFile),
        new(VsCodeExtensionsFile),
        new(VsCodeLaunchFile),
        new(VsCodeTasksFile),
        new(VsCodeMcpFile),
        new(ClaudeSettingsFile),
        new(GitIgnoreFile),
        new(GitLeaksFile),
        new(SecretScanningFile),
        new(ReadmeFile),
        new(BitJsonFile),
        new(SpecsFile),
        new(CiFile),
        new(CdTestFile),
        new(CdProductionFile),
        new(CdTemplateFile),
        new(DevContainerFile),
        //#if (aspire == true)
        new(AspireConfigFile),
        //#endif
        new("bit CLI", "https://github.com/bitfoundation/bitfabric/tree/main/src/Cli"),
        new("Model Context Protocol", "https://modelcontextprotocol.io")
    ];
}
