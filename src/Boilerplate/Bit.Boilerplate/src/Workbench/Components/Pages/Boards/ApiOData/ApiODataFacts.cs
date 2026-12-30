//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ApiOData;

/// <summary>
/// The list the query builder (<see cref="ApiODataVisuals.Query"/>) asks for: its address, and each query option it can add
/// with the SQL that option becomes, roughly.
/// </summary>
public sealed record ApiODataQueryFacts(string Path, string Filter, string FilterSql, string OrderBy, string OrderBySql,
    string Select, string SelectSql, string AllColumnsSql, string FromSql, string RowsName);

/// <summary>
/// What the API Controllers and OData board shows, read from the code it points at. A project with the Admin module sees its
/// categories and products, the guide's own example; any other project sees the same ideas on Identity's user management,
/// which every project has, and on tenants where it is multi-tenant. The excerpts are the project's code, trimmed to the
/// lines a block is about.
/// </summary>
public static class ApiODataFacts
{
    public const string AppControllerBaseFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Controllers/AppControllerBase.cs";
    public const string ServicesFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string MiddlewaresFile = "src/Server/Boilerplate.Server.Api/Program.Middlewares.cs";
    public const string ODataQueryFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/ODataQuery.cs";
    public const string PagedResponseFile = "src/Shared/Infrastructure/Dtos/PagedResponse.cs";
    public const string QueryableExtensionsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/IQueryableExtensions.cs";
    public const string UserControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string UserManagementControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserManagementController.cs";
    public const string IUserManagementControllerFile = "src/Shared/Features/Identity/IUserManagementController.cs";
    public const string IStatisticsControllerFile = "src/Shared/Features/Statistics/IStatisticsController.cs";
    public const string IMinimalApiSampleControllerFile = "src/Shared/Features/MinimalApiSample/IMinimalApiSampleController.cs";
    public const string FeaturesReadmeFile = "src/Shared/Features/Readme.md";
    public const string ProxyAttributesFile = "src/Shared/Infrastructure/Attributes/HttpClientProxySourceGeneratorAttributes.cs";
    public const string AuthPoliciesFile = "src/Shared/Infrastructure/Services/AuthPolicies.cs";
    public const string RoleManagementControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/RoleManagementController.cs";
    public const string TenantManagementControllerFile = "src/Server/Boilerplate.Server.Api/Features/Tenants/TenantManagementController.cs";
    public const string ManageAllTenantsPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Tenants/ManageAllTenantsPage.razor.cs";
    public const string UsersPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Management/UsersPage.razor.cs";
    public const string UserDtoExtensionsFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/UserDtoExtensions.cs";

    //#if (multitenant == true)
    private const string TenantProviderLine = "\n\n    [AutoInject] protected TenantProvider TenantProvider = default!;";
    private const string TenantSelectedLine = "\n    Authorize(Policy = AuthPolicies.TENANT_SELECTED),";
    private static readonly int[] TenantProviderHighlight = [11];
    private const int TenantSelectedLines = 1;
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    private const string TenantProviderLine = "";
    private const string TenantSelectedLine = "";
    private static readonly int[] TenantProviderHighlight = [];
    private const int TenantSelectedLines = 0;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt ControllerBase = new(AppControllerBaseFile, $$"""
        public partial class AppControllerBase : ControllerBase
        {
            [AutoInject] protected ServerApiSettings AppSettings = default!;

            [AutoInject] protected AppDbContext DbContext = default!;

            [AutoInject] protected IStringLocalizer<AppStrings> Localizer = default!;

            [AutoInject] protected TimeProvider TimeProvider = default!;{{TenantProviderLine}}
        }
        """, [3, 5, 7, 9, .. TenantProviderHighlight]);

    public static readonly GuideExcerpt EnableQueryFeatures = new(ServicesFile, """
        services
            .AddControllers(...)
            // ...
            .AddOData(options => options.EnableQueryFeatures(maxTopValue: 100))
        """, [4]);

    public static readonly GuideExcerpt ApiVersioning = new(ServicesFile, """
        services.AddApiVersioning(options =>
        {
            // ...
            options.ApiVersionReader = new UrlSegmentApiVersionReader();
            // ...
            options.DefaultApiVersion = new ApiVersion(1);
        })
        """, [4, 6]);

    public static readonly GuideExcerpt RequireAuthorization = new(MiddlewaresFile, """
        app.MapControllers()
           .RequireAuthorization()
           .CacheOutput("AppResponseCachePolicy");
        """, [2]);

    public static readonly GuideExcerpt UserSessions = new(UserControllerFile, """
        [ApiVersion(1)]
        [ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
        public partial class UserController : AppControllerBase, IUserController
        {
            // ...
            [HttpGet, EnableQuery]
            public IQueryable<UserSessionDto> GetUserSessions()
            {
                var userId = User.GetUserId();

                return DbContext.UserSessions
                    .Where(us => us.UserId == userId)
                    .Project()
                    .OrderByDescending(us => us.RenewedOn);
            }
        }
        """, [9, 12]);

    public static readonly GuideExcerpt ODataQuery = new(ODataQueryFile, """
        public partial class ODataQuery
        {
            public int? Top { get; set; }
            public int? Skip { get; set; }
            public string? Filter { get; set; }

            public string AndFilter
            {
                set
                {
                    if (string.IsNullOrWhiteSpace(value)) return;

                    Filter = string.IsNullOrWhiteSpace(Filter) ? value : $"({Filter}) and ({value})";
                }
            }

            // OrFilter: the same, with or

            public string? OrderBy { get; set; }
            public string? Select { get; set; }
            public string? Expand { get; set; }
            public string? Search { get; set; }

            public override string? ToString() { ... } // "$top=10&$skip=0&$filter=...", each value escaped once

            public static implicit operator string?(ODataQuery query) => query.ToString();
        }
        """, [7, 13, 17, 24]);

    public static readonly GuideExcerpt PagedResponse = new(PagedResponseFile, """
        public partial class PagedResponse<T>
        {
            public T[] Items { get; set; } = [];

            public long TotalCount { get; set; }

            [JsonConstructor]
            public PagedResponse(T[] items, long totalCount)
            {
                Items = items;
                TotalCount = totalCount;
            }
        }
        """, [3, 5]);

    public static readonly GuideExcerpt ToPagedResponse = new(QueryableExtensionsFile, """
        public async Task<PagedResponse<T>> ToPagedResponse(ODataQueryOptions<T> odataQuery,
            CancellationToken cancellationToken,
            AllowedQueryOptions ignoreQueryOptions = AllowedQueryOptions.None)
        {
            try
            {
                odataQuery.Validate(new ODataValidationSettings());
            }
            catch (ODataException exp)
            {
                throw new BadRequestException(exp.Message, exp);
            }

            var query = (IQueryable<T>)odataQuery.ApplyTo(source, ignoreQueryOptions | AllowedQueryOptions.Top | AllowedQueryOptions.Skip);

            var totalCount = await query.LongCountAsync(cancellationToken);

            query = query.SkipIf(odataQuery.Skip is not null, odataQuery.Skip?.Value)
                         .TakeIf(odataQuery.Top is not null, odataQuery.Top?.Value);

            return new PagedResponse<T>(await query.ToArrayAsync(cancellationToken), totalCount);
        }
        """, [7, 14, 16, 18, 19, 21]);

    public static readonly GuideExcerpt ExternalApi = new(IStatisticsControllerFile, """
        [Route("api/v1/[controller]/[action]/")]
        public interface IStatisticsController : IAppController
        {
            [HttpGet("{packageId}")]
            Task<NugetStatsDto> GetNugetStats(string packageId, CancellationToken cancellationToken);

            [HttpGet, Route("https://api.github.com/repos/bitfoundation/{repository}"), ExternalApi]
            Task<GitHubStats> GetGitHubStats(string repository, CancellationToken cancellationToken) => default!;
        }
        """, [7, 8]);

    public static readonly GuideExcerpt MinimalApi = new(IMinimalApiSampleControllerFile, """
        public interface IMinimalApiSampleController : IAppController
        {
            [HttpGet("api/minimal-api-sample/{routeParameter}{?queryStringParameter}")]
            Task<JsonElement> MinimalApiSample(string routeParameter, string? queryStringParameter, CancellationToken cancellationToken);
        }
        """, [3]);

    //#if (multitenant == true)
    public static readonly GuideExcerpt TenantQueryFilter = new("src/Server/Boilerplate.Server.Api/Infrastructure/Data/AppDbContext.cs", """
        // Referencing CurrentTenantId (an AppDbContext's instance property) makes EF Core evaluate the filter per context instance.
        modelBuilder.Entity<TEntity>().HasQueryFilter("Tenant", x => x.TenantId == CurrentTenantId);
        """, [2]);
    //#endif

    //#if (module == "Admin")
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoryController.cs";
    public const string ProductControllerFile = "src/Server/Boilerplate.Server.Api/Features/Products/ProductController.cs";
    public const string InterfaceFile = "src/Shared/Features/Categories/ICategoryController.cs";
    public const string ClientPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Products/ProductsPage.razor.cs";
    public const string ListName = "categories";

    public static readonly GuideExcerpt Header = new(ProductControllerFile, """
        [ApiVersion(1)]
        [ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
        // [Authorize(...)]: stop 7
        public partial class ProductController : AppControllerBase, IProductController
        {
            [AutoInject] private IStore blobStorage = default!;
            [AutoInject] private HtmlSanitizer htmlSanitizer = default!;
            // ...
        }
        """, [1, 2, 4, 6, 7]);

    public static readonly GuideExcerpt ThreeWays = new("Three ways to get the same dependencies", """
        // A constructor: a field, a parameter, and the base class's own dependencies passed on by hand
        public class ProductController : AppControllerBase
        {
            private readonly HtmlSanitizer htmlSanitizer;

            public ProductController(ServerApiSettings appSettings, AppDbContext dbContext,
                IStringLocalizer<AppStrings> localizer, TimeProvider timeProvider,
                HtmlSanitizer htmlSanitizer)
                : base(appSettings, dbContext, localizer, timeProvider)
            {
                this.htmlSanitizer = htmlSanitizer;
            }
        }

        // A primary constructor: shorter, but the base class's dependencies are still yours
        public class ProductController(ServerApiSettings appSettings, AppDbContext dbContext,
            IStringLocalizer<AppStrings> localizer, TimeProvider timeProvider,
            HtmlSanitizer htmlSanitizer)
            : AppControllerBase(appSettings, dbContext, localizer, timeProvider)
        {
        }

        // [AutoInject]: one line for what this controller adds
        public partial class ProductController : AppControllerBase
        {
            [AutoInject] private HtmlSanitizer htmlSanitizer = default!;
        }
        """, [24, 26]);

    public static readonly GuideExcerpt Get = new(ControllerFile, """
        [HttpGet, EnableQuery]
        public IQueryable<CategoryDto> Get()
        {
            return DbContext.Categories
                .Project();
        }
        """, [1, 2, 5]);

    public static readonly GuideExcerpt Sql = new("GET /api/v1/Product/Get?$top=10&$skip=20&$orderby=Price desc&$filter=Price gt 50, as SQL, roughly", """
        SELECT p.Id, p.Name, p.Price, ..., c.Name AS CategoryName
        FROM Products AS p
        LEFT JOIN Categories AS c ON p.CategoryId = c.Id
        WHERE p.Price > 50
        ORDER BY p.Price DESC
        LIMIT 10 OFFSET 20
        """, [4, 5, 6]);

    public static readonly GuideExcerpt Paged = new(ControllerFile, """
        [HttpGet]
        public async Task<PagedResponse<CategoryDto>> GetCategories(ODataQueryOptions<CategoryDto> odataQuery, CancellationToken cancellationToken)
        {
            return await Get().ToPagedResponse(odataQuery, cancellationToken);
        }
        """, [2, 4]);

    //#if (database == "PostgreSQL" || database == "SqlServer")
    public const string PagedNote = "`ProductController.SearchProducts` pages the same way over the products closest in meaning to the search, and also ignores `$orderby`, which would undo the embedding search's relevance order. The semantic search board (`/boards/semantic-search`) has the search itself.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string PagedNote = "`ProductController.SearchProducts` pages the same way over the products whose name contains the search.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt Interface = new(InterfaceFile, """
        [Route("api/v1/[controller]/[action]/")]
        [AuthorizedApi]
        public interface ICategoryController : IAppController
        {
            [HttpGet("{id}")]
            Task<CategoryDto> Get(Guid id, CancellationToken cancellationToken);

            [HttpGet]
            Task<PagedResponse<CategoryDto>> GetCategories(CancellationToken cancellationToken) => default!;

            [HttpGet]
            Task<List<CategoryDto>> Get(CancellationToken cancellationToken) => default!;

            [HttpPost]
            Task<CategoryDto> Create(CategoryDto dto, CancellationToken cancellationToken);

            [HttpPut]
            Task<CategoryDto> Update(CategoryDto dto, CancellationToken cancellationToken);

            [HttpDelete("{id}/{version}")]
            Task Delete(Guid id, long version, CancellationToken cancellationToken);
        }
        """, [1, 2, 3, 9, 12]);

    public static readonly GuideExcerpt Implementation = new(ControllerFile, """
        public partial class CategoryController : AppControllerBase, ICategoryController
        {
            [HttpGet, EnableQuery]
            public IQueryable<CategoryDto> Get() { ... }

            [HttpGet]
            public async Task<PagedResponse<CategoryDto>> GetCategories(ODataQueryOptions<CategoryDto> odataQuery, CancellationToken cancellationToken) { ... }
            // ...
        }
        """, [1, 4, 7]);

    public const string InterfaceNote = "Both `Get()`, which returns an `IQueryable` without a `CancellationToken`, and `GetCategories`, which takes `ODataQueryOptions`, differ from what the client calls, so the interface gives them `=> default!`.";

    public static readonly GuideExcerpt ClientLoad = new(ClientPageFile, """
        [AutoInject] IProductController productController = default!;

        private async Task<BitDataGridReadResult<ProductDto>> LoadProducts(BitDataGridReadRequest req)
        {
            var query = new ODataQuery
            {
                Top = req.Take, // null when exporting (CSV/Excel) so the server returns every matching row.
                Skip = req.Skip,
                OrderBy = req.Sorts.Count > 0
                    ? string.Join(", ", req.Sorts.Select(s => $"{s.ColumnId} {(s.Direction == BitDataGridSortDirection.Ascending ? "asc" : "desc")}"))
                    : $"{nameof(ProductDto.Name)} asc"
            };

            var filter = string.Join(" and ", req.Filters
                .Where(f => string.IsNullOrWhiteSpace(f.Value?.ToString()) is false)
                .Select(f => $"contains({(f.ColumnId is nameof(ProductDto.CategoryName) ? nameof(ProductDto.CategorySearchText) : nameof(ProductDto.SearchText))},'{f.Value!.ToString()!.ToSearchText().Replace("'", "''")}')"));
            if (string.IsNullOrWhiteSpace(filter) is false)
            {
                query.Filter = filter;
            }

            var queriedRequest = productController.WithQuery(query.ToString());
            var data = await (string.IsNullOrWhiteSpace(req.Search)
                        ? queriedRequest.GetProducts(req.CancellationToken)
                        : queriedRequest.SearchProducts(req.Search, req.CancellationToken));

            return new BitDataGridReadResult<ProductDto>(data!.Items!, (int)data!.TotalCount);
        }
        """, [5, 16, 22, 24, 27]);

    public static readonly GuidePart[] ClientParts =
    [
        new GuideList(
            "The grid gives the page as `Take` and `Skip` and its sorts and filters by column; they become `$top`, `$skip`, `$orderby` and `$filter`.",
            "`Top` is null when the grid exports to CSV or Excel, so the server returns every matching row.",
            "The answer is a `PagedResponse`: its `Items` fill the page and its `TotalCount` tells the grid how many there are.")
    ];

    public static readonly GuideExcerpt Policies = new(ControllerFile, $$"""
        [ApiVersion(1)]
        [ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"),{{TenantSelectedLine}}
            Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
            Authorize(Policy = AppFeatures.AdminPanel.ProductCatalog_View)]
        public partial class CategoryController : AppControllerBase, ICategoryController
        """, [3 + TenantSelectedLines, 4 + TenantSelectedLines]);

    public static readonly GuideExcerpt ReadOne = new(ControllerFile, """
        [HttpGet("{id}")]
        public async Task<CategoryDto> Get(Guid id, CancellationToken cancellationToken)
        {
            var dto = await Get().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

            if (dto is null)
                throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);

            return dto;
        }
        """, [4, 7]);

    public static readonly GuideExcerpt Create = new(ControllerFile, """
        [HttpPost]
        public async Task<CategoryDto> Create(CategoryDto dto, CancellationToken cancellationToken)
        {
            var entityToAdd = dto.Map();

            await DbContext.Categories.AddAsync(entityToAdd, cancellationToken);

            await Validate(entityToAdd, cancellationToken);

            await DbContext.SaveChangesAsync(cancellationToken);

            return entityToAdd.Map();
        }

        private async Task Validate(Category category, CancellationToken cancellationToken)
        {
            var entry = DbContext.Entry(category);
            // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
            if ((entry.State is EntityState.Added || entry.Property(c => c.Name).IsModified)
                && await DbContext.Categories.AnyAsync(p => p.Id != category.Id && p.Name == category.Name, cancellationToken))
                throw new ResourceValidationException((nameof(CategoryDto.Name), [Localizer[nameof(AppStrings.DuplicateCategoryName), category.Name!]]));
        }
        """, [8, 21]);

    public static readonly GuideExcerpt Update = new(ControllerFile, """
        [HttpPut]
        public async Task<CategoryDto> Update(CategoryDto dto, CancellationToken cancellationToken)
        {
            var entityToUpdate = await DbContext.Categories.FindAsync([dto.Id], cancellationToken)
                ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);

            dto.Patch(entityToUpdate);

            await Validate(entityToUpdate, cancellationToken);

            await DbContext.SaveChangesAsync(cancellationToken);

            return await Get(entityToUpdate.Id, cancellationToken);
        }
        """, [7, 9, 13]);

    public static readonly GuideExcerpt Delete = new(ControllerFile, """
        [HttpDelete("{id}/{version}")]
        public async Task Delete(Guid id, long version, CancellationToken cancellationToken)
        {
            if (await DbContext.Products.AnyAsync(p => p.CategoryId == id, cancellationToken))
            {
                throw new BadRequestException(Localizer[nameof(AppStrings.CategoryNotEmpty)]);
            }

            if (await DbContext.Categories
                .Where(c => c.Id == id && c.Version == version)
                .ExecuteDeleteAsync(cancellationToken) == 0)
            {
                // This could be also because of Conflict, when another user has updated the entity in the meantime,
                // but it doesn't worth to check for that
                throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);
            }
        }
        """, [4, 6, 10, 15]);

    public static readonly GuideExcerpt Sanitize = new(ProductControllerFile, """
        [AutoInject] private HtmlSanitizer htmlSanitizer = default!;

        [HttpPost]
        public async Task<ProductDto> Create(ProductDto dto, CancellationToken cancellationToken)
        {
            dto.DescriptionHTML = htmlSanitizer.Sanitize(dto.DescriptionHTML ?? string.Empty);

            var entityToAdd = dto.Map();
            // ...
        }
        """, [1, 6]);

    public const string ReadOneIntro = "Reading one row reuses the list's `Get()`, so it has the same shape and the same scoping:";

    public const string SanitizeNote = "HTML a user sends is cleaned with `HtmlSanitizer` before it is stored, so it can't carry a script to whoever views it:";

    public const string WritesNote = "The category and the product controllers write this way; `Update` reads the row back through `Get(id)`, so the client gets it as a list would show it.";

    public static readonly (string Client, string Interface, string Server, string Call, string Request) Proxy =
        ("CategoriesPage", "ICategoryController", "CategoryController", ".GetCategories(cancellationToken)", "GET api/v1/Category/GetCategories?$top=10&$skip=0");

    public static readonly ApiODataQueryFacts Query = new("/api/v1/Product/Get", "Price gt 50", "WHERE p.Price > 50", "Name", "ORDER BY p.Name",
        "Name,Price", "SELECT p.Name, p.Price", "SELECT p.Id, p.Name, p.Price, ..., c.Name AS CategoryName",
        "FROM Products AS p LEFT JOIN Categories AS c ON p.CategoryId = c.Id", "products");

    public static readonly (string Request, string Means)[] Examples =
    [
        ("/api/v1/Category/Get?$top=5", "the first 5 categories"),
        ("/api/v1/Category/Get?$skip=10&$top=10", "categories 11 to 20: page 2 of 10 a page"),
        ("/api/v1/Product/Get?$filter=Price gt 100", "products that cost more than 100"),
        ("/api/v1/Product/Get?$filter=contains(tolower(Name),'phone') and Price lt 500", "\"phone\" in the name, under 500"),
        ("/api/v1/Product/Get?$orderby=Name desc", "by name, Z to A"),
        ("/api/v1/Product/Get?$orderby=CategoryName asc, Price desc", "by category, then the dearest first"),
        ("/api/v1/Product/Get?$filter=Price gt 50&$orderby=Name&$top=20&$skip=0", "the first 20 over 50, by name"),
        ("/api/v1/Product/Get?$select=Name,Price", "only those two members of each product")
    ];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ControllerFile = UserManagementControllerFile;
    public const string InterfaceFile = IUserManagementControllerFile;
    public const string ListName = "sessions";

    public static readonly GuideExcerpt Header = new(ControllerFile, """
        [ApiVersion(1)]
        [ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
        // [Authorize(...)]: stop 7
        public partial class UserManagementController : AppControllerBase, IUserManagementController
        {
            [AutoInject] private UserManager<User> userManager = default!;
            // ...
            [AutoInject] private UserErasureService userErasureService = default!;
        }
        """, [1, 2, 4, 6, 8]);

    public static readonly GuideExcerpt ThreeWays = new("Three ways to get the same dependencies", """
        // A constructor: a field, a parameter, and the base class's own dependencies passed on by hand
        public class UserManagementController : AppControllerBase
        {
            private readonly UserManager<User> userManager;

            public UserManagementController(ServerApiSettings appSettings, AppDbContext dbContext,
                IStringLocalizer<AppStrings> localizer, TimeProvider timeProvider,
                UserManager<User> userManager)
                : base(appSettings, dbContext, localizer, timeProvider)
            {
                this.userManager = userManager;
            }
        }

        // A primary constructor: shorter, but the base class's dependencies are still yours
        public class UserManagementController(ServerApiSettings appSettings, AppDbContext dbContext,
            IStringLocalizer<AppStrings> localizer, TimeProvider timeProvider,
            UserManager<User> userManager)
            : AppControllerBase(appSettings, dbContext, localizer, timeProvider)
        {
        }

        // [AutoInject]: one line for what this controller adds
        public partial class UserManagementController : AppControllerBase
        {
            [AutoInject] private UserManager<User> userManager = default!;
        }
        """, [24, 26]);

    //#if (multitenant == true)
    public static readonly GuideExcerpt Get = new(ControllerFile, """
        [HttpGet("{userId}"), EnableQuery]
        public IQueryable<UserSessionDto> GetUserSessions(Guid userId)
        {
            var query = DbContext.UserSessions.Where(us => us.UserId == userId);

            if (User.HasFeature(AppFeatures.Management.Users_Manage_Global) is false)
            {
                var tenantId = User.GetTenantId();
                query = query.Where(us => us.TenantId == tenantId &&
                                          us.User!.TenantMemberships.Any(tm => tm.TenantId == tenantId && tm.AcceptedOn != null));
            }

            return query.Project();
        }
        """, [1, 2, 13]);
    //#else
    public static readonly GuideExcerpt Get = new(ControllerFile, """
        [HttpGet("{userId}"), EnableQuery]
        public IQueryable<UserSessionDto> GetUserSessions(Guid userId)
        {
            var query = DbContext.UserSessions.Where(us => us.UserId == userId);

            return query.Project();
        }
        """, [1, 2, 6]);
    //#endif

    public static readonly GuideExcerpt Sql = new("GET /api/v1/UserManagement/GetUserSessions/{userId}?$top=10&$skip=20&$orderby=RenewedOn desc&$filter=contains(tolower(DeviceInfo),'android'), as SQL, roughly", """
        SELECT us.Id, us.IP, us.Address, us.DeviceInfo, ...
        FROM UserSessions AS us
        WHERE us.UserId = @userId AND lower(us.DeviceInfo) LIKE '%android%'
        ORDER BY COALESCE(us.RenewedOn, us.StartedOn) DESC
        LIMIT 10 OFFSET 20
        """, [3, 4, 5]);

    //#if (multitenant == true)
    public const string PagedFile = TenantManagementControllerFile;
    public const string ClientPageFile = ManageAllTenantsPageFile;

    public static readonly GuideExcerpt Paged = new(PagedFile, """
        [HttpGet, EnableQuery]
        public IQueryable<TenantDto> Get()
        {
            return DbContext.Tenants
                .Project();
        }

        [HttpGet]
        public async Task<PagedResponse<TenantDto>> GetTenants(ODataQueryOptions<TenantDto> odataQuery, CancellationToken cancellationToken)
        {
            return await Get().ToPagedResponse(odataQuery, cancellationToken);
        }
        """, [9, 11]);

    public const string PagedNote = "The all-tenants page of a global admin reads tenants this way. The users and roles pages read their lists a page at a time too, with `GetUsers`, `GetRoles`, `GetMembers` and `GetNonMembers`.";

    public static readonly GuideExcerpt ClientLoad = new(ClientPageFile, """
        var query = new ODataQuery
        {
            Top = req.Take, // null when exporting (CSV/Excel) so the server returns every matching row.
            Skip = req.Skip,
            OrderBy = req.Sorts.Count > 0
                ? string.Join(", ", req.Sorts.Select(s => $"{s.ColumnId} {(s.Direction == BitDataGridSortDirection.Ascending ? "asc" : "desc")}"))
                : $"{nameof(TenantDto.Name)} asc"
        };

        var filter = string.Join(" and ", req.Filters
            .Where(f => string.IsNullOrWhiteSpace(f.Value?.ToString()) is false)
            .Select(f => $"contains(tolower({f.ColumnId}),'{f.Value!.ToString()!.ToLower().Replace("'", "''")}')"));
        if (string.IsNullOrWhiteSpace(filter) is false)
        {
            query.Filter = filter;
        }

        var data = await tenantManagementController.WithQuery(query.ToString())
                                                   .GetTenants(req.CancellationToken);

        return new BitDataGridReadResult<TenantDto>(data!.Items!, (int)data!.TotalCount);
        """, [1, 12, 18, 21]);

    public static readonly GuidePart[] ClientParts =
    [
        new GuideList(
            "The grid gives the page as `Take` and `Skip` and its sorts and filters by column; they become `$top`, `$skip`, `$orderby` and `$filter`.",
            "`Top` is null when the grid exports to CSV or Excel, so the server returns every matching row.",
            "The answer is a `PagedResponse`: its `Items` fill the page and its `TotalCount` tells the grid how many there are.")
    ];
    //#else
    public static readonly GuideExcerpt Paged = new(ControllerFile, """
        [HttpGet]
        public async Task<PagedResponse<UserDto>> GetUsers(ODataQueryOptions<UserDto> odataQuery, CancellationToken cancellationToken)
        {
            var query = userManager.Users.AsQueryable();

            var page = await query.Project().ToPagedResponse(odataQuery, cancellationToken);

            await DbContext.SetLastSeenOn(page.Items, User, cancellationToken);

            return page;
        }
        """, [2, 6, 8]);

    public const string PagedNote = "The users page reads its users this way. `LastSeenOn` has no column of its own, so `SetLastSeenOn` fills it in for the page's users only, with one more query. The roles page's `GetRoles`, `GetMembers` and `GetNonMembers` page the same way.";

    public static readonly GuideExcerpt ClientLoad = new(UsersPageFile, """
        private async ValueTask<BitVirtualizeItemsProviderResult<UserDto>> LoadUsers(BitVirtualizeItemsProviderRequest request)
        {
            try
            {
                var query = UserDto.ListQuery(searchText, request.StartIndex, request.Count);
                var page = await userManagementController.WithQuery(query).GetUsers(request.CancellationToken);

                usersCount = page.TotalCount;

                return new(page.Items, (int)page.TotalCount);
            }
        """, [5, 6, 10]);

    public static readonly GuideExcerpt ClientQuery = new(UserDtoExtensionsFile, """
        public static string ListQuery(string? search, int skip, int take)
        {
            var query = new ODataQuery
            {
                Skip = skip,
                Top = take,
                OrderBy = $"{nameof(UserDto.FullName)} asc, {nameof(UserDto.Email)} asc, {nameof(UserDto.Id)} asc"
            };

            if (string.IsNullOrWhiteSpace(search) is false)
            {
                query.Filter = $"contains({nameof(UserDto.SearchText)},'{search.Trim().ToSearchText().Replace("'", "''")}')";

                // A phone number is kept as +31684207362, and is typed as 06 8420 7362 or 0031684207362 too.
                if (search.All(letter => char.IsDigit(letter) || " +-()./".Contains(letter))
                    && string.Concat(search.Where(char.IsDigit).Select(digit => (int)char.GetNumericValue(digit))).TrimStart('0') is { Length: > 0 } digits)
                {
                    query.Filter += $" or contains({nameof(UserDto.SearchText)},'{digits}')";
                }
            }

            return query.ToString()!;
        }
        """, [5, 6, 7, 12]);

    public static readonly GuidePart[] ClientParts =
    [
        new GuideText("The users and roles pages list their rows with `BitVirtualize`, which asks `LoadUsers` for the rows it is about to show. `UserDto.ListQuery` turns them and the search box's text into the options:"),
        new GuideCode(ClientQuery),
        new GuideList(
            "`StartIndex` and `Count` become `$skip` and `$top`; `Id` last in `$orderby` keeps users who tie on the name in one order.",
            "The search text becomes one `$filter` on `SearchText`, which holds the user's names, email and phone number without accents or capitals, so the server searches every user, not only the ones shown.",
            "The answer is a `PagedResponse`: its `Items` fill the rows and its `TotalCount` sizes the whole list, so the End key reaches the last user without loading the ones between.")
    ];
    //#endif

    public static readonly GuideExcerpt Interface = new(InterfaceFile, """
        [Route("api/v1/[controller]/[action]/"), AuthorizedApi]
        public interface IUserManagementController : IAppController
        {
            [HttpGet]
            Task<PagedResponse<UserDto>> GetUsers(CancellationToken cancellationToken) => default!;

            [HttpGet]
            Task<int> GetOnlineUsersCount(CancellationToken cancellationToken);

            [HttpGet("{userId}")]
            Task<List<UserSessionDto>> GetUserSessions(Guid userId, CancellationToken cancellationToken) => default!;

            [HttpPost("{userId}")]
            Task Delete(Guid userId, CancellationToken cancellationToken);
            // ...
        }
        """, [1, 2, 5, 11]);

    public static readonly GuideExcerpt Implementation = new(ControllerFile, """
        public partial class UserManagementController : AppControllerBase, IUserManagementController
        {
            [HttpGet]
            public async Task<PagedResponse<UserDto>> GetUsers(ODataQueryOptions<UserDto> odataQuery, CancellationToken cancellationToken) { ... }

            [HttpGet]
            public async Task<int> GetOnlineUsersCount(CancellationToken cancellationToken) { ... }

            [HttpGet("{userId}"), EnableQuery]
            public IQueryable<UserSessionDto> GetUserSessions(Guid userId) { ... }
            // ...
        }
        """, [1, 4, 7, 10]);

    public const string InterfaceNote = "`GetUsers`, which takes `ODataQueryOptions`, and `GetUserSessions`, which returns an `IQueryable` without a `CancellationToken`, differ from what the client calls, so the interface gives them `=> default!`; `GetOnlineUsersCount` matches, so it needs none.";

    public static readonly GuideExcerpt Policies = new(ControllerFile, $$"""
        [ApiVersion(1)]
        [ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
        [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),{{TenantSelectedLine}}
            Authorize(Policy = AppFeatures.Management.Users_View)]
        public partial class UserManagementController : AppControllerBase, IUserManagementController
        """, [3, 4 + TenantSelectedLines]);

    public static readonly GuideExcerpt ReadOne = new(RoleManagementControllerFile, """
        [HttpDelete("{roleId}")]
        [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
        public async Task Delete(Guid roleId, CancellationToken cancellationToken)
        {
            var role = await GetRoleById(roleId, cancellationToken);

            if (AppRoles.IsBuiltInRole(role.Name!))
                throw new BadRequestException(Localizer[nameof(AppStrings.CanNotChangeBuiltInRole), role.Name!]);

            await roleManager.DeleteAsync(role);
        }
        """, [5, 8]);

    public static readonly GuideExcerpt Create = new(RoleManagementControllerFile, """
        [HttpPost]
        [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
        public async Task<RoleDto> Create(RoleDto roleDto, CancellationToken cancellationToken)
        {
            var role = roleDto.Map();

            if (AppRoles.IsBuiltInRole(role.Name!))
                throw new BadRequestException(Localizer[nameof(AppStrings.CanNotChangeBuiltInRole), role.Name!]);

            // ...
            var result = await roleManager.CreateAsync(role);

            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

            return role.Map();
        }
        """, [8, 14]);

    public const string ReadOneIntro = "A rule a request breaks is a `BadRequestException`:";

    public const string SanitizeNote = "HTML a user sends is cleaned with `HtmlSanitizer`, registered once for the app, before it is stored, so it can't carry a script to whoever views it: `[AutoInject]` it and call `Sanitize`.";

    public const string WritesNote = "The role management controller writes this way: Identity's `RoleManager` saves the role, and its errors become a `ResourceValidationException` with no member name, so the form shows them above its fields. `GetRoleById` throws `ResourceNotFoundException` for a role that isn't there.";

    public static readonly (string Client, string Interface, string Server, string Call, string Request) Proxy =
        ("RolesPage", "IRoleManagementController", "RoleManagementController", ".GetRoles(cancellationToken)", "GET api/v1/RoleManagement/GetRoles?$top=30&$skip=0&$orderby=Name asc, Id asc");

    public static readonly ApiODataQueryFacts Query = new("/api/v1/UserManagement/GetUserSessions/{userId}", "contains(tolower(DeviceInfo),'android')", "AND lower(us.DeviceInfo) LIKE '%android%'",
        "RenewedOn desc", "ORDER BY COALESCE(us.RenewedOn, us.StartedOn) DESC", "DeviceInfo,IP", "SELECT us.DeviceInfo, us.IP", "SELECT us.Id, us.IP, us.Address, us.DeviceInfo, ...",
        "FROM UserSessions AS us WHERE us.UserId = @userId", "sessions");

    public static readonly (string Request, string Means)[] Examples =
    [
        ("/api/v1/UserManagement/GetUsers?$top=5", "the first 5 users"),
        ("/api/v1/UserManagement/GetUsers?$skip=10&$top=10", "users 11 to 20: page 2 of 10 a page"),
        ("/api/v1/UserManagement/GetUsers?$filter=Email ne null", "users who have an email address"),
        ("/api/v1/UserManagement/GetUsers?$filter=contains(tolower(FullName),'sara') and HasProfileImage eq true", "\"sara\" in the name, with a photo"),
        ("/api/v1/UserManagement/GetUsers?$orderby=FullName desc", "by name, Z to A"),
        ("/api/v1/UserManagement/GetUsers?$orderby=FullName asc, Email desc", "by name, then by email"),
        ("/api/v1/UserManagement/GetUsers?$filter=Email ne null&$orderby=FullName&$top=20&$skip=0", "the first 20 with an email, by name"),
        ("/api/v1/UserManagement/GetUsers?$filter=contains(tolower(FullName),'sara') or contains(tolower(Email),'sara')", "\"sara\" in the name or the email")
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(AppControllerBaseFile),
        new(ControllerFile),
        //#if (module == "Admin")
        new(ProductControllerFile),
        //#else
        new(RoleManagementControllerFile),
        //#endif
        //#if (module != "Admin" && multitenant == true)
        new(TenantManagementControllerFile),
        //#endif
        new(UserControllerFile),
        new(InterfaceFile),
        new(IStatisticsControllerFile),
        new(IMinimalApiSampleControllerFile),
        new(FeaturesReadmeFile),
        new(ProxyAttributesFile),
        new(PagedResponseFile),
        new(QueryableExtensionsFile),
        new(ODataQueryFile),
        //#if (module == "Admin")
        new(ClientPageFile),
        //#elseif (multitenant == true)
        new(ManageAllTenantsPageFile),
        //#else
        new(UsersPageFile),
        new(UserDtoExtensionsFile),
        //#endif
        new(ServicesFile),
        new(MiddlewaresFile),
        new(AuthPoliciesFile),
        new("The live admin panel's categories", "https://adminpanel.bitfabric.co/categories", "2026-12-05"),
        new("The live sales demo's products api", "https://sales.bitfabric.co/api/v1/ProductView/Get?$top=10&$skip=10&$orderby=Name", "2026-12-05"),
        new("OData's query options", "https://learn.microsoft.com/en-us/odata/concepts/queryoptions-overview")
    ];
}
