using System.Text.Json.Nodes;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// The <c>--vscode-*</c> variables a webview of VS Code gets, for the ones bit's pages read, in VS Code's default themes:
/// Dark Modern and Light Modern, read from VS Code's theme-defaults on 2026-12-10, and VS Code's own defaults where they
/// leave one out.
/// </summary>
public static class VsCodeTheme
{
    private const string FontFamily = "-apple-system, BlinkMacSystemFont, \"Segoe WPC\", \"Segoe UI\", system-ui, \"Ubuntu\", \"Droid Sans\", sans-serif";

    public static JsonObject Vars(bool isDark)
    {
        var vars = new JsonObject
        {
            ["--vscode-font-family"] = FontFamily,
            ["--vscode-font-size"] = "13px"
        };

        foreach (var (name, value) in isDark ? Dark : Light)
        {
            vars[name] = value;
        }

        return vars;
    }

    private static readonly (string Name, string Value)[] Dark =
    [
        ("--vscode-editor-background", "#1f1f1f"),
        ("--vscode-sideBar-background", "#181818"),
        ("--vscode-foreground", "#cccccc"),
        ("--vscode-descriptionForeground", "#9d9d9d"),
        ("--vscode-disabledForeground", "rgba(204, 204, 204, 0.5)"),
        ("--vscode-button-background", "#0078d4"),
        ("--vscode-button-hoverBackground", "#026ec1"),
        ("--vscode-button-foreground", "#ffffff"),
        ("--vscode-textLink-foreground", "#4daafc"),
        ("--vscode-focusBorder", "#0078d4"),
        ("--vscode-widget-border", "#313131"),
        ("--vscode-input-border", "#3c3c3c"),
        ("--vscode-panel-border", "#2b2b2b"),
        ("--vscode-errorForeground", "#f85149"),
        ("--vscode-editorWarning-foreground", "#cca700"),
        ("--vscode-list-warningForeground", "#cca700"),
        ("--vscode-gitDecoration-untrackedResourceForeground", "#73c991"),
        ("--vscode-testing-iconPassed", "#73c991"),
        ("--vscode-editor-selectionBackground", "#264f78")
    ];

    private static readonly (string Name, string Value)[] Light =
    [
        ("--vscode-editor-background", "#ffffff"),
        ("--vscode-sideBar-background", "#f8f8f8"),
        ("--vscode-foreground", "#3b3b3b"),
        ("--vscode-descriptionForeground", "#3b3b3b"),
        ("--vscode-disabledForeground", "rgba(97, 97, 97, 0.5)"),
        ("--vscode-button-background", "#005fb8"),
        ("--vscode-button-hoverBackground", "#0258a8"),
        ("--vscode-button-foreground", "#ffffff"),
        ("--vscode-textLink-foreground", "#005fb8"),
        ("--vscode-focusBorder", "#005fb8"),
        ("--vscode-widget-border", "#e5e5e5"),
        ("--vscode-input-border", "#cecece"),
        ("--vscode-panel-border", "#e5e5e5"),
        ("--vscode-errorForeground", "#f85149"),
        ("--vscode-editorWarning-foreground", "#bf8803"),
        ("--vscode-list-warningForeground", "#855f00"),
        ("--vscode-gitDecoration-untrackedResourceForeground", "#007100"),
        ("--vscode-testing-iconPassed", "#73c991"),
        ("--vscode-editor-selectionBackground", "#add6ff")
    ];
}
