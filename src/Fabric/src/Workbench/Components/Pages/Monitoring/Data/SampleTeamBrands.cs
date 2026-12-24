using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>The brands a sample status page's team can have (See StatusPageHost.BrandSwitch): its color, and a logo drawn in it.</summary>
public static class SampleTeamBrands
{
    private static readonly Dictionary<string, TenantProfileDto> brands = new()
    {
        ["teal"] = Brand("6f1d1f0e-3c1b-4c53-9d7e-0f766e000001", "#0f766e"),
        ["orange"] = Brand("6f1d1f0e-3c1b-4c53-9d7e-c2410c000002", "#c2410c"),
        ["yellow"] = Brand("6f1d1f0e-3c1b-4c53-9d7e-facc15000003", "#facc15")
    };

    /// <summary>Null for a team that set none, whose page keeps the app's own look.</summary>
    public static TenantProfileDto? Find(string? key) => key is null ? null : brands.GetValueOrDefault(key);

    public static string? LogoOf(Guid logoId) => brands.Values.FirstOrDefault(brand => brand.LogoId == logoId) is { } brand
        ? $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 96 40"><circle cx="20" cy="20" r="16" fill="{brand.AccentColor}"/><path d="M44 8h44v8H44zM44 24h28v8H44z" fill="{brand.AccentColor}"/></svg>"""
        : null;

    private static TenantProfileDto Brand(string id, string color) => new() { Id = Guid.Parse(id), LogoId = Guid.Parse(id), AccentColor = color, WebsiteUrl = "https://yourapp.com" };
}
