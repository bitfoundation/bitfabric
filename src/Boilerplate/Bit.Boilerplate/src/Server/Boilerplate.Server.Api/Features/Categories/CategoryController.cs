//+:cnd:noEmit
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Server.Api.Features.Products;

namespace Boilerplate.Server.Api.Features.Categories;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"),
    //#if (multitenant == true)
    Authorize(Policy = AuthPolicies.TENANT_SELECTED),
    //#endif
    Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
    Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_View)]
public partial class CategoryController : AppControllerBase, ICategoryController
{
    //#if (signalR == true)
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    //#endif

    [HttpGet, EnableQuery]
    public IQueryable<CategoryDto> Get()
    {
        return DbContext.Categories
            .Project();
    }

    [HttpGet]
    public async Task<PagedResponse<CategoryDto>> GetCategories(ODataQueryOptions<CategoryDto> odataQuery, CancellationToken cancellationToken)
    {
        return await Get().ToPagedResponse(odataQuery, cancellationToken);
    }

    [HttpGet("{id}")]
    public async Task<CategoryDto> Get(Guid id, CancellationToken cancellationToken)
    {
        var dto = await Get().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (dto is null)
            throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);

        return dto;
    }

    [HttpPost]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task<CategoryDto> Create(CategoryDto dto, CancellationToken cancellationToken)
    {
        var entityToAdd = dto.Map();

        await DbContext.Categories.AddAsync(entityToAdd, cancellationToken);

        await Validate(entityToAdd, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await PublishDashboardDataChanged(cancellationToken);
        //#endif

        return entityToAdd.Map();
    }

    [HttpPut]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task<CategoryDto> Update(CategoryDto dto, CancellationToken cancellationToken)
    {
        var entityToUpdate = await DbContext.Categories.FindAsync([dto.Id], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);

        dto.Patch(entityToUpdate);

        await Validate(entityToUpdate, cancellationToken);

        // A product's page shows the name of its category, and nothing else of it.
        int[] renamedProducts = DbContext.Entry(entityToUpdate).Property(c => c.Name).IsModified
            ? await DbContext.Products.Where(p => p.CategoryId == entityToUpdate.Id).Select(p => p.ShortId).ToArrayAsync(cancellationToken)
            : [];

        await DbContext.PurgeProductCacheOnceSaved(renamedProducts, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await PublishDashboardDataChanged(cancellationToken);
        //#endif

        return await Get(entityToUpdate.Id, cancellationToken);
    }

    [HttpDelete("{id}/{version}")]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task Delete(Guid id, long version, CancellationToken cancellationToken)
    {
        if (await DbContext.Products.AnyAsync(p => p.CategoryId == id, cancellationToken))
        {
            throw new BadRequestException(Localizer[nameof(AppStrings.CategoryNotEmpty)]);
        }

        var entityToDelete = await DbContext.Categories.FindAsync([id], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);

        entityToDelete.Version = version;

        DbContext.Remove(entityToDelete);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await PublishDashboardDataChanged(cancellationToken);
        //#endif
    }

    //#if (signalR == true)
    private async Task PublishDashboardDataChanged(CancellationToken cancellationToken)
    {
        // Check out AppHub's comments for more info.
        // In order to exclude current user session, gets its signalR connection id from database and use GroupExcept instead.
        //#if (multitenant == true)
        // Only this tenant: "AuthenticatedClients" spans every tenant.
        await appHubContext.Clients.Group(AppHub.TenantGroupName(TenantProvider.GetCurrentTenantId())).Publish(SharedAppMessages.DASHBOARD_DATA_CHANGED, null, cancellationToken);
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        await appHubContext.Clients.Group("AuthenticatedClients").Publish(SharedAppMessages.DASHBOARD_DATA_CHANGED, null, cancellationToken);
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    }
    //#endif

    private async Task Validate(Category category, CancellationToken cancellationToken)
    {
        var entry = DbContext.Entry(category);
        // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
        // The `p.Id != category.Id` term matters on a case or accent insensitive collation: IsModified compares
        // ordinally, so renaming "Decor" to "decor" reaches this query, and without it the row matches itself.
        if ((entry.State is EntityState.Added || entry.Property(c => c.Name).IsModified)
            && await DbContext.Categories.AnyAsync(p => p.Id != category.Id && p.Name == category.Name, cancellationToken))
            throw new ResourceValidationException((nameof(CategoryDto.Name), [Localizer[nameof(AppStrings.DuplicateCategoryName), category.Name!]]));
    }
}

