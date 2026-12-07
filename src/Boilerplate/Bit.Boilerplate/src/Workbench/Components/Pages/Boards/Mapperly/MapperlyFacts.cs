//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Mapperly;

/// <summary>A member of an entity, the DTO member it reaches the client as (none when it stays on the server), and why.</summary>
public sealed record MapperlyWireRow(string Entity, string? Dto, string Note);

/// <summary>A member on an update: what the row holds, what the client sent (none when it left it out) and what it holds after Patch.</summary>
public sealed record MapperlyPatchRow(string Member, string Stored, string? Sent, string After);

/// <summary>
/// What the DTOs and Mapperly board shows, read from the code it points at. A project with the Admin module sees its
/// categories, the guide's own example; any other project sees the same ideas on Identity's users and roles, which every
/// project has. The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class MapperlyFacts
{
    public const string AppJsonContextFile = "src/Shared/Infrastructure/Dtos/AppJsonContext.cs";
    public const string IdentityJsonContextFile = "src/Shared/Features/Identity/Dtos/IdentityJsonContext.cs";
    public const string ServerJsonContextFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/ServerJsonContext.cs";
    public const string UserDtoFile = "src/Shared/Features/Identity/Dtos/UserDto.cs";
    public const string ServerIdentityMapperFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityMapper.cs";
    public const string SharedIdentityMapperFile = "src/Shared/Features/Identity/IdentityMapper.cs";
    public const string UserControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string ProfileSectionFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/ProfileSection.razor.cs";
    public const string DbContextFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Data/AppDbContext.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string MappersReadmeFile = "src/Server/Boilerplate.Server.Api/Features/Mappers.md";

    public static readonly GuideExcerpt UserDtoValidate = new(UserDtoFile, """
        [DtoResourceType(typeof(AppStrings))]
        public partial class UserDto : IValidatableObject
        {
            [EmailAddress(ErrorMessage = nameof(AppStrings.EmailAddressAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.Email))]
            public string? Email { get; set; }

            [Phone(ErrorMessage = nameof(AppStrings.PhoneAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.PhoneNumber))]
            public string? PhoneNumber { get; set; }

            // ...

            public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
            {
                if (string.IsNullOrWhiteSpace(Email) && string.IsNullOrWhiteSpace(PhoneNumber))
                    yield return new ValidationResult(
                        errorMessage: nameof(AppStrings.EitherProvideEmailOrPhoneNumber),
                        memberNames: [nameof(Email), nameof(PhoneNumber)]);
            }
        }
        """, [2, 14, 15, 16, 17, 18, 19]);

    public static readonly GuideExcerpt SharedIdentityMapper = new(SharedIdentityMapperFile, """
        [Mapper(UseDeepCloning = true)]
        public static partial class IdentityMapper
        {
            public static partial void Patch(this UserDto source, UserDto destination);
            public static partial void Patch(this EditUserRequestDto source, UserDto destination);
            public static partial void Patch(this UserDto source, EditUserRequestDto destination);
        }
        """, [1, 4, 5, 6]);

    public static readonly GuideExcerpt UserUpdate = new(UserControllerFile, """
        [HttpPut]
        public async Task<UserDto> Update(EditUserRequestDto userDto, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();

            var user = await userManager.FindByIdAsync(userId.ToString())
                ?? throw new ResourceNotFoundException();

            userDto.Patch(user);

            var result = await userManager.UpdateAsync(user);
            // ...
        }
        """, [2, 9]);

    public static readonly GuideExcerpt ProfileSection = new(ProfileSectionFile, """
        private readonly EditUserRequestDto editUserDto = new();

        protected override void OnParametersSet()
        {
            // ...
            CurrentUser.Patch(editUserDto);
        }

        private async Task SaveProfile()
        {
            // ...
            (await userController.Update(editUserDto, CurrentCancellationToken)).Patch(CurrentUser);
        }
        """, [6, 12]);

    public static readonly GuideExcerpt OnSavingChanges = new(DbContextFile, """
        foreach (var entityEntry in ChangeTracker.Entries().Where(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            // ...
            // The row is matched on the client supplied Version rather than on the value that was read from the
            // database, so a PUT carrying a stale Version is rejected with a ConflictException.
            entityEntry.OriginalValues["Version"] = currentVersion;
        }
        """, [6]);

    public static readonly GuideExcerpt SilencedWarnings = new(BuildPropsFile, """
        <NoWarn>$(NoWarn);CS1998;CS1591;ASPIREPROXYENDPOINTS001;RMG012;RMG020</NoWarn>
        """, []);

    //#if (module == "Admin")
    public const string DtoFile = "src/Shared/Features/Categories/CategoryDto.cs";
    public const string MapperFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoriesMapper.cs";
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoryController.cs";
    public const string EntityFile = "src/Server/Boilerplate.Server.Api/Features/Categories/Category.cs";
    public const string ProductsMapperFile = "src/Server/Boilerplate.Server.Api/Features/Products/ProductsMapper.cs";
    public const string ModalFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Categories/AddOrEditCategoryModal.razor.cs";


    public static readonly GuideExcerpt Dto = new(DtoFile, """
        [DtoResourceType(typeof(AppStrings))]
        public partial class CategoryDto
        {
            public Guid Id { get; set; }

            [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.Name))]
            [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
            public string? Name { get; set; }

            [Display(Name = nameof(AppStrings.Color))]
            [MaxLength(16, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
            public string? Color { get; set; } = "#FFFFFF";

            public int ProductsCount { get; set; }

            public long Version { get; set; }
        }
        """, [1, 6, 7, 8, 15, 17]);

    public static readonly string[] DtoNotes =
    [
        "`ProductsCount` is worked out as the list is read, from the category's products; no column holds it.",
        "`Color` starts as `#FFFFFF`, which matters on an update (stop 5).",
        "`Version` goes to the client and comes back with the save, so a stale save fails (the EF Core guide's Version stop)."
    ];

    public static readonly GuideExcerpt JsonContext = new(AppJsonContextFile, """
        [JsonSourceGenerationOptions(
          AllowTrailingCommas = true,
          PropertyNameCaseInsensitive = true,
          GenerationMode = JsonSourceGenerationMode.Default,
          PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase
        )]
        [JsonSerializable(typeof(CategoryDto))]
        [JsonSerializable(typeof(List<CategoryDto>))]
        [JsonSerializable(typeof(PagedResponse<CategoryDto>))]
        // ... one line per type that crosses the wire
        public partial class AppJsonContext : JsonSerializerContext
        {
        }
        """, [7, 8, 9]);

    public static readonly GuideExcerpt Mapper = new(MapperFile, """
        [Mapper]
        public static partial class CategoriesMapper
        {
            public static partial IQueryable<CategoryDto> Project(this IQueryable<Category> query);

            [MapProperty(nameof(@Category.Products.Count), nameof(@CategoryDto.ProductsCount))]
            public static partial CategoryDto Map(this Category source);
            public static partial Category Map(this CategoryDto source);
            public static partial void Patch(this CategoryDto source, Category destination);
        }
        """, [4, 6, 7, 8, 9]);

    public const string MapPropertyNote = "In `CategoriesMapper`, `[MapProperty]` for `ProductsCount` isn't needed: `Products.Count` already flattens to it by name. The file says so; it's there to show the syntax. `ProductsMapper` does the same for `CategoryName`.";

    public static readonly GuideExcerpt Get = new(ControllerFile, """
        [HttpGet, EnableQuery]
        public IQueryable<CategoryDto> Get()
        {
            return DbContext.Categories
                .Project();
        }
        """, [1, 5]);

    public static readonly GuideExcerpt Sql = new("The SQL it becomes, roughly", """
        SELECT c.Id, c.Name, c.Color,
               (SELECT COUNT(*) FROM Products AS p WHERE p.CategoryId = c.Id) AS ProductsCount,
               c.Version
        FROM Categories AS c
        """, []);

    public static readonly GuideExcerpt ManualSelect = new("The same query, written by hand", """
        // With Mapperly
        return DbContext.Categories.Project();

        // By hand: the same SQL
        return DbContext.Categories.Select(c => new CategoryDto
        {
            Id = c.Id,
            Name = c.Name,
            Color = c.Color,
            ProductsCount = c.Products.Count,
            Version = c.Version
        });
        """, [2, 5]);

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
        """, [4, 12]);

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
        """, [4, 7, 11]);

    //#if (multitenant == true)
    public const string KeptOnUpdate = "A category's `TenantId` and its `Products`, and a product's `CreatedOn`, aren't on their DTOs, so an update never touches them.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string KeptOnUpdate = "A category's `Products` and a product's `CreatedOn` aren't on their DTOs, so an update never touches them.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt ServerOwned = new(ProductsMapperFile, """
        // ShortId is allocated by the server (See Product.ShortId) and HasPrimaryImage is written by AttachmentController
        // and by ProductController.Create, so neither may come from the client.
        [MapperIgnoreSource(nameof(Product.ShortId))]
        [MapperIgnoreTarget(nameof(Product.HasPrimaryImage))]
        public static partial void Patch(this ProductDto source, Product destination);
        """, [3, 4]);

    public const string DefaultsExample = "`CategoryDto.Color` starts as `#FFFFFF`, so an update that leaves `color` out repaints the category white.";

    public static readonly GuideExcerpt Modal = new(ModalFile, """
        private CategoryDto category = new();

        public async Task ShowModal(CategoryDto categoryToShow)
        {
            await InvokeAsync(async () =>
            {
                isOpen = true;
                categoryToShow.Patch(category);
                StateHasChanged();
            });
        }
        """, [1, 8]);

    public static readonly MapperlyWireRow[] Wire =
    [
        new("Id", "Id", "the same name, copied"),
        new("Name", "Name", "the same name, copied"),
        new("Color", "Color", "the same name, copied"),
        new("Products", "ProductsCount", "flattened to its Count"),
        new("Version", "Version", "back with every save"),
        //#if (multitenant == true)
        new("TenantId", null, "stays on the server"),
        //#endif
    ];

    public const string WireFrom = "Category";
    public const string WireTo = "CategoryDto";

    public static readonly MapperlyPatchRow[] PatchRows =
    [
        new("Name", "Ford", "Ford Motor", "Ford Motor"),
        new("Color", "#FFCD56", null, "#FFFFFF"),
        new("Version", "3", "3", "checked")
    ];

    public const string PatchSent = "{ id, name: \"Ford Motor\", version: 3 }";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DtoFile = UserDtoFile;
    public const string MapperFile = ServerIdentityMapperFile;
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/RoleManagementController.cs";


    public static readonly GuideExcerpt Dto = new(DtoFile, """
        [DtoResourceType(typeof(AppStrings))]
        public partial class UserDto : IValidatableObject
        {
            public Guid Id { get; set; }

            [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.UserName))]
            public string? UserName { get; set; }

            [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.FullName))]
            public string? FullName { get; set; }

            public bool HasProfileImage { get; set; }

            public string? Version { get; set; }

            public string? DisplayName => FullName ?? DisplayUserName;
            // ...
        }
        """, [1, 6, 7, 16, 18]);

    public static readonly string[] DtoNotes =
    [
        "`DisplayName` is worked out on the DTO itself, from the names it carries; no column holds it.",
        "`Version` goes to the client and comes back with a save. On users it is Identity's `ConcurrencyStamp` (stop 3)."
    ];

    public static readonly GuideExcerpt JsonContext = new(AppJsonContextFile, """
        [JsonSourceGenerationOptions(
          AllowTrailingCommas = true,
          PropertyNameCaseInsensitive = true,
          GenerationMode = JsonSourceGenerationMode.Default,
          PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase
        )]
        [JsonSerializable(typeof(OAuthClientDto))]
        [JsonSerializable(typeof(List<OAuthClientDto>))]
        // ... one line per type that crosses the wire
        public partial class AppJsonContext : JsonSerializerContext
        {
        }
        """, [7, 8]);

    public static readonly GuideExcerpt Mapper = new(MapperFile, """
        [Mapper]
        public static partial class IdentityMapper
        {
            public static partial RoleDto Map(this Role source);
            public static partial Role Map(this RoleDto source);
            public static partial void Patch(this RoleDto source, Role destination);
            public static partial IQueryable<RoleDto> Project(this IQueryable<Role> query);

            [MapProperty(nameof(@User.ConcurrencyStamp), nameof(@UserDto.Version))]
            public static partial UserDto Map(this User source);
            public static partial void Patch(this EditUserRequestDto source, User destination);
            public static partial IQueryable<UserDto> Project(this IQueryable<User> query);
            // ...
        }
        """, [4, 5, 6, 7, 9]);

    public const string MapPropertyNote = "In `IdentityMapper`, `[MapProperty]` maps Identity's `ConcurrencyStamp` to `UserDto.Version`: the names differ, so Mapperly can't pair them by itself.";

    public static readonly GuideExcerpt Get = new(ControllerFile, """
        [HttpGet]
        public async Task<PagedResponse<RoleDto>> GetRoles(ODataQueryOptions<RoleDto> odataQuery, CancellationToken cancellationToken)
        {
            return await GetRolesQuery().ToPagedResponse(odataQuery, cancellationToken);
        }

        private IQueryable<RoleDto> GetRolesQuery()
        {
            // ...
            return roleManager.Roles
                              // ... only the roles this user may see
                              .Project();
        }
        """, [4, 12]);

    public static readonly GuideExcerpt Sql = new("The SQL it becomes, roughly", """
        SELECT r.Id, r.Name, r.NormalizedName
        FROM Roles AS r
        """, []);

    public static readonly GuideExcerpt ManualSelect = new("The same query, written by hand", """
        // With Mapperly
        return roleManager.Roles.Project();

        // By hand: the same SQL
        return roleManager.Roles.Select(r => new RoleDto
        {
            Id = r.Id,
            Name = r.Name,
            NormalizedName = r.NormalizedName
        });
        """, [2, 5]);

    public static readonly GuideExcerpt Create = new(ControllerFile, """
        [HttpPost]
        public async Task<RoleDto> Create(RoleDto roleDto, CancellationToken cancellationToken)
        {
            var role = roleDto.Map();

            // ... built-in role names are refused

            var result = await roleManager.CreateAsync(role);

            // ... errors become a ResourceValidationException

            return role.Map();
        }
        """, [4, 12]);

    public static readonly GuideExcerpt Update = UserUpdate;

    public const string KeptOnUpdate = "A user's password hash, security stamp and sessions aren't on `EditUserRequestDto`, so a profile update never touches them.";

    public const string DefaultsExample = "`EditUserRequestDto` has `FullName`, `Gender` and `BirthDate`, so an update that sends only the name erases the user's gender and birth date.";

    public static readonly MapperlyWireRow[] Wire =
    [
        new("Id", "Id", "the same name, copied"),
        new("UserName", "UserName", "the same name, copied"),
        new("FullName", "FullName", "the same name, copied"),
        new("ConcurrencyStamp", "Version", "paired by [MapProperty]"),
        new("PasswordHash", null, "stays on the server"),
        new("Sessions", null, "stays on the server")
    ];

    public const string WireFrom = "User";
    public const string WireTo = "UserDto";

    public static readonly MapperlyPatchRow[] PatchRows =
    [
        new("FullName", "Sara Ahmadi", "Sara A. Ahmadi", "Sara A. Ahmadi"),
        new("Gender", "Female", null, "null"),
        new("BirthDate", "4 May 1990", null, "null")
    ];

    public const string PatchSent = "{ fullName: \"Sara A. Ahmadi\" }";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(DtoFile),
        //#if (module == "Admin")
        new(UserDtoFile),
        //#endif
        new(AppJsonContextFile),
        new(IdentityJsonContextFile),
        new(ServerJsonContextFile),
        new(MapperFile),
        new(ControllerFile),
        //#if (module == "Admin")
        new(ProductsMapperFile),
        new(ModalFile),
        //#endif
        new(UserControllerFile),
        new(SharedIdentityMapperFile),
        new(ProfileSectionFile),
        new(DbContextFile),
        new(BuildPropsFile),
        new(MappersReadmeFile),
        new("Mapperly's documentation", "https://mapperly.riok.app/docs/intro/")
    ];
}
