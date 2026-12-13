namespace Boilerplate.Tests.Internal.Infrastructure;

/// <summary>
/// What a test needs, so a run can target one of them, e.g. <c>dotnet test --filter "TestCategory=Web"</c>: the platform
/// a test of the deployed demos drives, or the template's own tree.
/// </summary>
public static class TestCategories
{
    /// <summary>Checks of the template's own tree (template.json, the solution files, its docs, this suite's own helpers), which start no server.</summary>
    public const string Template = "Template";

    /// <summary>Checks that only the template's own tree can run, on an in-process <see cref="AppTestServer"/>.</summary>
    public const string TemplateServer = "TemplateServer";

    /// <summary>Tests against the deployed web apps listed in <see cref="DeployedApps"/>.</summary>
    public const string Web = "Web";

    /// <summary>Tests driving the installed apps' WebView over CDP; see <see cref="IPlaywrightExtensions"/>.</summary>
    public const string Android = "Android";
    public const string Windows = "Windows";

    /// <summary>Browserless tests calling the deployed APIs and their database through <see cref="DeployedApiClientProvider"/>.</summary>
    public const string Api = "Api";
}
