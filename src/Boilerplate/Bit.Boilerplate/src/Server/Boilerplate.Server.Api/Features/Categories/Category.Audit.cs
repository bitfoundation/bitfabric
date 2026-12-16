namespace Boilerplate.Server.Api.Features.Categories;

public partial class Category : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.Category;

    string? IAuditable.AuditTitle => Name;
}
