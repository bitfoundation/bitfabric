namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The sample tenants' logos, served at the attachment address the app asks for: the one in the Workbench's wwwroot, or the
/// one uploaded since the Workbench started. An upload is the Workbench's, not the view's, as a profile image's is.
/// </summary>
public static class WorkbenchTenantLogos
{
    /// <summary>The sample tenant that comes with a logo, in <see cref="SampleFile"/>.</summary>
    public static readonly Guid BrandedTenantId = new(2, 0, 0, new byte[8]);

    public const string SampleFile = "images/tenants/summit.svg";

    /// <summary>The upload of each tenant that changed its logo, or null for one that removed it.</summary>
    private static readonly ConcurrentDictionary<Guid, (Guid Id, byte[] Content, string ContentType)?> changed = [];

    public static Guid? IdOf(Guid tenantId) => changed.TryGetValue(tenantId, out var logo) ? logo?.Id : tenantId == BrandedTenantId ? BrandedTenantId : null;

    public static void Keep(Guid tenantId, byte[] content, string contentType) => changed[tenantId] = (Guid.NewGuid(), content, contentType);

    public static void Remove(Guid tenantId) => changed[tenantId] = null;

    public static (byte[] Content, string ContentType)? Find(Guid logoId)
        => changed.Values.FirstOrDefault(logo => logo?.Id == logoId) is { } logo ? (logo.Content, logo.ContentType) : null;
}
