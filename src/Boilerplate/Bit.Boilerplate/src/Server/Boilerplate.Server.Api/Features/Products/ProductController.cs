//+:cnd:noEmit
using Ganss.Xss;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Server.Api.Features.Attachments;

namespace Boilerplate.Server.Api.Features.Products;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
[Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
    //#if (multitenant == true)
    Authorize(Policy = AuthPolicies.TENANT_SELECTED),
    //#endif
    Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_View)]
public partial class ProductController : AppControllerBase, IProductController
{
    [AutoInject] private HtmlSanitizer htmlSanitizer = default!;

    //#if (signalR == true)
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    //#endif
    //#if (database == "PostgreSQL" || database == "SqlServer")
    [AutoInject] private ProductEmbeddingService productEmbeddingService = default!;
    //#endif
    [AutoInject] private ResponseCacheService responseCacheService = default!;

    [HttpGet, EnableQuery]
    public IQueryable<ProductDto> Get()
    {
        return DbContext.Products
            .Project();
    }

    [HttpGet]
    public async Task<PagedResponse<ProductDto>> GetProducts(ODataQueryOptions<ProductDto> odataQuery, CancellationToken cancellationToken)
    {
        return await Get().ToPagedResponse(odataQuery, cancellationToken);
    }

    //#if (database == "PostgreSQL" || database == "SqlServer")
    /// <summary>
    /// Finds the products whose name or number <paramref name="searchQuery"/> is, then the ones closest to it in meaning. <c>$orderby</c> is ignored,
    /// as ordering would disrupt the embedding service's relevance order.
    /// </summary>
    //#endif
    [HttpGet("{searchQuery}")]
    public async Task<PagedResponse<ProductDto>> SearchProducts(string searchQuery, ODataQueryOptions<ProductDto> odataQuery, CancellationToken cancellationToken)
    {
        //#if (database == "PostgreSQL" || database == "SqlServer")
        return await (await productEmbeddingService.SearchProducts(searchQuery, cancellationToken, clearlyCloserOnly: true)).Project()
            .ToPagedResponse(odataQuery, cancellationToken, ignoreQueryOptions: AllowedQueryOptions.OrderBy /* Ordering can disrupt the results of the embedding service. */);
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        return await DbContext.Products
            .Where(p => p.SearchText.Contains(searchQuery.ToSearchText()))
            .Project()
            .ToPagedResponse(odataQuery, cancellationToken);
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    }

    [HttpGet("{id}")]
    public async Task<ProductDto> Get(Guid id, CancellationToken cancellationToken)
    {
        var dto = await Get().FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductCouldNotBeFound)]);

        dto.PendingReviewsCount = await DbContext.ProductReviews.CountAsync(review => review.ProductId == id && review.Status == ProductReviewStatus.Pending, cancellationToken);

        return dto;
    }

    [HttpPost]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task<ProductDto> Create(ProductDto dto, CancellationToken cancellationToken)
    {
        dto.DescriptionHTML = htmlSanitizer.Sanitize(dto.DescriptionHTML ?? string.Empty);

        var entityToAdd = dto.Map();

        entityToAdd.CreatedOn = TimeProvider.GetUtcNow();

        //#if (database != "PostgreSQL" && database != "SqlServer")
        // Without a database sequence, the ShortId follows the highest one, and the unique index refuses a second product that read the same.
        entityToAdd.ShortId = (await DbContext.Products.IgnoreQueryFilters().MaxAsync(p => (int?)p.ShortId, cancellationToken) ?? 0) + 1;
        //#endif

        await DbContext.Products.AddAsync(entityToAdd, cancellationToken);

        await Validate(entityToAdd, cancellationToken);

        await SetImages(entityToAdd, dto.Images, cancellationToken);

        //#if (database == "PostgreSQL" || database == "SqlServer")
        //#if (IsInsideProjectTemplate == true)
        if (DbContext.Database.ProviderName!.EndsWith("PostgreSQL", StringComparison.InvariantCulture) ||
            DbContext.Database.ProviderName!.EndsWith("SqlServer", StringComparison.InvariantCulture))
        {
            //#endif
            await productEmbeddingService.Embed(entityToAdd, cancellationToken);
            //#if (IsInsideProjectTemplate == true)
        }
        //#endif
        //#endif

        await DbContext.PurgeProductCacheOnceSaved([], cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await PublishDashboardDataChanged(cancellationToken);
        //#endif

        return await Get(entityToAdd.Id, cancellationToken);
    }

    [HttpPut]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task<ProductDto> Update(ProductDto dto, CancellationToken cancellationToken)
    {
        dto.DescriptionHTML = htmlSanitizer.Sanitize(dto.DescriptionHTML ?? string.Empty);

        var entityToUpdate = await DbContext.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == dto.Id, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductCouldNotBeFound)]);

        dto.Patch(entityToUpdate);

        await Validate(entityToUpdate, cancellationToken);

        await SetImages(entityToUpdate, dto.Images, cancellationToken);

        // Pictures are rows of their own: without a change on the product's row, a form opened before them would still save over them.
        DbContext.Entry(entityToUpdate).Property(p => p.CreatedOn).IsModified = true;

        //#if (database == "PostgreSQL" || database == "SqlServer")
        //#if (IsInsideProjectTemplate == true)
        if (DbContext.Database.ProviderName!.EndsWith("PostgreSQL", StringComparison.InvariantCulture) ||
            DbContext.Database.ProviderName!.EndsWith("SqlServer", StringComparison.InvariantCulture))
        {
            //#endif
            await productEmbeddingService.Embed(entityToUpdate, cancellationToken);
            //#if (IsInsideProjectTemplate == true)
        }
        //#endif
        //#endif

        await DbContext.PurgeProductCacheOnceSaved([entityToUpdate.ShortId], cancellationToken);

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
        var entityToDelete = await DbContext.Products.FindAsync([id], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductCouldNotBeFound)]);

        entityToDelete.Version = version;

        DbContext.Remove(entityToDelete);

        await DbContext.PurgeProductCacheOnceSaved([entityToDelete.ShortId], cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await PublishDashboardDataChanged(cancellationToken);
        //#endif
    }

    [HttpGet("{productId}")]
    public async Task<PagedResponse<ProductReviewDto>> GetReviews(Guid productId, ODataQueryOptions<ProductReviewDto> odataQuery, CancellationToken cancellationToken)
    {
        return await DbContext.ProductReviews
            .Where(review => review.ProductId == productId)
            .Project()
            .ToPagedResponse(odataQuery, cancellationToken);
    }

    [HttpPut("{reviewId}/{status}")]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task SetReviewStatus(Guid reviewId, ProductReviewStatus status, CancellationToken cancellationToken)
    {
        var review = await DbContext.ProductReviews.Include(r => r.Product).FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductReviewCouldNotBeFound)]);

        if (review.Status == status)
            return;

        DbContext.Audit(AuditAction.Updated, AuditItemType.Product, review.ProductId.ToString(), review.Product!.Name,
                        changes: [new("ReviewStatus", review.Status.ToString(), status.ToString()), new("Review", null, review.Text)]);

        review.Status = status;

        await DbContext.PurgeProductCacheOnceSaved([review.Product.ShortId], cancellationToken, isRating: true);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await PublishDashboardDataChanged(cancellationToken);
        //#endif
    }

    /// <summary>Purges what shows the product now, rather than at the next run of <see cref="CachePurgeJobRunner"/>.</summary>
    [HttpPost("{id}")]
    [Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_Manage)]
    public async Task InvalidateCache(Guid id, CancellationToken cancellationToken)
    {
        var shortId = await DbContext.Products.Where(p => p.Id == id).Select(p => (int?)p.ShortId).FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductCouldNotBeFound)]);

        await responseCacheService.PurgeCacheTags(ProductCache.CreateTags([shortId]));
    }

    /// <summary>
    /// Gives the product the form's pictures, in the form's order. The file of one it no longer has goes with
    /// <see cref="AttachmentsRetentionJobRunner"/>, as does one no product took.
    /// </summary>
    private async Task SetImages(Product product, List<ProductImageDto> images, CancellationToken cancellationToken)
    {
        var before = Describe(product.Images);

        product.Images.RemoveAll(image => images.All(dto => dto.Id != image.Id));

        foreach (var (order, dto) in images.DistinctBy(dto => dto.Id).Index())
        {
            var image = product.Images.Find(image => image.Id == dto.Id);

            if (image is null)
            {
                if (await DbContext.Attachments.AnyAsync(att => att.Id == dto.Id && att.Kind == AttachmentKind.ProductImageMedium, cancellationToken) is false
                    || await DbContext.ProductImages.IgnoreQueryFilters().AnyAsync(other => other.Id == dto.Id, cancellationToken))
                    throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ImageCouldNotBeFound)]);

                product.Images.Add(image = new() { Id = dto.Id });
            }

            image.Order = order;
            image.AltText = dto.AltText;
        }

        var after = Describe(product.Images);

        product.ImagesChange = before == after ? null : new("Images", before, after);

        static string? Describe(List<ProductImage> images) => images.Count is 0 ? null : string.Join('\n', images.OrderBy(image => image.Order).Select(image => image.AltText ?? image.Id.ToString()));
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

    private async Task Validate(Product product, CancellationToken cancellationToken)
    {
        var entry = DbContext.Entry(product);
        // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
        // The `p.Id != product.Id` term matters on a case or accent insensitive collation: IsModified compares
        // ordinally, so renaming "Wool throw" to "Wool Throw" reaches this query, and without it the row matches itself.
        if ((entry.State is EntityState.Added || entry.Property(c => c.Name).IsModified)
            && await DbContext.Products.AnyAsync(p => p.Id != product.Id && p.Name == product.Name, cancellationToken))
            throw new ResourceValidationException((nameof(ProductDto.Name), [Localizer[nameof(AppStrings.DuplicateProductName)]]));
    }
}

