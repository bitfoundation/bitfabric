namespace Boilerplate.Server.Api.Features.Products;

public partial class Product : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.Product;

    string? IAuditable.AuditTitle => Name;
}
