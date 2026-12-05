//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Testing;

/// <summary>A kind of test the project ships an example of, and which layers of the app it runs for real.</summary>
public sealed record TestingKind(string Name, string Example, string Category, bool[] Real);

/// <summary>A host the test server starts: its name, where it listens and what lives in it.</summary>
public sealed record TestingHost(string Name, string Address, string Holds);

/// <summary>A step of a test run, from the first test to the last.</summary>
public sealed record TestingStep(string IconName, string Title, string Note);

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
    public const string IntegrationTestsFile = "src/Tests/Features/Identity/IntegrationTests.cs";
    public const string UITestsFile = "src/Tests/Features/Identity/UITests.cs";
    public const string BunitTestsFile = "src/Tests/Features/Identity/BunitUITests.cs";
    public const string UnitTestsFile = "src/Tests/Features/Culture/CultureCookieParsingTests.cs";
    public const string TestDataFile = "src/Tests/Features/Identity/TestData.cs";
    public const string SignInPanelUtilsFile = "src/Tests/Features/Identity/SignInPanelUtils.cs";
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

    public static readonly TestingKind[] Kinds =
    [
        new("Unit", "CultureCookieParsingTests", "UnitTest", [false, false, false, false, false]),
        new("Integration", "IntegrationTests", "IntegrationTest", [false, false, true, true, true]),
        new("bUnit", "BunitUITests", "UITest", [false, true, true, true, true]),
        new("Playwright", "UITests", "UITest", [true, true, true, true, true])
    ];

    //#if (aspire == true)
    public static readonly TestingStep[] Run =
    [
        new(BitIconName.Rocket, "Aspire starts the containers", "the AppHost, without its projects"),
        new(BitIconName.Code, "Connection strings become variables", "ConnectionStrings__<name>"),
        new(BitIconName.Database, "One test server migrates the database", "once, before any test"),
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
        new(BitIconName.Database, "One test server migrates the database", "once, before any test"),
        new(BitIconName.Server, "Each test starts its own server", "on a port of its own")
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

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
    public static readonly GuideExcerpt AssemblyInit = new(AssemblyInitializerFile, """
        [AssemblyInitialize]
        public static async Task Initialize(TestContext testContext)
        {
            await RunAspireHost(testContext);
            await using var testServer = new AppTestServer();

            await testServer.Build().Start(testContext.CancellationToken);

            await InitializeDatabase(testServer);
        }

        // RunAspireHost: the AppHost without its projects...
        foreach (var res in aspireAppBuilder.Resources.Where(r => r is ProjectResource or IResourceWithParent<ProjectResource>).ToList())
            aspireAppBuilder.Resources.Remove(res);

        // ...and each connection string it hands out becomes an environment variable.
        Environment.SetEnvironmentVariable($"ConnectionStrings__{connectionString.Name}", await aspireApp.GetConnectionStringAsync(connectionString.Name, testContext.CancellationToken));
        """, [4, 7, 9, 13, 14, 17]);
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt AssemblyInit = new(AssemblyInitializerFile, """
        [AssemblyInitialize]
        public static async Task Initialize(TestContext testContext)
        {
            await using var testServer = new AppTestServer();

            await testServer.Build().Start(testContext.CancellationToken);

            await InitializeDatabase(testServer);
        }
        """, [4, 6, 8]);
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
            Action<ConfigurationManager>? configureTestConfiguration = null)

        public async Task Start(CancellationToken cancellationToken)
        """, [1, 2, 3, 4, 6]);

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

    public static readonly GuideExcerpt SignInTest = new(IntegrationTestsFile, """
        [TestClass, TestCategory("IntegrationTest")]
        public partial class IntegrationTests
        {
            [TestMethod]
            public async Task SignInTest()
            {
                await using var server = new AppTestServer();

                await server.Build(configureTestServices: services =>
                {
                    // You can override services here for this specific test if needed:
                    // services.Replace(ServiceDescriptor.Singleton<TimeProvider>(timeProvider));
                }).Start(TestContext.CancellationToken);

                // Once the client's AuthManager signs a user in, the controllers created from it call the api as that user.
                await using var client = server.CreateAppClient();

                await client.AuthManager.SignIn(new()
                {
                    Email = TestData.DefaultTestEmail,
                    Password = TestData.DefaultTestPassword
                }, TestContext.CancellationToken);

                var userController = client.GetController<IUserController>();

                var user = await userController.GetCurrentUser(TestContext.CancellationToken);

                Assert.AreEqual(Guid.Parse("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"), user.Id);
            }
        """, [7, 9, 16, 18, 24, 26, 28]);

    public static readonly GuideExcerpt Unauthorized = new(IntegrationTestsFile, """
        [TestMethod]
        public async Task UnauthorizedAccessTest()
        {
            await using var server = new AppTestServer();

            await server.Build().Start(TestContext.CancellationToken);

            await using var client = server.CreateAppClient();
            var userController = client.GetController<IUserController>();

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => userController.GetCurrentUser(TestContext.CancellationToken));
        }

        public TestContext TestContext { get; set; } = default!;
        """, [8, 11, 14]);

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

    public static readonly GuideExcerpt UITest = new(UITestsFile, """
        [TestClass, TestCategory("UITest"), Retry(2)]
        public partial class UITests : AppPageTest
        {
            [TestMethod]
            public async Task SignIn_Should_WorkAsExpected()
            {
                await using var server = new AppTestServer(Context);
                await server.Build().Start(TestContext.CancellationToken);

                await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

                await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);

                await SignInPanelUtils.FillCredentials(Page, TestData.DefaultTestEmail, TestData.DefaultTestPassword);
                await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

                await Expect(Page).ToHaveURLAsync(server.WebAppAddress.ToString());
                await Expect(Page.GetByRole(AriaRole.Button, new() { Name = TestData.DefaultTestFullName })).ToBeVisibleAsync();
            }
        }
        """, [1, 2, 7, 12, 14, 15, 17, 18]);

    public static readonly GuideExcerpt FillCredentials = new(SignInPanelUtilsFile, """
        public static async Task FillEmail(IPage page, string email)
        {
            // Wait for the app to attach before touching anything: until then the panel is markup nobody is listening to.
            await page.WaitForBlazorInteractive();

            var emailAccepted = EmailAcceptedSignal(page);

            await page.GetByPlaceholder(AppStrings.EmailPlaceholder)
                      .FillEnsuringStable(email, until: () => emailAccepted.IsEnabledAsync());
        }
        """, [4, 8, 9]);

    public static readonly GuideExcerpt PageTest = new(AppPageTestFile, """
        [DoNotParallelize]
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

                await CloseStatusNotices(Context);
            }
        """, [1, 4, 9, 10, 14, 17]);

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
        public BunitContext CreateBunitContext()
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
            ctx.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            ctx.RenderTree.Add<AppBitParams>();

            return ctx;
        }
        """, [5, 9, 12, 15, 17]);

    public static readonly GuideExcerpt BunitTest = new(BunitTestsFile, """
        [TestClass, TestCategory("UITest"), Retry(2)]
        public class BunitUITests
        {
            [TestMethod]
            public async Task SignIn_Should_WorkAsExpected()
            {
                await using var server = new AppTestServer();
                await server.Build().Start(CancellationToken.None);

                await using var ctx = server.CreateBunitContext();

                var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters
                    .AddChildContent<SignInPanel>(panel => panel
                        .Add(p => p.SignInPanelType, SignInPanelType.Full)
                        .Add(p => p.ReturnUrl, PageUrls.Settings)));

                cut.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").Change(TestData.DefaultTestEmail);
                cut.Find($"input[placeholder='{AppStrings.PasswordPlaceholder}']").Change(TestData.DefaultTestPassword);

                cut.Find("form").Submit();

                var authenticationStateProvider = ctx.Services.GetRequiredService<AuthenticationStateProvider>();

                await cut.WaitForAssertionAsync(async () =>
                {
                    var user = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;
                    Assert.IsTrue(user.IsAuthenticated());
                }, timeout: TimeSpan.FromSeconds(30));
                // ...
        """, [1, 10, 12, 17, 18, 20, 24]);

    public static readonly GuideExcerpt UnitTest = new(UnitTestsFile, """
        [TestClass, TestCategory("UnitTest"), TestCategory("Culture")]
        public class CultureCookieParsingTests
        {
            [TestMethod]
            [DataRow("c=en-US|uic=en-US", "en-US")]
            [DataRow("c=fa-IR|uic=fa-IR", "fa-IR")]
            [DataRow("c=en-US|uic=fa-IR", "fa-IR", DisplayName = "the UI culture is the one that is read, not the formatting culture")]
            [DataRow("c%3Den-US%7Cuic%3Den-US", "en-US", DisplayName = "a percent-encoded cookie value")]
            public void AWellFormedCultureCookie_Should_YieldItsUiCulture(string cookieValue, string expected)
            {
                Assert.AreEqual(expected, CultureService.ExtractUiCulture(cookieValue));
            }
        """, [1, 5, 6, 7, 8, 11]);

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

    public static readonly GuideExcerpt Commands = new("src/Tests", """
        dotnet test                                       # every test
        dotnet test --filter "TestCategory=UITest"        # Playwright and bUnit
        dotnet test --filter "TestCategory=UnitTest"      # the plain unit tests
        dotnet test --filter "FullyQualifiedName~Identity.UITests"  # one class, by name
        dotnet test --filter "Name=SignInTest"            # one test, by its method's name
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
        new(IntegrationTestsFile),
        new(UITestsFile),
        new(BunitTestsFile),
        new(UnitTestsFile),
        new(TestDataFile),
        new(SignInPanelUtilsFile),
        new(UserConfigurationFile),
        new(CiFile),
        new(WriteTestsSkillFile),
        new("dotnet test with Microsoft.Testing.Platform", "https://learn.microsoft.com/dotnet/core/tools/dotnet-test-mtp", "2026-12-05"),
        new("Playwright's debugging switches", "https://playwright.dev/docs/debug")
    ];
}
