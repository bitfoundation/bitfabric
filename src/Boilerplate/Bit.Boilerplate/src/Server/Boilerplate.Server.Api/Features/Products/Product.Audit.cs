namespace Boilerplate.Server.Api.Features.Products;

public partial class Product : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.Product;

    string? IAuditable.AuditTitle => Name;

    /// <summary>Its pictures before and after, which are rows of their own (See ProductController.SetImages).</summary>
    [NotMapped]
    public AuditChangeDto? ImagesChange { get; set; }

    IEnumerable<AuditChangeDto> IAuditable.AuditMoreChanges => ImagesChange is null ? [] : [ImagesChange];
}
