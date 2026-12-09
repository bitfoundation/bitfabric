namespace Bit.Fabric.Server.Api.Features.Licensing.Models;

/// <summary>
/// The number of projects a global admin gave an account a free license for, in place of LicensingOptions.FreeLicenses
/// (bitfabric-internal/specs/product.md, Some accounts get more free licenses).
/// </summary>
public partial class FreeLicenseGrant
{
    public Guid UserId { get; set; }

    public User? User { get; set; }

    public int Licenses { get; set; }

    public DateTimeOffset GrantedOn { get; set; }

    public long Version { get; set; }
}
