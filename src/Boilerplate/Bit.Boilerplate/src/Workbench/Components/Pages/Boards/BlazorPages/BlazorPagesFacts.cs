//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorPages;

/// <summary>
/// What the Blazor pages, components, styling and navigation board shows, read from the code it points at. A project with
/// the Admin module sees its products page, the guide's own example; any other project sees the same ideas on the OAuth
/// clients page, which every project has. The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class BlazorPagesFacts
{
    public const string ClientCore = "src/Client/Boilerplate.Client.Core";
    public const string AppComponentBaseFile = ClientCore + "/Components/AppComponentBase.cs";
    public const string AppPageBaseFile = ClientCore + "/Components/Pages/AppPageBase.cs";
    public const string AppPageDataFile = ClientCore + "/Components/Common/AppPageData.razor";
    public const string AppPageDataCodeFile = ClientCore + "/Components/Common/AppPageData.razor.cs";
    public const string AppMenuFile = ClientCore + "/Components/Layout/Header/AppMenu.razor";
    public const string AppMenuCodeFile = ClientCore + "/Components/Layout/Header/AppMenu.razor.cs";
    public const string AppMenuStylesFile = ClientCore + "/Components/Layout/Header/AppMenu.razor.scss";
    public const string SignOutDialogFile = ClientCore + "/Components/Layout/Header/SignOutConfirmDialog.razor";
    public const string NavItemsFile = ClientCore + "/Components/Layout/MainLayout.razor";
    public const string NavBarFile = ClientCore + "/Components/Layout/NavBar.razor";
    public const string NavBarStylesFile = ClientCore + "/Components/Layout/NavBar.razor.scss";
    public const string AppBitParamsFile = ClientCore + "/Components/AppBitParams.razor.cs";
    public const string AppScssFile = ClientCore + "/Styles/app.scss";
    public const string CssVariablesFile = ClientCore + "/Styles/abstracts/_bit-css-variables.scss";
    public const string MediaQueriesFile = ClientCore + "/Styles/abstracts/_media-queries.scss";
    public const string ClientCoreProjectFile = ClientCore + "/Boilerplate.Client.Core.csproj";
    public const string PageUrlsFile = "src/Shared/PageUrls.cs";
    public const string PageUrlsIdentityFile = "src/Shared/PageUrls.Identity.cs";
    public const string PageUrlsSettingsFile = "src/Shared/PageUrls.SettingsSections.cs";
    public const string PageUrlsPagesFile = "src/Shared/PageUrls.Pages.cs";
    public const string NoIndexFile = "src/Shared/Infrastructure/Attributes/NoIndexAttribute.cs";
    public const string NotInSitemapFile = "src/Shared/Infrastructure/Attributes/NotInSitemapAttribute.cs";
    public const string AppRazorFile = "src/Server/Boilerplate.Server.Web/Components/App.razor";
    public const string ServerWebExtensionsFile = "src/Server/Boilerplate.Server.Web/Infrastructure/Extensions/WebApplicationExtensions.cs";
    public const string ChromeShellFile = "src/Workbench/Components/Chrome/ChromeShell.razor";
    public const string ChromeShellCodeFile = "src/Workbench/Components/Chrome/ChromeShell.razor.cs";
    public const string MauiAboutFile = "src/Client/Boilerplate.Client.Maui/Components/Pages/AboutPage.razor.cs";
    public const string WindowsAboutFile = "src/Client/Boilerplate.Client.Windows/Components/Pages/AboutPage.razor.cs";
    public const string WebAboutFile = "src/Client/Boilerplate.Client.Web/Components/Pages/AboutPage.razor.cs";
    public const string MauiProjectFile = "src/Client/Boilerplate.Client.Maui/Boilerplate.Client.Maui.csproj";
    public const string WindowsProjectFile = "src/Client/Boilerplate.Client.Windows/Boilerplate.Client.Windows.csproj";
    public const string WebProjectFile = "src/Client/Boilerplate.Client.Web/Boilerplate.Client.Web.csproj";
    //#if (brouter == true)
    public const string BrouterLifecyclesFile = ClientCore + "/Components/Pages/AppPageBase.BrouterLifecycles.cs";
    public const string AppRoutesFile = ClientCore + "/Components/AppRoutes.razor";
    //#endif

    public static readonly GuideExcerpt LifecycleWrapper = new(AppComponentBaseFile, """
        protected sealed override async Task OnInitializedAsync()
        {
            try
            {
                await base.OnInitializedAsync();
                await OnInitAsync();
            }
            catch (Exception exp)
            {
                HandleException(exp);
            }
        }

        /// A safer alternative to `OnInitializedAsync` that catches and handles all exceptions internally,
        /// preventing them from triggering the application's error boundary.
        protected virtual Task OnInitAsync()
        {
            return Task.CompletedTask;
        }
        """, [1, 6, 10, 16]);

    public static readonly GuideExcerpt CancellationToken = new(AppComponentBaseFile, """
        protected CancellationToken CurrentCancellationToken
        {
            get
            {
                if (cts == null)
                    throw new OperationCanceledException("Component already disposed.");
                cts.Token.ThrowIfCancellationRequested();
                return cts.Token;
            }
        }

        protected bool InPrerenderSession => AppPlatform.IsBlazorHybrid is false && RendererInfo.IsInteractive is false;
        """, [1, 12]);

    public static readonly GuideExcerpt CultureCheck = new(AppPageBaseFile, """
        public abstract partial class AppPageBase : AppComponentBase
        {
            [Parameter] public string? culture { get; set; }

            protected override async Task OnParamsSetAsync()
            {
                await base.OnParamsSetAsync();

                if (InPrerenderSession) return;

                if (string.IsNullOrWhiteSpace(culture)) return;

                if (CultureInfoManager.InvariantGlobalization || CultureInfoManager.SupportedCultures.Any(sc => string.Equals(sc.Culture.Name, culture, StringComparison.InvariantCultureIgnoreCase)) is false)
                {
                    // Because Blazor router doesn't support regex, the '/{culture?}/' captures some irrelevant routes
                    // such as non existing routes like /some-invalid-url, we need to make sure that the first segment of the route is a valid culture name.
                    NavigationManager.NavigateTo($"{PageUrls.NotFound}?url={Uri.EscapeDataString(NavigationManager.GetRelativePath())}", replace: true);
                }
            }
        }
        """, [3, 13, 17]);

    public static readonly GuideExcerpt PageUrlsCode = new(PageUrlsFile, """
        public static partial class PageUrls
        {
            [Description("Home page.")]
            public const string Home = "/";

            [NoIndex]
            public const string NotFound = "/not-found";

            [Description("Legal terms, conditions and end-user license agreement.")]
            public const string Terms = "/terms";

            [Description("User settings hub (profile, account, two-factor authentication and sessions). Requires sign-in.")]
            public const string Settings = "/settings";

            [Description("Information about the application.")]
            public const string About = "/about";
            // ...
        }
        """, [1, 3, 6, 16]);

    public static readonly GuideExcerpt NavigateInCode = new(AppMenuCodeFile, """
        NavigationManager.NavigateTo($"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");
        """, []);

    public static readonly GuideExcerpt NavigateInMarkup = new(AppMenuFile, """
        <BitActionButton IconName="@BitIconName.Contact" Href="@($"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}")" FullWidth OnClick="CloseMenu">
        """, []);

    public static readonly GuideExcerpt NoIndexUse = new(PageUrlsIdentityFile, """
        [Description("Set a new password using a reset code.")]
        [NoIndex]
        public const string ResetPassword = "/reset-password";

        [Description("Sign in to your account.")]
        [NotInSitemap]
        public const string SignIn = "/sign-in";
        """, [2, 6]);

    public static readonly GuideExcerpt PageHead = new(AppPageDataFile, """
        <PageTitle>@(PageTitle ?? Title)</PageTitle>

        <SectionContent SectionName="@HeadSectionName">
            <meta name="description" content="@MetaDescription" />
            <link rel="canonical" href="@CanonicalUrl" />
            @if (NoIndex)
            {
                <meta name="robots" content="noindex" />
            }
            <meta property="og:type" content="@OpenGraphType" />
            <meta property="og:site_name" content="Boilerplate" />
            <meta property="og:title" content="@(PageTitle ?? Title)" />
            <meta property="og:description" content="@MetaDescription" />
            <meta property="og:image" content="@ShareImageUrl" />
            <meta property="og:url" content="@CanonicalUrl" />
            <meta name="twitter:card" content="@(Image is null ? "summary" : "summary_large_image")" />
            @Head
        </SectionContent>
        """, [1, 4, 5, 8, 17]);

    public static readonly GuideExcerpt NoIndexHeader = new(ServerWebExtensionsFile, """
        app.Use(async (context, next) =>
        {
            if (context.IsBlazorPageContext() && PageUrls.IsNoIndex(context.Request.GetUri()))
            {
                context.Response.Headers["X-Robots-Tag"] = "noindex";
            }

            await next(context);
        });
        """, [3, 5]);

    public static readonly GuideExcerpt NavPanelItem = new(NavItemsFile, """
        <AppNavItem Text="@localizer[nameof(AppStrings.About)]" IconName="@BitIconName.Info" Url="@PageUrls.About" />

        <AppNavGroup Text="@localizer[nameof(AppStrings.Management)]" IconName="@BitIconName.SettingsSecure">
            <AuthorizeView Policy="@AppFeatures.Management.Users_View">
                <AppNavItem Text="@localizer[nameof(AppStrings.Users)]" IconName="@BitIconName.SecurityGroup" Url="@PageUrls.Users" />
            </AuthorizeView>
        </AppNavGroup>
        """, [3, 4, 5]);

    public static readonly GuideExcerpt NavBarOption = new(NavBarFile, """
        <BitNavBar FullWidth TItem="BitNavBarOption">
            <BitNavBarOption Text="@Localizer[nameof(AppStrings.Home)]" IconName="@BitIconName.Home" Url="@UrlOf(PageUrls.Home)" AdditionalUrls="@AddressesOf(PageUrls.Home)" />
            @* ... *@
            <BitNavBarOption Text="@Localizer[nameof(AppStrings.Terms)]" IconName="@BitIconName.EntityExtraction" Url="@UrlOf(PageUrls.Terms)" AdditionalUrls="@AddressesOf(PageUrls.Terms)" />
        </BitNavBar>
        """, [4]);

    public static readonly GuideExcerpt NavBarStyles = new(NavBarStylesFile, """
        section {
            // ...
            position: fixed;
            bottom: $bit-env-inset-bottom;
            z-index: $bit-zindex-base;
            max-width: $bit-env-width-available;
            background-color: $bit-color-background-primary;
            border-top: 1px solid $bit-color-border-tertiary;

            @include gt-sm {
                display: none;
            }
        }
        """, [4, 5, 6, 7, 8, 10, 11]);

    public static readonly GuideExcerpt AppScss = new(AppScssFile, """
        @import '../Styles/abstracts/_media-queries.scss';
        @import '../Styles/abstracts/_bit-css-variables.scss';

        // ...

        * {
            box-sizing: border-box;
            font-family: $bit-typography-font-family;
            // ...
        }

        html, body, #app-container {
            margin: 0;
            padding: 0;
            width: 100%;
            height: 100%;
            overflow: auto;
            // ...
        }

        h1, h2, h3, h4, h5 {
            margin: 0;
        }

        // ...

        .max-width {
            width: min(25rem, 100%);
        }
        """, [6, 8, 12, 21, 27]);

    public static readonly GuideExcerpt SassBuild = new(ClientCoreProjectFile, """
        <Target Name="BuildCssFiles">
            <Exec Command="node_modules/.bin/sass Components:Components Styles/app.scss:wwwroot/styles/app.css --style compressed --silence-deprecation=import --update --color" ... />
        </Target>
        """, [2]);

    public static readonly GuideExcerpt CssVariables = new(CssVariablesFile, """
        $bit-color-primary: var(--bit-clr-pri);
        $bit-color-primary-hover: var(--bit-clr-pri-hover);

        $bit-color-foreground-primary: var(--bit-clr-fg-pri);
        $bit-color-foreground-secondary: var(--bit-clr-fg-sec);

        $bit-color-background-primary: var(--bit-clr-bg-pri);
        $bit-color-background-secondary: var(--bit-clr-bg-sec);

        $bit-color-border-tertiary: var(--bit-clr-brd-ter);

        $bit-color-success: var(--bit-clr-suc);
        $bit-color-error: var(--bit-clr-err);

        $bit-env-height-available: var(--bit-env-height-avl);
        $bit-env-inset-bottom: var(--bit-env-inset-bottom);
        """, []);

    public static readonly GuideExcerpt ParameterColor = new(ClientCore + "/Components/Pages/Management/OAuthClientsPage.razor", """
        <BitText Typography="BitTypography.Body1" Color="BitColor.SecondaryForeground">
            @Localizer[nameof(AppStrings.OAuthClientsSubtitle)]
        </BitText>
        """, [1]);

    public static readonly GuideExcerpt StylesBag = new(SignOutDialogFile, """
        <BitDialog Blocking
                   @bind-IsOpen="IsOpen"
                   OnOk="WrapHandled(SignOut)"
                   Styles="@(new() { OkButton = "width:100%", CancelButton = "width:100%" })">
        """, [4]);

    public static readonly GuideExcerpt ClassesBag = new(AppMenuFile, """
        <BitDropMenu Transparent @bind-IsOpen="isOpen" Responsive LazyRender
                     Width="20rem"
                     Classes="@(new() { Callout = "app-menu-callout" })">
        """, [3]);

    public static readonly GuideExcerpt ClassesBagStyles = new(AppMenuStylesFile, """
        ::deep {
            .app-menu-callout {
                @include lt-sm {
                    box-shadow: none;
                    width: min(20rem, 75vw);
                    top: $bit-env-inset-top !important;
                }
            }
        }
        """, [1, 2]);

    public static readonly GuideExcerpt BitParams = new(AppBitParamsFile, """
        parameters =
        [
            new BitDeferredParams(BitOtpInputParams.ParamName, () => new BitOtpInputParams
            {
                Length = 6,
                NormalizeDigits = true,
                Size = BitSize.Large,
                // ...
            }),
            new BitDeferredParams(BitNavParams.ParamName, () => new BitNavParams { Accent = BitColor.SecondaryBackground }),
            // ...
        ];
        """, [3, 5, 10]);

    public static readonly GuideExcerpt MauiAbout = new(MauiAboutFile, """
        protected override async Task OnInitAsync()
        {
            await base.OnInitAsync();

            // You have direct access to the Android, iOS, macOS, Windows and Linux (GTK) SDK features along with the ability to
            // call third-party Java, Kotlin, Swift, and Objective-C libraries.
            appName = AppInfo.Name;
            webView = telemetryContext.WebView!;
            platform = telemetryContext.Platform!;
            oem = DeviceInfo.Current.Manufacturer;
            // ...
        }
        """, [7, 10]);

    public static readonly GuideExcerpt WindowsAbout = new(WindowsAboutFile, """
        var asm = typeof(AboutPage).Assembly;
        appName = asm.GetCustomAttribute<AssemblyTitleAttribute>()!.Title;
        // ...
        signer = Environment.ProcessPath is { } processPath ? WindowsCodeSignature.GetVerifiedSigner(processPath) : null;
        """, [2, 4]);

    public static readonly GuideExcerpt WebAbout = new(WebAboutFile, """
        if (InPrerenderSession)
        {
            showAcknowledgements = true;
        }
        else
        {
            var userAgentData = await userAgent.Extract();
            oem = userAgentData.Manufacturer;
            // ...
        }
        """, [1, 7]);

    public static readonly GuideExcerpt PlatformSass = new(WebProjectFile, """
        <Target Name="BeforeBuildTasks" BeforeTargets="ResolveScopedCssInputs" Condition=" '$(DesignTimeBuild)' != 'true' ">
            <CallTarget Targets="BuildCssFiles" />
            <ItemGroup>
                <Content Include="**\*.razor.css" Exclude="@(Content);@(None);bin\**;obj\**" />
            </ItemGroup>
        </Target>

        <Target Name="BuildCssFiles">
            <Exec Command="../Boilerplate.Client.Core/node_modules/.bin/sass Components:Components --style compressed --silence-deprecation=import --update --color" ... />
        </Target>
        """, [1, 9]);

    //#if (brouter == true)
    public static readonly GuideExcerpt KeepAlive = new(BrouterLifecyclesFile, """
        protected virtual async ValueTask OnActivated(BrouterRouteActivation activation) { }
        protected virtual async ValueTask OnDeactivating(BrouterRouteDeactivatingContext context) { }
        protected virtual async ValueTask OnDeactivated(BrouterRouteDeactivation deactivation) { }
        protected virtual async ValueTask OnRenavigating(BrouterRouteRenavigatingContext context) { }
        protected virtual async ValueTask OnRenavigated(BrouterRouteRenavigation renavigation) { }
        """, []);
    //#endif

    /// <summary>The lifecycle methods of Blazor's ComponentBase and what a component of the project overrides instead.</summary>
    public static readonly string[][] Lifecycle =
    [
        ["`OnInitialized` / `OnInitializedAsync`", "`OnInitAsync`", "sealed: overriding them doesn't compile"],
        ["`OnParametersSetAsync`", "`OnParamsSetAsync`", "sealed: overriding it doesn't compile"],
        ["`OnAfterRenderAsync(firstRender)`", "`OnAfterFirstRenderAsync`", "runs once, after the first render"]
    ];

    /// <summary>What every component that inherits AppComponentBase has without injecting it.</summary>
    public static readonly string[][] Inherited =
    [
        ["`NavigationManager`", "go to another page"],
        ["`Localizer`", "the app's texts in the user's language"],
        ["`ExceptionHandler`", "show and log an error the way the app does"],
        ["`SnackBarService`", "a short message at the edge of the screen"],
        ["`AuthManager`, `AuthenticationStateTask`", "the signed-in user, sign in and out"],
        ["`AuthorizationService`", "check a policy in code"],
        ["`PubSubService`", "messages between components that don't know each other"],
        ["`StorageService`, `JSRuntime`, `Configuration`, `TimeProvider`, `TimeZoneService`, `TelemetryContext`, `AbsoluteServerAddress`, `JsonSerializerOptions`", "the rest, ready when needed"]
    ];

    /// <summary>The parameters a page gives AppPageData and where each shows.</summary>
    public static readonly string[][] PageDataParameters =
    [
        ["`Title`", "the app's header; the tab and the shared link too when there is no `PageTitle`"],
        ["`PageTitle`", "the browser tab (`<title>`) and `og:title`"],
        ["`SubTitle`, `ShowGoBackButton`", "under the title in the header, and its back button"],
        ["`Description`", "`<meta name=\"description\">` and `og:description`; the app-wide `DescriptionMetaTagValue` when unset"],
        ["`Image`", "`og:image`, an absolute url, with the large `twitter:card`; the app's icon, in the small card, when unset"],
        //#if (module == "Sales")
        ["`OpenGraphType`", "`og:type`: `website` unless the page sets it, as `ProductPage` does with `product`"],
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`OpenGraphType`", "`og:type`: `website` unless the page sets it"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        ["`Head`", "anything else for the head, such as a JSON-LD schema"]
    ];

    /// <summary>What each kind of page gets from search engines' point of view.</summary>
    public static readonly string[][] Indexing =
    [
        ["`[NoIndex]` on its `PageUrls` constant", "told not to: a `noindex` meta tag and an `X-Robots-Tag: noindex` header", "left out"],
        ["`[NotInSitemap]` on its constant", "may index it", "left out"],
        ["behind `[Authorize]`, or with a route parameter", "may index it", "left out"],
        ["any other page", "may index it", "listed: sitemap.xml under each culture's url, llms.txt when it has a `[Description]`"]
    ];

    /// <summary>The breakpoints of _media-queries.scss.</summary>
    public static readonly string[][] Breakpoints =
    [
        ["`lt-sm`", "under 600px: phones"],
        ["`lt-md`", "under 960px: phones and small tablets"],
        ["`gt-sm`", "960px and wider"],
        ["`xs`, `sm`, `md`, `lg`, `xl`, `xxl`", "one band each: 600, 960, 1280, 1920 and 2560px are where they meet"]
    ];

    /// <summary>The AboutPage each app has of its own, and what it reads.</summary>
    public static readonly string[][] AboutPages =
    [
        ["`Client.Maui` (Android, iOS, macOS, Windows, and Linux through Client.Linux)", "MAUI's `AppInfo` and `DeviceInfo`, the WebView, Android's version code"],
        ["`Client.Windows` (the Windows Forms app)", "the assembly's title and the signer of the running exe"],
        ["`Client.Web`", "the browser's user agent through bit Butil; nothing while pre-rendering, where the only device is the server"]
    ];

    //#if (module == "Admin")
    public const string PageName = "ProductsPage";
    public const string PageFolder = ClientCore + "/Components/Pages/Products";
    public const string ScopedClass = "products-grid";
    public const string ScopedChild = "BitDataGrid";
    public const string ScopedWrapper = ".grid-container";
    public const string UsedComponents = "`BitButton`, `BitSearchBox`, `BitStack` and `BitDataGrid`";

    public static readonly GuideExcerpt Markup = new(PageFolder + "/ProductsPage.razor", """
        @attribute [Route(PageUrls.Products)]
        @attribute [Route("{culture?}" + PageUrls.Products)]
        @attribute [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
        @inherits AppPageBase

        <AppPageData Title="@Localizer[nameof(AppStrings.Products)]"
                     PageTitle="@Localizer[nameof(AppStrings.ProductsPageTitle)]" />

        <BitMediaQuery ScreenQuery="BitScreenQuery.LtSm" OnChange="isMatched => isSmallScreen = isMatched" />

        <section>
            <BitButton IconName="@BitIconName.Add" OnClick="WrapHandled(CreateProduct)">
                @Localizer[nameof(AppStrings.AddProduct)]
            </BitButton>
            <BitSearchBox OnSearch="HandleOnSearch" Style="@($"width:{(isSmallScreen ? 100 : 50)}%")" />
            <div class="grid-container">
                <BitDataGrid @ref="dataGrid" TItem="ProductDto" Class="products-grid"
                             OnRead="LoadProducts" Loading="isLoading">
                    @* columns *@
                </BitDataGrid>
            </div>
        </section>
        """, [1, 2, 4, 6, 12, 17, 18]);

    public static readonly GuideExcerpt Code = new(PageFolder + "/ProductsPage.razor.cs", """
        namespace Boilerplate.Client.Core.Components.Pages.Products;

        public partial class ProductsPage
        {
            private bool isLoading;
            private bool isSmallScreen;
            private BitDataGrid<ProductDto>? dataGrid;

            [AutoInject] IProductController productController = default!;

            private async Task<BitDataGridReadResult<ProductDto>> LoadProducts(BitDataGridReadRequest req)
            {
                // ... an OData query from the grid's paging, sorting and filters
                var queriedRequest = productController.WithQuery(query.ToString());
                var data = await (string.IsNullOrWhiteSpace(req.Search)
                            ? queriedRequest.GetProducts(req.CancellationToken)
                            : queriedRequest.SearchProducts(req.Search, req.CancellationToken));

                return new BitDataGridReadResult<ProductDto>(data!.Items!, (int)data!.TotalCount);
            }

            private async Task CreateProduct()
            {
                NavigationManager.NavigateTo(PageUrls.AddOrEditProduct);
            }

            private async Task DeleteProduct()
            {
                // ...
                await productController.Delete(deletingProduct.Id, deletingProduct.Version, CurrentCancellationToken);
            }
        }
        """, [3, 9, 24, 30]);

    public static readonly GuideExcerpt Styles = new(PageFolder + "/ProductsPage.razor.scss", """
        @import '../../../Styles/abstracts/_media-queries.scss';
        @import '../../../Styles/abstracts/_bit-css-variables.scss';

        section {
            width: 100%;
        }

        .grid-container {
            overflow: auto;
            height: calc(#{$bit-env-height-available} - 12.1rem);

            @include lt-md {
                height: calc(#{$bit-env-height-available} - 17rem);
            }

            @include lt-sm {
                height: calc(#{$bit-env-height-available} - 16rem);
            }
        }

        ::deep .products-grid {
            width: 100%;
        }
        """, [1, 2, 10, 12, 21]);

    public const string CodeNotes = "`isSmallScreen` and `isLoading` are fields of the code-behind that the markup reads; `CreateProduct`, `LoadProducts` and `HandleOnSearch` are its methods. `IProductController` comes from `[AutoInject]`, while `NavigationManager` and `CurrentCancellationToken` come from the base class (stop 2).";

    public const string NavigateNote = "Admin's pages do the same with a parameter: the edit button of a product row is `Href=\"@($\"{PageUrls.AddOrEditProduct}/{product.Id}\")\"`, and Add is `NavigationManager.NavigateTo(PageUrls.AddOrEditProduct)`.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string PageName = "OAuthClientsPage";
    public const string PageFolder = ClientCore + "/Components/Pages/Management";
    public const string ScopedClass = "clients-list";
    public const string ScopedChild = "BitStack";
    public const string ScopedWrapper = "section";
    public const string UsedComponents = "`BitButton`, `BitStack` and `BitRollingSquareLoading`";

    public static readonly GuideExcerpt Markup = new(PageFolder + "/OAuthClientsPage.razor", """
        @attribute [Route(PageUrls.OAuthClients)]
        @attribute [Route("{culture?}" + PageUrls.OAuthClients)]
        @attribute [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
        @attribute [Authorize(Policy = AppFeatures.System.OAuthClients_Manage)]
        @inherits AppPageBase

        <AppPageData Title="@Localizer[nameof(AppStrings.OAuthClients)]"
                     PageTitle="@Localizer[nameof(AppStrings.OAuthClientsPageTitle)]" />

        <section>
            <BitButton AutoLoading IconOnly
                       IconName="@BitIconName.Refresh"
                       Disabled="isLoading"
                       OnClick="WrapHandled(LoadClients)" />

            @if (isLoading)
            {
                <BitRollingSquareLoading Size="BitSize.Small" />
            }
            else
            {
                <BitStack FillContent Gap="1rem" Class="clients-list">
                    @* a card per client *@
                </BitStack>
            }
        </section>
        """, [1, 2, 5, 7, 13, 22]);

    public static readonly GuideExcerpt Code = new(PageFolder + "/OAuthClientsPage.razor.cs", """
        namespace Boilerplate.Client.Core.Components.Pages.Management;

        public partial class OAuthClientsPage
        {
            [AutoInject] private IOAuthClientManagementController oauthClientManagementController = default!;

            private bool isLoading = true;
            private List<OAuthClientDto> clients = [];

            protected override async Task OnInitAsync()
            {
                await LoadClients();

                await base.OnInitAsync();
            }

            private async Task LoadClients()
            {
                isLoading = true;

                try
                {
                    clients = await oauthClientManagementController.GetAllClients(CurrentCancellationToken);
                }
                finally
                {
                    isLoading = false;
                }
            }
        }
        """, [3, 5, 10, 23]);

    public static readonly GuideExcerpt Styles = new(PageFolder + "/OAuthClientsPage.razor.scss", """
        @import '../../../Styles/abstracts/_bit-css-variables.scss';

        section {
            width: 100%;
        }

        ::deep {
            .clients-list {
                max-width: 60rem;
            }

            .empty-state {
                max-width: 32rem;
            }
        }
        """, [1, 3, 7, 8]);

    public const string CodeNotes = "`isLoading` and `clients` are fields of the code-behind that the markup reads; `LoadClients` is its method. `IOAuthClientManagementController` comes from `[AutoInject]`, while `CurrentCancellationToken` comes from the base class (stop 2).";

    public const string NavigateNote = "A route with a parameter is built the same way: `$\"{PageUrls.SignIn}?return-url={Uri.EscapeDataString(returnUrl)}\"` is how `RedirectToSignIn` sends a signed-out user to sign in.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(Markup.File),
        new(Code.File),
        new(Styles.File),
        new(AppComponentBaseFile),
        new(AppPageBaseFile),
        //#if (brouter == true)
        new(BrouterLifecyclesFile),
        new(AppRoutesFile),
        //#endif
        new(PageUrlsFile),
        new(PageUrlsIdentityFile),
        new(PageUrlsSettingsFile),
        new(PageUrlsPagesFile),
        new(NoIndexFile),
        new(NotInSitemapFile),
        new(AppPageDataFile),
        new(AppPageDataCodeFile),
        new(AppRazorFile),
        new(ServerWebExtensionsFile),
        new(NavItemsFile),
        new(NavBarFile),
        new(NavBarStylesFile),
        new(ChromeShellFile),
        new(ChromeShellCodeFile),
        new(AppScssFile),
        new(CssVariablesFile),
        new(MediaQueriesFile),
        new(ClientCoreProjectFile),
        new(SignOutDialogFile),
        new(AppMenuFile),
        new(AppMenuStylesFile),
        new(AppBitParamsFile),
        new(MauiAboutFile),
        new(WindowsAboutFile),
        new(WebAboutFile),
        new(MauiProjectFile),
        new(WindowsProjectFile),
        new(WebProjectFile),
        new("bit BlazorUI's documentation", "https://blazorui.bitplatform.dev")
    ];
}
