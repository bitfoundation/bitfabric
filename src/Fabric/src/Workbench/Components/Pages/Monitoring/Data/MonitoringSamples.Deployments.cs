using Bit.Fabric.Shared.Features.Diagnostic;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

public static partial class MonitoringSamples
{
    /// <summary>What a deployment of a sample project changed in its settings, by how many deployments it is from the newest.</summary>
    private sealed record DeploymentStory(string? TemplateVersion = null, bool NotRead = false, Action<BitFabricSettingsDto>? Change = null);

    /// <summary>
    /// The stories the Deployments tab tells: your app's newest upgraded the template and turned caching on, the one before
    /// added Persian and passkeys, and the oldest came before bit Fabric read settings; the shop turned pre-rendering off
    /// just before its database went down; the others each changed one thing, or nothing.
    /// </summary>
    private static readonly Dictionary<string, DeploymentStory[]> deploymentStories = new()
    {
        ["yourapp"] =
        [
            new("11.0.0", Change: settings =>
            {
                settings.Template.Version = "11.0.0";
                settings.Deployment.DotnetVersion = "11.0.0";
                settings.Caching.OutputCachingEnabled = true;
                settings.Caching.CdnEdgeCachingEnabled = true;
                settings.Rendering.BlazorMode = "BlazorWebAssembly";
            }),
            new("10.7.0", Change: settings =>
            {
                settings.Languages.Supported = ["en-US", "fa-IR"];
                settings.Security.PasskeysEnabled = true;
            }),
            new("10.7.0", NotRead: true)
        ],
        ["brightcart"] =
        [
            new(Change: settings =>
            {
                settings.Rendering.PrerenderEnabled = false;
                settings.Telemetry.SamplingRatio = 1;
            }),
            new(Change: settings =>
            {
                settings.Apps.MinimumAndroidVersion = "2.4.0";
                settings.Apps.MinimumIosVersion = "2.4.0";
            }),
            new()
        ],
        ["fieldnote"] =
        [
            new(Change: settings => settings.Telemetry.SentryConfigured = true),
            new(Change: settings => settings.Security.TwoFactorRequired = true)
        ],
        ["ledgerline"] = [new(Change: settings => settings.Caching.CloudflareCachePurgeConfigured = true)],
        ["inkpad"] = [new(Change: settings => settings.Security.StrictTransportSecurity = "max-age=31536000; includeSubDomains")],
        ["stockroom"] = [new(Change: settings => settings.Security.SignUpOpen = false)],
        ["tablewise"] = [new(Change: settings => settings.Rendering.BlazorMode = "BlazorAuto")]
    };

    /// <summary>
    /// Each deployment of a project with the settings bit Fabric read right after it, as the server keeps them (See
    /// ProjectProber.RefreshSettings): oldest first, each compared with the settings read before it.
    /// </summary>
    private static void AddDeployments(SampleProject project)
    {
        var deploys = project.Starts.Where(start => start.IsDeploy).OrderBy(start => start.At).ToArray();
        var stories = deploymentStories.GetValueOrDefault(project.Key, []);
        var current = BaseSettings(project, stories.LastOrDefault()?.TemplateVersion ?? project.TemplateVersion);

        // What bit Fabric read when it connected: the settings before the first deployment it saw.
        string? held = Json(current);

        for (var index = 0; index < deploys.Length; index++)
        {
            var deploy = deploys[index];
            var story = stories.ElementAtOrDefault(deploys.Length - 1 - index) ?? new();
            var plus = deploy.ApplicationVersion?.IndexOf('+') ?? -1;

            current.Deployment.ApplicationVersion = plus < 0 ? deploy.ApplicationVersion : deploy.ApplicationVersion![..plus];
            current.Deployment.Commit = plus < 0 ? null : deploy.ApplicationVersion![(plus + 1)..];
            current.Deployment.StartedAt = deploy.At;
            story.Change?.Invoke(current);

            var settings = story.NotRead ? null : Json(current);

            project.Deployments.Add(new(MonitoringNoise.IdOf($"{project.Key}:deployment:{index}"), deploy.At, deploy.ApplicationVersion,
                                        story.TemplateVersion ?? project.TemplateVersion, settings, settings is null ? null : held));

            if (settings is not null)
            {
                held = settings;
            }
        }
    }

    /// <summary>A template app's settings as a project made with the usual options reports them.</summary>
    private static BitFabricSettingsDto BaseSettings(SampleProject project, string? templateVersion) => new()
    {
        Template = new()
        {
            Version = templateVersion,
            Options = new()
            {
                ["framework"] = "net11.0",
                ["database"] = "PostgreSQL",
                ["filesStorage"] = "S3",
                ["api"] = project.ServerAddress is null ? "Integrated" : "Standalone",
                ["multitenant"] = "True",
                ["signalR"] = "True",
                ["offlineDb"] = "False",
                ["notification"] = "True",
                ["sentry"] = "False",
                ["appInsights"] = "False",
                ["cloudflare"] = "True"
            }
        },
        Deployment = new() { Environment = project.Environment, DotnetVersion = templateVersion?.StartsWith("11", StringComparison.Ordinal) is true ? "11.0.0" : "10.0.4" },
        Rendering = new() { BlazorMode = project.Key is "tablewise" ? "BlazorServer" : "BlazorAuto", PrerenderEnabled = true, ServiceWorkerAssetsUrl = "/service-worker-assets.js" },
        Caching = new(),
        Security = new()
        {
            ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'self'",
            RateLimitPolicies = ["identity"],
            PasskeysEnabled = false,
            SignUpOpen = true
        },
        Languages = new() { Supported = ["en-US"], Default = "en-US" },
        Apps = new() { GooglePlayId = $"com.{project.Key}.app" },
        Telemetry = new() { SamplingRatio = 0.1, DashboardMaxLogCount = 10_000, DashboardMaxTraceCount = 10_000, OtlpExporterConfigured = true }
    };

    private static string Json(BitFabricSettingsDto settings) => JsonSerializer.Serialize(settings, AppJsonContext.Default.BitFabricSettingsDto);
}
