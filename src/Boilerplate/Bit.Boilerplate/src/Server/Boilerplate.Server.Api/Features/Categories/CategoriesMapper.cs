//+:cnd:noEmit
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Server.Api.Features.Categories;

/// <summary>
/// More info at src/Server/Boilerplate.Server.Api/Features/Mappers.md
/// </summary>
[Mapper]
public static partial class CategoriesMapper
{
    public static partial IQueryable<CategoryDto> Project(this IQueryable<Category> query);

    [MapProperty(nameof(@Category.Products.Count), nameof(@CategoryDto.ProductsCount))]
    [MapperIgnoreTarget(nameof(CategoryDto.CoverImageId))] // Only the store shows it (See ProductViewController.GetCategories).
    public static partial CategoryDto Map(this Category source);
    //#if(module == "Admin")
    public static partial Category Map(this CategoryDto source);
    public static partial void Patch(this CategoryDto source, Category destination);
    //#endif
}
