//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Testing;

/// <summary>A kind of test the project ships an example of, and which layers of the app it runs for real.</summary>
public sealed record TestingKind(string Name, string Example, string Category, bool[] Real);

/// <summary>A host the test server starts: its name, where it listens and what lives in it.</summary>
public sealed record TestingHost(string Name, string Address, string Holds);

/// <summary>A step of a test run, from the first test to the last.</summary>
public sealed record TestingStep(string IconName, string Title, string Note);

/// <summary>What a run of every test starts, next to what a run of the FastTest category alone does.</summary>
public sealed record TestingRunCost(string What, string Full, string Fast);

/// <summary>
/// What the Automated testing board shows, read from the test project it points at. The excerpts are the project's code,
/// trimmed to the lines a block is about.
/// </summary>
public static class TestingFacts
{
    public const string CsprojFile = "src/Tests/Boilerplate.Tests.csproj";
    public const string MSTestSettingsFile = "src/Tests/MSTestSettings.cs";
    public const string RunSettingsFile = "src/Tests/.runsettings";
    public const string AssemblyInitializerFile = "src/Tests/Infrastructure/TestsAssemblyInitializer.cs";
    public const string AppTestServerFile = "src/Tests/Infrastructure/AppTestServer.cs";
    public const string AppClientFile = "src/Tests/Infrastructure/AppClient.cs";
    public const string AppPageTestFile = "src/Tests/Infrastructure/AppPageTest.cs";
    public const string TestServicesFile = "src/Tests/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs";
    public const string TestServiceCollectionFile = "src/Tests/Infrastructure/Extensions/TestServiceCollectionExtensions.cs";
    public const string VideoFile = "src/Tests/Infrastructure/Extensions/PlaywrightVideoRecordingExtensions.cs";
    public const string StorageFile = "src/Tests/Infrastructure/Services/TestStorageService.cs";
    public const string TokenProviderFile = "src/Tests/Infrastructure/Services/TestAuthTokenProvider.cs";
    public const string TestUserFile = "src/Tests/Infrastructure/TestUser.cs";
    public const string UnitExampleFile = "src/Tests/Features/Identity/RedirectsStayOnTheAppsOriginsTests.cs";
    public const string RuleExampleFile = "src/Tests/Features/Culture/SupportedCulturesInMainActivityTests.cs";
    public const string FastExampleFile = "src/Tests/Features/Configuration/SettingsFilesHoldNoSecretsTests.cs";
    public const string BunitExampleFile = "src/Tests/Features/Identity/AccountSectionOpensOnTheLinksTabTests.cs";
    public const string IntegrationExampleFile = "src/Tests/Features/Identity/UserEnumerationTests.cs";
    public const string PlaywrightExampleFile = "src/Tests/Features/Identity/TwoFactorSignInInTheBrowserTests.cs";
    public const string LayoutTestFile = "src/Tests/Features/Layout/LifelinesSurviveTheLayoutTests.cs";
    public const string TestDataFile = "src/Tests/Features/Identity/TestData.cs";
    public const string UserConfigurationFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Configurations/UserConfiguration.cs";
    public const string CiFile = ".github/workflows/ci.yml";
    public const string WriteTestsSkillFile = ".github/agents/write-tests.agent.md";

    /// <summary>The layers of the app, top to bottom, that <see cref="Kinds"/> marks as real or not.</summary>
    public static readonly string[] Layers =
    [
        "A real browser",
        "The page's components",
        "The app's api clients and handlers",
        "The server: middleware, controllers",
        "The database"
    ];

    /// <summary>The example of each kind, from the fastest to the closest to what a user does.</summary>
    public static readonly TestingKind[] Kinds =
    [
        new("Unit", "RedirectsStayOnTheAppsOriginsTests", "FastTest", [false, false, false, false, false]),
        new("bUnit", "AccountSectionOpensOnTheLinksTabTests", "FastTest", [false, true, false, false, false]),
        new("Integration", "UserEnumerationTests", "", [false, false, true, true, true]),
        new("Playwright", "TwoFactorSignInInTheBrowserTests", "UITest", [true, true, true, true, true])
    ];

    //#if (aspire == true)
    public static readonly TestingStep[] Run =
    [
        new(BitIconName.Rocket, "Aspire starts the containers", "when the first test builds a server"),
        new(BitIconName.Code, "Connection strings become variables", "ConnectionStrings__<name>"),
        new(BitIconName.Database, "One test server migrates the database", "once, before that test goes on"),
        new(BitIconName.Server, "Each test starts its own server", "on a port of its own"),
        new(BitIconName.Delete, "Aspire stops", "after the last test")
    ];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly TestingStep[] Run =
    [
        new(BitIconName.Settings, "Connection strings come from appsettings", "the server's own files"),
        new(BitIconName.Database, "One test server migrates the database", "once, when the first test builds a server"),
        new(BitIconName.Server, "Each test starts its own server", "on a port of its own")
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly TestingRunCost[] RunCosts =
    [
        //#if (aspire == true)
        new("Containers", "started by Aspire, once", "none"),
        //#endif
        new("The database", "migrated, once", "untouched"),
        new("Test servers", "one per test", "none"),
        new("Browsers", "one per UI test", "none"),
        new("It takes", "minutes", "seconds")
    ];

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly TestingHost[] Hosts =
    [
        new("WebApp", "WebAppAddress, localhost", "Server.Web: pages, pre-rendering, the app's own services. Forwards /api and /hangfire to ApiApp."),
        new("ApiApp", "ApiAppAddress, 127.0.0.1", "Server.Api: controllers, AppDbContext, Hangfire, the captured e-mails.")
    ];

    public const string HostsText = "The api stands alone, so `ApiApp` is a host of its own next to `WebApp`, on its own address, as when the two are deployed. An `AppClient`'s HttpClient calls `WebAppAddress`, and `WebApp` forwards `/api` and `/hangfire` to `ApiApp` through YARP; everything else Server.Api serves, such as its health checks, is only on `ApiAppAddress`. The two addresses differ in their host name, not only their port, because cookies ignore the port: under one name the api's cookies would reach the web app too.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public static readonly TestingHost[] Hosts =
    [
        new("WebApp = ApiApp", "WebAppAddress = ApiAppAddress, localhost", "Server.Web with the api inside: pages, pre-rendering, controllers, AppDbContext, Hangfire, the captured e-mails.")
    ];

    public const string HostsText = "The api is integrated into Server.Web, so `ApiApp` is `WebApp` itself and `ApiAppAddress` is `WebAppAddress`. All three service lambdas run on that one host, in the order they are declared: `configureTestServices`, then `configureTestWebAppServices`, then `configureTestApiAppServices`.";
    //#endif

    public static readonly GuideExcerpt Parallel = new(MSTestSettingsFile, """
        [assembly: Parallelize(Scope = ExecutionScope.MethodLevel, Workers = 3)]
        """, []);

    //#if (aspire == true)
    public static readonly GuideExcerpt SharedStart = new(AssemblyInitializerFile, """
        private static readonly Lazy<Task> start = new(() => Task.Run(Start));

        internal static void EnsureStarted() => start.Value.GetAwaiter().GetResult();

        private static async Task Start()
        {
            await RunAspireHost(CancellationToken.None);

            await using var testServer = new AppTestServer { WaitsForSharedStart = false };

            await testServer.Build().Start(CancellationToken.None);

            await InitializeDatabase(testServer);
            // ...
        }

        // AppTestServer.Build, before it builds the app
        if (WaitsForSharedStart)
        {
            TestsAssemblyInitializer.EnsureStarted();
        }

        // RunAspireHost: the AppHost without its projects...
        foreach (var res in aspireAppBuilder.Resources.Where(r => r is ProjectResource or IResourceWithParent<ProjectResource>).ToList())
            aspireAppBuilder.Resources.Remove(res);

        // ...and each connection string it hands out becomes an environment variable.
        Environment.SetEnvironmentVariable($"ConnectionStrings__{connectionString.Name}", await app.GetConnectionStringAsync(connectionString.Name, cancellationToken));
        """, [1, 3, 7, 13, 20, 24, 28]);
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt SharedStart = new(AssemblyInitializerFile, """
        private static readonly Lazy<Task> start = new(() => Task.Run(Start));

        internal static void EnsureStarted() => start.Value.GetAwaiter().GetResult();

        private static async Task Start()
        {
            await using var testServer = new AppTestServer { WaitsForSharedStart = false };

            await testServer.Build().Start(CancellationToken.None);

            await InitializeDatabase(testServer);
            // ...
        }

        // AppTestServer.Build, before it builds the app
        if (WaitsForSharedStart)
        {
            TestsAssemblyInitializer.EnsureStarted();
        }
        """, [1, 3, 11, 18]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt InitializeDatabase = new(AssemblyInitializerFile, """
        private static async Task InitializeDatabase(AppTestServer testServer)
        {
            if (testServer.ApiApp.Environment.IsDevelopment())
            {
                await using var scope = testServer.ApiApp.Services.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                // ...
                await dbContext.Database.MigrateAsync();
            }
        }
        """, [3, 8]);

    public static readonly GuideExcerpt Build = new(AppTestServerFile, """
        public AppTestServer Build(Action<IServiceCollection>? configureTestServices = null,
            Action<IServiceCollection>? configureTestWebAppServices = null,
            Action<IServiceCollection>? configureTestApiAppServices = null,
            Action<ConfigurationManager>? configureTestConfiguration = null,
            Action<IEndpointRouteBuilder>? configureTestEndpoints = null)

        public async Task Start(CancellationToken cancellationToken)
        """, [1, 2, 3, 4, 5, 7]);

    public static readonly GuideExcerpt TestServices = new(TestServicesFile, """
        public void AddTestApiProjectServices()
        {
            // Capture every identity e-mail in-process instead of rendering and delivering it.
            services.AddSingleton<EmailCaptureStore>();
            services.RemoveAll<IdentityEmailService>();
            services.AddScoped<IdentityEmailService, TestIdentityEmailService>();

            services.AddHangfire((sp, hangfireConfiguration) =>
            {
                storage = hangfireConfiguration.UseEFCoreStorage(optionsBuilder =>
                {
                    var keepAliveConnection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source=BoilerplateJobs-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;");
                    // ...
        """, [4, 5, 6, 12]);

    public static readonly GuideExcerpt WaitHelpers = new(AppTestServerFile, """
        public async Task WaitForBackgroundJobsToComplete(CancellationToken cancellationToken)

        public async Task<CapturedEmail> WaitForCapturedEmail(string email, Func<CapturedEmail, bool> predicate, CancellationToken cancellationToken)
        """, []);

    public static readonly GuideExcerpt IntegrationExample = new(IntegrationExampleFile, """
        [TestClass]
        public class UserEnumerationTests
        {
            public TestContext TestContext { get; set; } = default!;

            [TestMethod]
            public async Task UserEnumeration()
            {
                var cancellationToken = TestContext.CancellationToken;

                // The app runs in this process, on its real database; the e-mails it sends are captured instead of delivered.
                await using var server = new AppTestServer();
                await server.Build(configureTestServices: services =>
                {
                    // ...
                }).Start(cancellationToken);

                // The app's own api clients, as the app calls them, with a new account of their own.
                await using var client = server.CreateAppClient();
                var identityController = client.GetController<IIdentityController>();

                var (existingEmail, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
                var unknownEmail = MagicLinkSignInUtils.NewTestEmail();

                // Asking for a password reset or a confirmation code succeeds for both addresses...
                foreach (var email in (string[])[unknownEmail, existingEmail])
                {
                    await identityController.SendResetPasswordToken(new() { Email = email }, cancellationToken);
                    await identityController.SendConfirmEmailToken(new() { Email = email }, cancellationToken);
                }

                // ...asking again right away is refused for both...
                foreach (var email in (string[])[unknownEmail, existingEmail])
                {
                    await Assert.ThrowsExactlyAsync<TooManyRequestsException>(
                        () => identityController.SendResetPasswordToken(new() { Email = email }, cancellationToken));
                }
                // ...

                // Signing up with a taken address answers like any sign-up, and its owner gets a link to sign in instead...
                await identityController.SignUp(NewSignUp(existingEmail), cancellationToken);

                var notice = await server.WaitForCapturedEmail(existingEmail, e => e.Kind is CapturedEmailKind.AccountAlreadyExists, cancellationToken);
                Assert.IsNotNull(notice.Link);
                // ...
            }
        """, [12, 13, 19, 20, 22, 28, 35, 43]);

    public static readonly GuideExcerpt AppClient = new(AppClientFile, """
        public sealed class AppClient : IAsyncDisposable
        {
            public AppTestServer Server { get; }

            public IServiceProvider Services => scope.ServiceProvider;

            public AuthManager AuthManager => Services.GetRequiredService<AuthManager>();

            public HttpClient HttpClient => field ??= Services.GetRequiredService<HttpClient>();

            public T GetController<T>()
                where T : class, IAppController
            {
                return Services.GetRequiredService<T>();
            }
            // ...
        }

        // AppTestServer.cs
        public HttpClient CreateRawHttpClient(HttpMessageHandler? handler = null)
        {
            return new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = ApiAppAddress };
        }
        """, [5, 7, 9, 11, 20]);

    public static readonly GuideExcerpt Browserless = new(TestServiceCollectionFile, """
        public IServiceCollection AddBrowserlessClientServices()
        {
            services.AddScoped<IStorageService, TestStorageService>();
            services.AddTransient<IAuthTokenProvider, TestAuthTokenProvider>();
            services.AddScoped<AccountPinCipher>();

            return services;
        }

        // AppTestServer.Build
        if (ClientBrowserContext is null)
        {
            webAppBuilder.Services.AddBrowserlessClientServices();
        }
        """, [3, 4, 11, 13]);

    public static readonly GuideExcerpt Storage = new(StorageFile, """
        public partial class TestStorageService : IStorageService
        {
            private readonly Dictionary<string, string?> tempStorage = [];
            private readonly Dictionary<string, string?> persistentStorage = [];

            public async ValueTask<bool> IsPersistent(string key)
            {
                return persistentStorage.ContainsKey(key);
            }
            // ...
        }
        """, [3, 4, 6]);

    public static readonly GuideExcerpt TestData = new(TestDataFile, """
        public partial class TestData
        {
            public const string DefaultTestEmail = "test@bitfabric.co";
            public const string DefaultTestPassword = "12345678";
            public const string DefaultTestFullName = "Boilerplate test account";
        }
        """, [3, 4, 5]);

    public static readonly GuideExcerpt Seed = new(UserConfigurationFile, """
        builder.HasData([new User
        {
            Id = Guid.Parse("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"),
            EmailConfirmed = true,
            FullName = "Boilerplate test account",
            Email = email,
            // ...
            PasswordHash = seedPasswordHash,
        }]);
        """, [1, 3, 5, 6, 8]);

    public static readonly GuideExcerpt Fake = new(TestServiceCollectionFile, """
        public IServiceCollection FakeExternalStatistics()
        {
            var statisticsController = A.Fake<IStatisticsController>();
            A.CallTo(() => statisticsController.GetNugetStats(A<string>._, A<CancellationToken>._))
                .ReturnsLazily(() => NoNugetStats());

            services.RemoveAll<IStatisticsController>();
            services.AddScoped(_ => statisticsController);

            return services;
        }

        // A test that pre-renders the home page builds its server with:
        configureTestServices: services => services.FakeExternalStatistics(),
        """, [3, 4, 7, 8, 14]);

    public static readonly GuideExcerpt PlaywrightExample = new(PlaywrightExampleFile, """
        [TestClass, TestCategory("UITest"), Retry(2)]
        public class TwoFactorSignInInTheBrowserTests : AppPageTest
        {
            [TestMethod]
            public async Task TwoFactorSignInInTheBrowser()
            {
                var cancellationToken = TestContext.CancellationToken;

                // The app runs in this process and this test's browser opens it; the e-mails it sends are captured.
                await using var server = new AppTestServer(Context);
                await server.Build().Start(cancellationToken);

                // A new account with a password, signed in on the sign-in page.
                var user = await TestUser.CreateAndSignIn(Page, server, cancellationToken);

                // She sets up an authenticator app. The test plays the app: it reads the shared key from the QR code's link.
                await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Tfa}");
                var qrCodeLink = await Page.Locator("a[href^='otpauth']").First.GetAttributeAsync("href") ?? "";
                var sharedKey = Regex.Match(qrCodeLink, "secret=([^&]+)").Groups[1].Value;

                await BitOtpInputUtils.FillOtpInputs(Page, AuthenticatorCode(sharedKey));
                await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.TwoFactorAuthenticationEnabled)).ToBeVisibleAsync();

                await SignOut();

                // Her password is no longer enough: the app asks for the authenticator's code.
                await SubmitPassword(user);
                var secondFactorStep = Page.GetByText(AppStrings.TfaPanelTitle, new() { Exact = true });
                await Expect(secondFactorStep).ToBeVisibleAsync();
                // ...
            }
        """, [1, 2, 10, 14, 17, 22, 28, 29]);

    public static readonly GuideExcerpt SignInForm = new(TestUserFile, """
        public async Task SignIn(IPage page, AppTestServer server)
        {
            await page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

            // With pre-rendering on, the form is on screen before the app listens to it, and a value typed into it then is lost.
            await page.WaitForBlazorInteractive();

            // The panel enables its send button once its model holds the address, so that button says the app, not just the DOM, has it.
            var emailAccepted = page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });

            await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(Email, until: () => emailAccepted.IsEnabledAsync());
            await page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(Password);

            await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

            await Assertions.Expect(page).ToHaveURLAsync(server.WebAppAddress.ToString());
        }
        """, [6, 9, 11]);

    public static readonly GuideExcerpt PageTest = new(AppPageTestFile, """
        public class AppPageTest : PageTest
        {
            private static readonly TimeSpan defaultTimeout = TimeSpan.FromMinutes(1);

            [TestInitialize]
            public async Task PageTimeoutSetup()
            {
                Context.SetDefaultTimeout((float)defaultTimeout.TotalMilliseconds);
                Assertions.SetDefaultExpectTimeout((float)defaultTimeout.TotalMilliseconds);

                if (AnswersConsentBanner)
                {
                    await AnswerConsentBanner(Context);
                }

                if (ClosesStatusNotices)
                {
                    await CloseStatusNotices(Context);
                }
            }
        """, [3, 8, 9, 13, 18]);

    public static readonly GuideExcerpt Video = new(AppPageTestFile, """
        public override BrowserNewContextOptions ContextOptions()
        {
            var options = base.ContextOptions();

            options.IgnoreHTTPSErrors = true;

            return TestContext.TestRunCount > 1 ? options.EnableVideoRecording(TestContext) : options;
        }

        [TestCleanup]
        public virtual async ValueTask Cleanup()
        {
            if (Context is not null)
            {
                await Context.FinalizeVideoRecording(TestContext);
            }
        }
        """, [7, 15]);

    public static readonly GuideExcerpt BunitContext = new(AppTestServerFile, """
        public BunitContext CreateBunitContext(Action<IServiceCollection>? configureServices = null)
        {
            var ctx = new BunitContext();

            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            // Share the whole server container (same as Blazor Server), except the services that only work with a
            // live Blazor circuit - bUnit already registered its own working test doubles for these.
            foreach (var descriptor in webAppBuilder!.Services)
            {
                // ...
                ctx.Services.Add(descriptor);
            }

            ctx.Services.AddScoped<IStorageService, TestStorageService>();
            configureServices?.Invoke(ctx.Services);
            ctx.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            ctx.RenderTree.Add<AppBitParams>();

            return ctx;
        }
        """, [5, 9, 12, 15, 18]);

    public static readonly GuideExcerpt BunitExample = new(BunitExampleFile, """
        [TestMethod, TestCategory("FastTest")]
        public async Task AccountSectionOpensOnTheLinksTab()
        {
            // The link a change-e-mail message carries opens the Email tab, which changes the address with its code...
            await using (var ctx = CreateContext(out var userController))
            {
                (string? Email, string? Token) changedTo = default;
                A.CallTo(() => userController.ChangeEmail(A<ChangeEmailRequestDto>._, A<CancellationToken>._))
                    .Invokes((ChangeEmailRequestDto request, CancellationToken _) => changedTo = (request.Email, request.Token));

                ctx.Services.GetRequiredService<NavigationManager>()
                   .NavigateTo($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}?email=someone%40example.com&emailToken=123456");

                ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AccountSection>());

                Assert.AreEqual(("someone@example.com", "123456"), changedTo, "The change-e-mail link didn't change the address.");
            }
            // ...
        }
        """, [1, 5, 8, 12, 14, 16]);

    public static readonly GuideExcerpt BunitWithoutServer = new(BunitExampleFile, """
        private static BunitContext CreateContext(out IUserController userController)
        {
            var ctx = new BunitContext();

            // Answers every JavaScript call with a default value, as the page needs none of them here.
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var configuration = new ConfigurationManager();
            configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
            // ...
            ctx.Services.AddClientWebProjectServices(configuration);
            // ...
            ctx.Services.AddBrowserlessClientServices();

            userController = A.Fake<IUserController>();
            ctx.Services.AddSingleton(userController);

            // Interactive, as in the browser: during pre-rendering the tab leaves the code for the interactive render.
            ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

            return ctx;
        }
        """, [6, 11, 13, 15, 16, 19]);

    public static readonly GuideExcerpt UnitExample = new(UnitExampleFile, """
        [TestClass]
        public class RedirectsStayOnTheAppsOriginsTests
        {
            [TestMethod, TestCategory("FastTest")]
            public void RedirectsStayOnTheAppsOrigins()
            {
                // Every return-url goes through IsAppRelativeUrl before the app navigates to it. The ones the app builds itself,
                // the rootless ones included, must pass, or every sign-in started from a page lands on the home page...
                string[] returnUrlsTheAppBuilds = ["/", "/products/1", "/confirm?email=a%40b.c&emailToken=123456", "products/1", "sign-in"];

                foreach (var url in returnUrlsTheAppBuilds)
                {
                    Assert.IsTrue(Uri.IsAppRelativeUrl(url, requireLeadingSlash: false), $"'{url}' is a return-url the app builds itself.");
                }

                // ...while anything a browser resolves to another site is refused, or the sign-in page becomes an open redirect.
                // "//" and "/\" are well-formed relative urls, so a plain relative-url check lets them through.
                string[] returnUrlsThatLeaveTheApp = ["//evil.example", "///evil.example", "/\\evil.example", "\\\\evil.example", "https://evil.example", "javascript:alert(1)", ""];

                foreach (var url in returnUrlsThatLeaveTheApp)
                {
                    Assert.IsFalse(Uri.IsAppRelativeUrl(url, requireLeadingSlash: false), $"'{url}' leaves the app.");
                }
                // ...
        """, [4, 13, 18, 22]);

    public static readonly GuideExcerpt RunSettings = new(RunSettingsFile, """
        <RunSettings>
            <RunConfiguration>
                <EnvironmentVariables>
                    <!-- https://playwright.dev/docs/debug -->
                    <!--<HEADED>1</HEADED>-->
                    <!--<PWDEBUG>1</PWDEBUG>-->
                    <!--<BROWSER>firefox</BROWSER>-->

                    <!--<PLAYWRIGHT_SERVER_ENDPOINT>ws://192.168.178.24:4444/</PLAYWRIGHT_SERVER_ENDPOINT>-->

                    <!-- You can override the configuration from appsettings.json for tests here. -->
                    <DOTNET_SYSTEM_GLOBALIZATION_INVARIANT>false</DOTNET_SYSTEM_GLOBALIZATION_INVARIANT>

                    <!-- Test servers stop in 1 second instead of waiting 30 for open Blazor circuits. -->
                    <ASPNETCORE_SHUTDOWNTIMEOUTSECONDS>1</ASPNETCORE_SHUTDOWNTIMEOUTSECONDS>
                </EnvironmentVariables>
            </RunConfiguration>
        </RunSettings>
        """, [5, 6, 7, 9, 12, 15]);

    public static readonly GuideExcerpt Csproj = new(CsprojFile, """
        <RunSettingsFilePath>$(MSBuildProjectDirectory)\.runsettings</RunSettingsFilePath>
        <TestingPlatformCommandLineArguments>--settings ./.runsettings --report-trx --report-trx-filename TestResults.trx --results-directory ./TestResults</TestingPlatformCommandLineArguments>
        <EnableMSTestRunner>true</EnableMSTestRunner>
        """, [2]);

    public static readonly GuideExcerpt FastExample = new(FastExampleFile, """
        [TestClass]
        public class SettingsFilesHoldNoSecretsTests
        {
            [TestMethod, TestCategory("FastTest")]
            public void SettingsFilesHoldNoSecrets()
            {
                var src = FindSrcDirectory();

                var files = Directory.EnumerateFiles(src, "appsettings*.json", SearchOption.AllDirectories)
        """, [4]);

    public static readonly GuideExcerpt Commands = new("src/Tests", """
        dotnet test                                       # every test
        dotnet test --filter "TestCategory=FastTest"      # the tests that build no AppTestServer, in seconds
        dotnet test --filter "TestCategory=UITest"        # the Playwright tests
        dotnet test --filter "FullyQualifiedName~UserEnumerationTests"  # one class, by name
        dotnet test --filter "Name=UserEnumeration"       # one test, by its method's name
        dotnet test --output Detailed                     # each test's result and output

        pwsh bin/Debug/net11.0/playwright.ps1 install           # Playwright's browsers, once built
        pwsh bin/Debug/net11.0/playwright.ps1 install --force   # update them
        """, []);

    public static readonly GuideExcerpt Ci = new(CiFile, """
        - name: Test
          id: test
          run: cd src/Tests && dotnet test
          timeout-minutes: 20

        - name: Upload Tests Artifact
          if: ${{ failure() && steps.test.conclusion == 'failure' }}
          with:
            name: tests-artifact
            path: ./src/Tests/TestResults
            retention-days: 14
        """, [3, 7, 9, 10]);

    public static readonly BoardSource[] Sources =
    [
        new(CsprojFile),
        new(MSTestSettingsFile),
        new(RunSettingsFile),
        new(AssemblyInitializerFile),
        new(AppTestServerFile),
        new(AppClientFile),
        new(AppPageTestFile),
        new(TestServicesFile),
        new(TestServiceCollectionFile),
        new(VideoFile),
        new(StorageFile),
        new(TokenProviderFile),
        new(TestUserFile),
        new(UnitExampleFile),
        new(RuleExampleFile),
        new(FastExampleFile),
        new(BunitExampleFile),
        new(IntegrationExampleFile),
        new(PlaywrightExampleFile),
        new(LayoutTestFile),
        new(TestDataFile),
        new(UserConfigurationFile),
        new(CiFile),
        new(WriteTestsSkillFile),
        new("dotnet test with Microsoft.Testing.Platform", "https://learn.microsoft.com/dotnet/core/tools/dotnet-test-mtp", "2026-12-05"),
        new("Playwright's debugging switches", "https://playwright.dev/docs/debug")
    ];
}
