using Bit.Fabric.Shared.Features.Attachments;

namespace Bit.Fabric.Shared.Features.Tenants.Dtos;

/// <summary>
/// What the app shows of a team: to its members, the settings the clients read that a team may have its own value of (See
/// <see cref="ITenantController.GetProfile"/>), and to the visitors of its status pages its brand, which the app's layout
/// wears there (See <c>IPublicStatusController.GetProfile</c>). Anyone reads the second, so the brand is nothing private.
/// </summary>
public partial class TenantProfileDto
{
    public Guid Id { get; set; }

    /// <summary>The team's logo (<c>TeamLogo</c> attachment); null for none.</summary>
    public Guid? LogoId { get; set; }

    /// <summary>The team's brand color, such as <c>#0065ef</c>, the app's primary one wherever the profile brings it.</summary>
    public string? AccentColor { get; set; }

    /// <summary>The team's own website, which its logo leads to.</summary>
    public string? WebsiteUrl { get; set; }

    /// <summary>The whole app's switches, narrowed by the team's own. All off for a status page, which has none of these features.</summary>
    public FeatureSwitches FeatureSwitches { get; set; } = new();

    public string? GetLogoUrl(Uri absoluteServerAddress)
        => LogoId is { } id ? new Uri(absoluteServerAddress, $"api/v1/Attachment/GetAttachment/{id}/{AttachmentKind.TeamLogo}").ToString() : null;
}
