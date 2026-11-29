namespace Bit.Fabric.Shared.Features.Monitoring.Dtos;

/// <summary>
/// A page of the deployments bit Fabric saw of one environment, newest first, as its Deployments tab shows them
/// (bitfabric-internal/specs/monitoring.md, A project's Deployments tab).
/// </summary>
public partial class ProjectDeploymentsDto
{
    public ProjectDeploymentDto[] Deployments { get; set; } = [];

    /// <summary>Older deployments are left, which the next page, skipping these, brings.</summary>
    public bool HasOlder { get; set; }
}

/// <summary>
/// One deployment: when it went out, the build and the template it brought, and what the app's
/// <c>/bitfabric/v1/settings</c> said right after it, with every value that differs from the settings bit Fabric held
/// before it.
/// </summary>
public partial class ProjectDeploymentDto
{
    public Guid Id { get; set; }

    /// <summary>When the first instance that runs it started, as the app's report says.</summary>
    public DateTimeOffset At { get; set; }

    /// <summary>The build, from the app's report: its version, with the commit after a '+'.</summary>
    public string? ApplicationVersion { get; set; }

    /// <summary>The bit platform template version the app named once it was out; null when it named none.</summary>
    public string? TemplateVersion { get; set; }

    /// <summary>The template version of the deployment before it, to tell an upgrade; null when there is none or it named none.</summary>
    public string? PreviousTemplateVersion { get; set; }

    /// <summary>
    /// Every value of the settings read right after it, a path for each (See ProjectSettingsJson); empty when bit Fabric
    /// has none, as for a deployment it saw before it read an app's settings, or one whose settings it couldn't read.
    /// </summary>
    public ProjectSettingValueDto[] Settings { get; set; } = [];

    /// <summary>Whether bit Fabric held settings from before it, which <see cref="Changes"/> compares them with.</summary>
    public bool HasSettingsBefore { get; set; }

    /// <summary>The values it changed: each one that differs from the settings bit Fabric held before it.</summary>
    public ProjectSettingChangeDto[] Changes { get; set; } = [];
}

/// <summary>One value of an app's settings, such as <c>caching.outputCachingEnabled</c> and <c>true</c>.</summary>
public partial class ProjectSettingValueDto
{
    /// <summary>Where it is in the settings, by the names the app sends: <c>rendering.blazorMode</c>, <c>template.options.signalR</c>.</summary>
    public string? Path { get; set; }

    /// <summary>The value as JSON: <c>true</c>, <c>"BlazorServer"</c>, <c>["en-US","fa-IR"]</c> or <c>null</c>.</summary>
    public string? Value { get; set; }
}

/// <summary>A value a deployment changed.</summary>
public partial class ProjectSettingChangeDto
{
    /// <inheritdoc cref="ProjectSettingValueDto.Path"/>
    public string? Path { get; set; }

    /// <summary>The value before it, as JSON; null when the settings before didn't have it.</summary>
    public string? Before { get; set; }

    /// <summary>The value after it, as JSON; null when the settings after don't have it.</summary>
    public string? After { get; set; }
}
