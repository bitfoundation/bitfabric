//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Localization;

/// <summary>A row of the resource files visual: a key, its English value and its Persian and Swedish ones (none when that file lacks the key).</summary>
public sealed record LocalizationKeyRow(string Key, string English, string? Persian, string? Swedish);

/// <summary>A request culture provider, in the order the server asks them: what it reads, and what the example request gives it.</summary>
public sealed record LocalizationProviderRow(string Name, string Reads, string? Answer);

/// <summary>
/// What the Localization board shows, read from the code it points at. A project with the Admin module sees its categories,
/// the guide's own example; any other project sees the same ideas on the change password form, which every project has. The
/// excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class LocalizationFacts
{
    public const string AppStringsFile = "src/Shared/Resources/AppStrings.resx";
    public const string AppStringsFaFile = "src/Shared/Resources/AppStrings.fa.resx";
    public const string SharedProjectFile = "src/Shared/Boilerplate.Shared.csproj";
    public const string DtoResourceTypeFile = "src/Shared/Infrastructure/Attributes/DtoResourceTypeAttribute.cs";
    public const string StringLocalizerProviderFile = "src/Shared/Infrastructure/Services/StringLocalizerProvider.cs";
    public const string ServerServicesFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string ValidatorFile = "src/Client/Boilerplate.Client.Core/Components/AppDataAnnotationsValidator.cs";
    public const string ComponentBaseFile = "src/Client/Boilerplate.Client.Core/Components/AppComponentBase.cs";
    public const string PageBaseFile = "src/Client/Boilerplate.Client.Core/Components/Pages/AppPageBase.cs";
    public const string ControllerBaseFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Controllers/AppControllerBase.cs";
    public const string UserControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string IdentityErrorDescriberFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/AppIdentityErrorDescriber.cs";
    public const string ExceptionHandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/ExceptionDelegatingHandler.cs";
    public const string RequestHeadersHandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/RequestHeadersDelegatingHandler.cs";
    public const string CultureServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/CultureService.cs";
    public const string CultureInfoManagerFile = "src/Shared/Infrastructure/Services/CultureInfoManager.cs";
    public const string UriExtensionsFile = "src/Shared/Infrastructure/Extensions/UriExtensions.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string TranslatorConfigFile = "Bit.ResxTranslator.json";
    public const string CdWorkflowFile = ".github/workflows/cd-template.yml";
    public const string ServerSharedExtensionsFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/WebApplicationExtensions.cs";
    public const string ServerWebExtensionsFile = "src/Server/Boilerplate.Server.Web/Infrastructure/Extensions/WebApplicationExtensions.cs";
    public const string SignInPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Identity/SignIn/SignInPage.razor";
    public const string WebProgramFile = "src/Client/Boilerplate.Client.Web/Program.cs";
    public const string ClientCoordinatorFile = "src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs";
    public const string MainActivityFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/MainActivity.cs";
    public const string AgentsFile = "AGENTS.md";
    public const string LocalizeStringsSkillFile = ".github/agents/localize-strings.agent.md";

    /// <summary>The bit CLI version the guide's install lines name.</summary>
    public const string BitCliRun = "dnx Bit.Cli --version 11.1.0-pre-02 -- translate";
    public const string BitCliInstall = "dotnet tool install --global Bit.Cli --version 11.1.0-pre-02";

    public static readonly GuideExcerpt DefaultFile = new(AppStringsFile, """
        <data name="Settings" xml:space="preserve">
          <value>Settings</value>
        </data>
        <data name="RequiredAttribute_ValidationError" xml:space="preserve">
          <value>The {0} field is required.</value>
        </data>
        """, [1, 2, 4, 5]);

    public static readonly GuideExcerpt PersianFile = new(AppStringsFaFile, """
        <data name="Settings" xml:space="preserve">
          <value>تنظیمات</value>
        </data>
        <data name="RequiredAttribute_ValidationError" xml:space="preserve">
          <value>مقدار {0} الزامی است.</value>
        </data>
        """, [1, 2, 4, 5]);

    public static readonly GuideExcerpt StronglyTyped = new(SharedProjectFile, """
        <CoreCompileDependsOn>PrepareResources;$(CompileDependsOn)</CoreCompileDependsOn>
        <!-- ... -->
        <EmbeddedResource Update="Resources\AppStrings.resx">
            <Generator>MSBuild:Compile</Generator>
            <StronglyTypedNamespace>Boilerplate.Shared.Resources</StronglyTypedNamespace>
            <StronglyTypedClassName>AppStrings</StronglyTypedClassName>
            <PublicClass>true</PublicClass>
        </EmbeddedResource>
        <EmbeddedResource Update="Resources\AppStrings.*.resx">
            <DependentUpon>Resources\AppStrings.resx</DependentUpon>
        </EmbeddedResource>
        """, [1, 3, 6]);

    public static readonly LocalizationKeyRow[] KeyRows =
    [
        new("Settings", "Settings", "تنظیمات", "Inställningar"),
        new("Language", "Language", "زبان", "Språk"),
        new("RequiredAttribute_ValidationError", "The {0} field is required.", "مقدار {0} الزامی است.", "Fältet {0} krävs."),
        new("A key you just added", "Export", null, null)
    ];

    public static readonly GuideExcerpt ComponentBase = new(ComponentBaseFile, """
        public partial class AppComponentBase : OwningComponentBase, IAsyncDisposable
        {
            // ...
            [AutoInject] protected IStringLocalizer<AppStrings> Localizer = default!;
        }
        """, [4]);

    public static readonly GuideExcerpt ControllerBase = new(ControllerBaseFile, """
        public partial class AppControllerBase : ControllerBase
        {
            [AutoInject] protected ServerApiSettings AppSettings = default!;

            [AutoInject] protected AppDbContext DbContext = default!;

            [AutoInject] protected IStringLocalizer<AppStrings> Localizer = default!;
            // ...
        }
        """, [7]);

    public static readonly GuideExcerpt ServiceInjection = new(CultureServiceFile, """
        public partial class CultureService
        {
            // ...
            [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
        }
        """, [4]);

    public static readonly GuideExcerpt HandlerInjection = new(ExceptionHandlerFile, """
        public partial class ExceptionDelegatingHandler(PubSubService pubSubService,
                                                        IStringLocalizer<AppStrings> localizer,
                                                        // ...
                                                        HttpMessageHandler handler) : DelegatingHandler(handler)
        {
            // ...
            if (response.StatusCode is HttpStatusCode.Unauthorized)
            {
                throw new UnauthorizedException(localizer[nameof(AppStrings.YouNeedToSignIn)]);
            }
            if (response.StatusCode is HttpStatusCode.Forbidden)
            {
                throw new ForbiddenException(localizer[nameof(AppStrings.ForbiddenException)]);
            }
        }
        """, [2, 9, 13]);

    public static readonly GuideExcerpt Parameters = new("AppStrings.resx and its call sites", """
        <!-- AppStrings.resx -->
        <data name="PrivilegedDeviceLimitMessage" xml:space="preserve">
          <value>From {0} devices allowed for full features, you've used {1}.
        After reaching {0}, extra sign-ins will have reduced functions.</value>
        </data>

        // SessionsSection.razor
        @Localizer[nameof(AppStrings.PrivilegedDeviceLimitMessage),
                   maxPrivilegedSessionsCount.ToString("N0"),
                   currentPrivilegedSessionsCount.ToString("N0")]
        """, [3, 4, 8, 9, 10]);

    public static readonly GuideExcerpt RequestCulture = new(RequestHeadersHandlerFile, """
        if (CultureInfoManager.InvariantGlobalization is false && string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name) is false)
        {
            request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(CultureInfo.CurrentUICulture.Name));
        }
        """, [3]);

    public static readonly GuideExcerpt ChangePassword = new(UserControllerFile, """
        [HttpPost]
        public async Task ChangePassword(ChangePasswordRequestDto request, CancellationToken cancellationToken)
        {
            var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

            if (await userManager.IsLockedOutAsync(user!))
            {
                var tryAgainIn = (user!.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
                throw new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)])
                    .WithExtensionData("TryAgainIn", tryAgainIn);
            }

            var result = await userManager.ChangePasswordAsync(user!, request.OldPassword!, request.NewPassword!);

            if (result.Succeeded is false)
            {
                await userManager.AccessFailedAsync(user!);
                throw new ResourceValidationException(result.Errors.Select(err => new LocalizedString(err.Code, err.Description)).ToArray());
            }
        }
        """, [9, 18]);

    public static readonly GuideExcerpt IdentityErrors = new(IdentityErrorDescriberFile, """
        public partial class AppIdentityErrorDescriber : IdentityErrorDescriber
        {
            [AutoInject] IStringLocalizer<IdentityStrings> localizer = default!;
            // ...
            public override IdentityError PasswordMismatch() => CreateIdentityError(nameof(IdentityStrings.PasswordMismatch));
        }
        """, [3, 5]);

    public static readonly GuideExcerpt DtoResourceType = new(DtoResourceTypeFile, """
        [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
        public partial class DtoResourceTypeAttribute(Type resourceType) : Attribute
        {
            public Type ResourceType { get; } = resourceType ?? throw new ArgumentNullException(nameof(resourceType));
        }
        """, [2]);

    public static readonly GuideExcerpt Repetitive = new("Without [DtoResourceType], on every attribute", """
        [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError),
                  ErrorMessageResourceType = typeof(AppStrings))]
        [Display(Name = nameof(AppStrings.Name),
                 ResourceType = typeof(AppStrings))]
        public string? Name { get; set; }
        """, [2, 4]);

    public static readonly GuideExcerpt ServerValidation = new(ServerServicesFile, """
        .AddDataAnnotationsLocalization(options => options.DataAnnotationLocalizerProvider = StringLocalizerProvider.ProvideLocalizer)
        .ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                throw new ResourceValidationException(context.ModelState.Select(ms => (ms.Key, ms.Value!.Errors.Select(e => new LocalizedString(e.ErrorMessage, e.ErrorMessage)).ToArray())).ToArray());
            };
        });
        """, [1, 6]);

    public static readonly GuideExcerpt LocalizerProvider = new(StringLocalizerProviderFile, """
        public static IStringLocalizer ProvideLocalizer(Type dtoType, IStringLocalizerFactory factory)
        {
            return factory.Create(dtoType.GetCustomAttribute<DtoResourceTypeAttribute>()?.ResourceType ?? typeof(AppStrings));
        }
        """, [3]);

    public static readonly GuideExcerpt DisplayErrors = new(ValidatorFile, """
        public void DisplayErrors(ResourceValidationException exception)
        {
            foreach (var detail in exception.Payload.Details)
            {
                if (detail.Name is "*")
                {
                    snackbarService.Error(string.Join(Environment.NewLine, detail.Errors.Select(e => e.Message)));
                    continue;
                }
                foreach (var err in detail.Errors)
                {
                    validationMessageStore.Add(EditContext.Field(detail.Name!), err.Message!);
                }
            }

            EditContext.NotifyValidationStateChanged();
        }
        """, [5, 7, 12]);

    public static readonly GuideExcerpt TranslatorConfig = new(TranslatorConfigFile, """
        {
            "DefaultLanguage": "en",

            "SupportedLanguages": [ "nl", "fa", "sv", "hi", "zh", "es", "fr", "ar", "de", "da" ],

            "ResxPaths": [ "/src/Shared/**/*.resx", "/src/Server/**/*.resx",
                           "/src/Client/**/*.resx", "/src/Workbench/**/*.resx" ],

            "OpenAI": {
                "Model": "gpt-6-luna",
                "Endpoint": "https://api.openai.com/v1",
                "ApiKey": null
            }
        }
        """, [2, 4, 6, 7, 10, 11, 12]);

    public static readonly GuideExcerpt CdStep = new(CdWorkflowFile, """
        - name: Translate .resx files
          timeout-minutes: 15
          env:
            OpenAI__ApiKey: ${{ secrets.OPENAI_APIKEY }}
            OpenAI__Endpoint: ${{ vars.OPENAI_ENDPOINT }}
          run: |
            bit translate
        """, [4, 5, 7]);

    public static readonly GuideExcerpt InvariantSwitch = new(BuildPropsFile, """
        <!-- Examples: dotnet publish -c Release -p:InvariantGlobalization=true -->

        <NeutralLanguage>en-US</NeutralLanguage>
        <InvariantGlobalization>false</InvariantGlobalization>
        <!-- ... -->
        <DefaultItemExcludes Condition=" '$(InvariantGlobalization)' == 'true' ">$(DefaultItemExcludes);**/*.*.resx</DefaultItemExcludes>
        """, [4, 6]);

    public static readonly GuideExcerpt Routes = new(SignInPageFile, """
        @attribute [Route(PageUrls.SignIn)]
        @attribute [Route("{culture?}" + PageUrls.SignIn)]
        @inherits AppPageBase
        """, [2]);

    public static readonly GuideExcerpt Providers = new(ServerSharedExtensionsFile, """
        var options = new RequestLocalizationOptions
        {
            SupportedCultures = supportedCultures,
            SupportedUICultures = supportedCultures,
            ApplyCurrentCultureToResponseHeaders = true
        };
        options.SetDefaultCulture(CultureInfoManager.DefaultCulture.Name);
        options.RequestCultureProviders.Remove(options.RequestCultureProviders.OfType<AcceptLanguageHeaderRequestCultureProvider>().Single());
        options.RequestCultureProviders.Add(new AppAcceptLanguageRequestCultureProvider { Options = options });
        options.RequestCultureProviders.Insert(1, new RouteDataRequestCultureProvider() { Options = options });
        app.UseRequestLocalization(options);
        """, [8, 9, 10]);

    public static readonly LocalizationProviderRow[] ProviderRows =
    [
        new("QueryString", "?culture=fa-IR", null),
        new("RouteData", "the /{culture}/ segment", null),
        new("Cookie", ".AspNetCore.Culture, the user's last pick", "fa-IR"),
        new("Accept-Language", "the browser's languages; fa maps to fa-IR", null)
    ];

    public const string ProviderRequest = "GET /about";
    public const string ProviderContext = "cookie fa-IR, browser in English";
    public const string ProviderResult = "302 to /fa-IR/about";

    public static readonly GuideExcerpt Redirect = new(ServerWebExtensionsFile, """
        // What UseLocalization resolved for this request; always one of the supported cultures.
        var culture = CultureInfo.CurrentUICulture.Name;
        // ...
        if (hasCultureQueryParameter is false && string.Equals(firstSegment, culture, StringComparison.Ordinal))
        {
            await next(context); // Already canonical.
            return;
        }
        // ...
        context.Response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };
        context.Response.Redirect(UriHelper.BuildRelative(request.PathBase, $"/{culture}{barePath}", query));
        """, [2, 4, 10, 11]);

    public static readonly GuideExcerpt ChangeCulture = new(CultureServiceFile, """
        public async Task ChangeCulture(string? cultureName)
        {
            cultureName ??= CultureInfoManager.DefaultCulture.Name;

            if (AppPlatform.IsBlazorHybrid)
                await storageService.SetItem("Culture", cultureName, persistent: true);
            else
                await SetCultureCookie(cultureName);

            var currentUri = new Uri(navigationManager.Uri);

            if (AppPlatform.IsBlazorHybridOrBrowser && IsCultureDataLoaded(cultureName) && await EnsureCultureResourcesLoaded(cultureName))
            {
                CultureInfoManager.SetCurrentCulture(cultureName);
                pubSubService.Publish(ClientAppMessages.SOFT_RESTART);
                // ... a culture in the url is replaced with the new one
                return;
            }

            navigationManager.NavigateTo(currentUri.GetUrlWithCulture(cultureName), forceLoad: true, replace: true);
        }
        """, [6, 8, 12, 14, 20]);

    public static readonly GuideExcerpt StartupCulture = new(WebProgramFile, """
        if (CultureInfoManager.InvariantGlobalization is false)
        {
            var culture = new Uri(navigationManager.Uri).GetCulture() ?? // 1- Culture query string OR Route data request culture
                          CultureService.ExtractUiCulture(await host.Services.GetRequiredService<Cookie>().GetValue(CultureService.CultureCookieName)) ?? // 2- User settings
                          CultureInfo.CurrentUICulture.Name; // 3- OS/Browser settings

            CultureInfoManager.SetCurrentCulture(culture);
        }
        """, [3, 4, 5]);

    public static readonly GuideExcerpt SupportedCultures = new(CultureInfoManagerFile, """
        public static (string DisplayName, CultureInfo Culture)[] SupportedCultures => field ??=
        [
            ("English US", CreateCultureInfo("en-US")),
            ("English UK", CreateCultureInfo("en-GB")),
            ("Nederlands", CreateCultureInfo("nl-NL")),
            ("فارسی", CreateCultureInfo("fa-IR")),
            // ... sv-SE, hi-IN, zh-CN, es-ES, fr-FR, ar-SA, de-DE, da-DK
            // Adding new cultures requires changing MainActivity's DataPathPrefixes and Client.Web's index.html.
        ];
        """, [1, 8]);

    //#if (module == "Admin")
    public const string DtoFile = "src/Shared/Features/Categories/CategoryDto.cs";
    public const string FormFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Categories/AddOrEditCategoryModal.razor";
    public const string FormCodeFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Categories/AddOrEditCategoryModal.razor.cs";
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoryController.cs";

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
        """, [1, 6, 7, 8, 11, 12]);

    public const string DtoNote = "`ProductsCount` and `Version` are worked out or sent back by the server, never typed in a form, so they carry no rules and no display name.";

    public static readonly GuideExcerpt Razor = new(FormFile, """
        <BitText Id="category-modal-title" Typography="BitTypography.H5">
            @if (category.Id == default)
            {
                @Localizer[nameof(AppStrings.AddCategory)]
            }
            else
            {
                @Localizer[nameof(AppStrings.EditCategory)]
            }
        </BitText>
        <!-- ... -->
        <BitTextField @bind-Value="category.Name" Immediate
                      Label="@Localizer[nameof(AppStrings.Name)]"
                      Placeholder="@Localizer[nameof(AppStrings.EnterCategoryName)]" />
        """, [4, 8, 13, 14]);

    public static readonly GuideExcerpt Form = new(FormFile, """
        <EditForm @ref="editForm" Model="category" OnValidSubmit="WrapHandled(Save)" novalidate>
            <AppDataAnnotationsValidator @ref="validatorRef" />

            <BitStack Gap="0.25rem">
                <BitTextField @bind-Value="category.Name" Immediate
                              Label="@Localizer[nameof(AppStrings.Name)]" />
                <ValidationMessage For="() => category.Name" />
                <!-- ... the color picker -->
                <ValidationMessage For="() => category.Color" />

                <BitButton Loading=isSaving ButtonType="BitButtonType.Submit">
                    @Localizer[nameof(AppStrings.Save)]
                </BitButton>
            </BitStack>
        </EditForm>
        """, [2, 7, 9]);

    public static readonly GuideExcerpt FormCode = new(FormCodeFile, """
        private AppDataAnnotationsValidator validatorRef = default!;

        private async Task Save()
        {
            // ...
            try
            {
                if (category.Id == default)
                    await categoryController.Create(category, CurrentCancellationToken);
                else
                    await categoryController.Update(category, CurrentCancellationToken);
                // ...
            }
            catch (ResourceValidationException e)
            {
                validatorRef.DisplayErrors(e);
            }
            catch (KnownException e)
            {
                SnackBarService.Error(e.Message);
            }
        }
        """, [1, 14, 16]);

    public static readonly GuideExcerpt ControllerThrows = new(ControllerFile, """
        [HttpGet("{id}")]
        public async Task<CategoryDto> Get(Guid id, CancellationToken cancellationToken)
        {
            var dto = await Get().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

            if (dto is null)
                throw new ResourceNotFoundException(Localizer[nameof(AppStrings.CategoryCouldNotBeFound)]);

            return dto;
        }

        [HttpDelete("{id}/{version}")]
        public async Task Delete(Guid id, long version, CancellationToken cancellationToken)
        {
            if (await DbContext.Products.AnyAsync(p => p.CategoryId == id, cancellationToken))
            {
                throw new BadRequestException(Localizer[nameof(AppStrings.CategoryNotEmpty)]);
            }
            // ...
        }
        """, [7, 17]);

    public static readonly GuideExcerpt FieldError = new(ControllerFile, """
        private async Task Validate(Category category, CancellationToken cancellationToken)
        {
            var entry = DbContext.Entry(category);
            // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
            if ((entry.State is EntityState.Added || entry.Property(c => c.Name).IsModified)
                && await DbContext.Categories.AnyAsync(p => p.Id != category.Id && p.Name == category.Name, cancellationToken))
                throw new ResourceValidationException((nameof(CategoryDto.Name), [Localizer[nameof(AppStrings.DuplicateCategoryName), category.Name!]]));
        }
        """, [7]);

    public const string FieldErrorNote = "A duplicate name is something only the database knows. `Validate` names the field, `CategoryDto.Name`, and passes the name as `{0}` of `DuplicateCategoryName` (\"Duplicate category {0}\"), so the dialog shows \"Duplicate category Cars\" under the name box, in the user's language.";

    public const string FormName = "The category dialog";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DtoFile = "src/Shared/Features/Identity/Dtos/ChangePasswordRequestDto.cs";
    public const string FormFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/Account/ChangePasswordTab.razor";
    public const string FormCodeFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/Account/ChangePasswordTab.razor.cs";
    public const string ControllerFile = UserControllerFile;

    public static readonly GuideExcerpt Dto = new(DtoFile, """
        [DtoResourceType(typeof(AppStrings))]
        public partial class ChangePasswordRequestDto
        {
            [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.OldPassword))]
            public string? OldPassword { get; set; }

            [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
            [MinLength(8, ErrorMessage = nameof(AppStrings.MinLengthAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.NewPassword))]
            public string? NewPassword { get; set; }

            [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
            [Compare(nameof(NewPassword), ErrorMessage = nameof(AppStrings.CompareAttribute_ValidationError))]
            [Display(Name = nameof(AppStrings.ConfirmNewPassword))]
            public string? ConfirmPassword { get; set; }
        }
        """, [1, 4, 5, 9, 14]);

    public const string DtoNote = "`Compare` names two fields in its message (\"'{0}' and '{1}' do not match.\"), and both come from their `[Display]` names, in the user's language.";

    public static readonly GuideExcerpt Razor = new(FormFile, """
        <BitTextField @bind-Value="model.NewPassword"
                      CanRevealPassword
                      Type="BitInputType.Password"
                      Label="@Localizer[nameof(AppStrings.NewPassword)]" />
        <ValidationMessage For="@(() => model.NewPassword)" />
        <!-- ... -->
        <BitButton Loading="isWaiting" ButtonType="BitButtonType.Submit">
            @Localizer[nameof(AppStrings.ChangePasswordButtonText)]
        </BitButton>
        """, [4, 8]);

    public static readonly GuideExcerpt Form = new(FormFile, """
        <EditForm Model="model" OnValidSubmit="WrapHandled(ChangePassword)" novalidate class="max-width">
            <AppDataAnnotationsValidator @ref="validatorRef" />

            <BitStack FillContent>
                <!-- ... the old password -->
                <BitTextField @bind-Value="model.NewPassword" Type="BitInputType.Password"
                              Label="@Localizer[nameof(AppStrings.NewPassword)]" />
                <ValidationMessage For="@(() => model.NewPassword)" />

                <BitTextField @bind-Value="model.ConfirmPassword" Type="BitInputType.Password"
                              Label="@Localizer[nameof(AppStrings.ConfirmNewPassword)]" />
                <ValidationMessage For="@(() => model.ConfirmPassword)" />

                <BitButton Loading="isWaiting" ButtonType="BitButtonType.Submit">
                    @Localizer[nameof(AppStrings.ChangePasswordButtonText)]
                </BitButton>
            </BitStack>
        </EditForm>
        """, [2, 8, 12]);

    public static readonly GuideExcerpt FormCode = new(FormCodeFile, """
        private AppDataAnnotationsValidator validatorRef = default!;

        private async Task ChangePassword()
        {
            // ...
            try
            {
                await userController.ChangePassword(model, CurrentCancellationToken);
                // ...
                SnackBarService.Success(Localizer[nameof(AppStrings.PasswordChangedSuccessfullyMessage)]);
            }
            catch (ResourceValidationException exp)
            {
                validatorRef.DisplayErrors(exp);
            }
            catch (KnownException exp)
            {
                SnackBarService.Error(exp.Message);
            }
        }
        """, [1, 12, 14]);

    public static readonly GuideExcerpt ControllerThrows = ChangePassword;

    public static readonly GuideExcerpt FieldError = new("The pattern, for a field of your own", """
        throw new ResourceValidationException((nameof(YourDto.Member), [Localizer[nameof(AppStrings.YourKey), value]]));
        """, [1]);

    public const string FieldErrorNote = "`ChangePassword` passes Identity's errors with no field, so they show in a snackbar. To show an error under one box instead, name the DTO's member first, as above, with a key of your own; the form puts the message under that member's `ValidationMessage`.";

    public const string FormName = "The change password form";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(AppStringsFile),
        new(AppStringsFaFile),
        new(SharedProjectFile),
        new(DtoResourceTypeFile),
        new(DtoFile),
        new(StringLocalizerProviderFile),
        new(ServerServicesFile),
        new(ValidatorFile),
        new(FormFile),
        new(FormCodeFile),
        new(ComponentBaseFile),
        new(PageBaseFile),
        new(ControllerBaseFile),
        //#if (module == "Admin")
        new(ControllerFile),
        //#endif
        new(UserControllerFile),
        new(IdentityErrorDescriberFile),
        new(ExceptionHandlerFile),
        new(RequestHeadersHandlerFile),
        new(TranslatorConfigFile),
        new(CdWorkflowFile),
        new(BuildPropsFile),
        new(ServerSharedExtensionsFile),
        new(ServerWebExtensionsFile),
        new(CultureServiceFile),
        new(UriExtensionsFile),
        new(CultureInfoManagerFile),
        new(WebProgramFile),
        new(ClientCoordinatorFile),
        new(MainActivityFile),
        new(AgentsFile),
        new(LocalizeStringsSkillFile),
        new("bit translate in bit CLI's README", "https://github.com/bitfoundation/bitfabric/tree/main/src/Cli#bit-translate")
    ];
}
