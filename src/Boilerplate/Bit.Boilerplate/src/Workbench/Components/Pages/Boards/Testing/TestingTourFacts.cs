//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Testing;

/// <summary>
/// How the project tests itself, stop by stop, read from the test project each stop points at, in the template's
/// conditions of what each part describes.
/// </summary>
public static class TestingTourFacts
{
    public static readonly GuideStop Kinds = new("kinds", "Unitigration", BitIconName.TestBeaker, "Unitigration: the real server, faked only where you must",
        "Tests run the whole app for real, as integration tests do, and stay as easy to write as unit tests.",
        [
            new GuideText("A unit test that mocks everything around the code proves the code agrees with your mocks. A full integration test proves the app works, but is hard to set up and slow to change. The project's tests sit between the two, which is why they're called Unitigration tests: each test that needs the app starts the real server, with its real middleware, authentication, database and services, in the test's own process, and a test replaces only the one service it must control, the way a unit test would."),
            new GuideVisual(TestingVisuals.Kinds),
            new GuideTable(["Kind", "Use it for", "Category"],
            [
                ["Unit", "code that needs no server, such as a parser: it is called directly", "`UnitTest`"],
                ["Integration", "the api and the server's logic, called through the app's own api clients, without a UI", "`IntegrationTest`"],
                ["bUnit", "one page or component, rendered in memory against the real server, with no browser", "`UITest`"],
                ["Playwright", "what a user does in a real browser, from end to end", "`UITest`"]
            ]),
            new GuideText("Unitigration is the default for most tests, not a rule: a pure unit test, or a pure integration test that fakes nothing, is welcome where it fits better. Each kind has one example in every project, and the next stops walk through them.")
        ],
        new("parser", "You wrote a method that reads a header value apart. Which test do you write first?",
        [
            new("unit", "A unit test that calls the method with each input", true, "It needs no server, so a plain unit test is the fastest and says exactly which input broke."),
            new("playwright", "A Playwright test that sends the header from a browser", false, "That boots a server and a browser to check one string method; keep it for what a user does."),
            new("mock", "An integration test with every service mocked", false, "Mocking everything leaves nothing real to integrate; that's a unit test written the hard way.")
        ]));

    public static readonly GuideStop Layout = new("layout", "The project", BitIconName.FabricFolder, "Where the tests live",
        "One test project, src/Tests: the infrastructure every test shares, and the tests by feature.",
        [
            new GuideTable(["Where", "What it is"],
            [
                ["`Infrastructure/TestsAssemblyInitializer.cs`", "runs once, before the first test of the run"],
                ["`Infrastructure/AppTestServer.cs`", "starts the app in the test's own process, one per test"],
                ["`Infrastructure/AppClient.cs`", "the app as a client of the api, one per user a test needs"],
                ["`Infrastructure/AppPageTest.cs`", "the base class of the Playwright tests"],
                ["`Infrastructure/Services/`", "test doubles: `TestStorageService` and `TestAuthTokenProvider` stand in for the browser, `TestIdentityEmailService` captures e-mails"],
                ["`Infrastructure/Extensions/`", "the test services each host registers (`WebApplicationBuilderExtensions.cs`, `TestServiceCollectionExtensions.cs`) and video recording (`PlaywrightVideoRecordingExtensions.cs`)"],
                ["`Features/<Feature>/`", "the tests, by feature: `Identity/` has the integration, Playwright and bUnit examples and `TestData.cs`, `Culture/` the unit test"],
                ["`.runsettings`, `MSTestSettings.cs`", "the run's environment variables, and how many tests run at once"]
            ]),
            new GuideTable(["Package", "What it gives the tests"],
            [
                ["`MSTest` (v4)", "the test framework, run on Microsoft.Testing.Platform, which `global.json` selects"],
                ["`Microsoft.Playwright.MSTest.v4`", "a real browser for UI tests, and the `PageTest` base class"],
                ["`bunit`", "renders a component in memory, with no browser"],
                //#if (aspire == true)
                ["`Aspire.Hosting.Testing`", "runs the AppHost's containers, the database among them, for the tests"],
                //#endif
                ["`FakeItEasy`", "fakes for the one service a test must control"]
            ]),
            new GuideCode(TestingFacts.Parallel),
            new GuideText("Tests run in parallel, three at a time, each test method on its own. The Playwright tests are the exception: their base class is marked `[DoNotParallelize]`, so they run one after another, as several browsers at once on a small CI runner fail for reasons that aren't the app's."),
            //#if (advancedTests == true)
            new GuideText("This project was created with the advanced tests, so beside the four examples it has the template's own tests of each feature, which use the same infrastructure."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("Every project gets the four examples. A project created with `--advancedTests` also gets the template's own tests of each feature, on the same infrastructure, with the packages they need."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideCallout(false, "An AI agent writes them the same way", $"`{TestingFacts.WriteTestsSkillFile}` is the skill an AI agent follows to pick the kind of test a change needs and write it on this infrastructure.")
        ],
        new("place", "You add an Orders feature and its tests. Where do they go?",
        [
            new("feature", "A class in Features/Orders/ with a TestCategory, on AppTestServer", true, "Tests are grouped by feature, and the category lets a run pick them."),
            new("project", "A new test project, Orders.Tests", false, "It would need its own server, initializer and settings; one project shares them all."),
            new("infra", "In Infrastructure/, next to AppTestServer", false, "Infrastructure is what every test shares; a feature's tests go under Features.")
        ]));

    public static readonly GuideStop Startup = new("startup", "Before the first test", BitIconName.Rocket, "Before the first test: the database, once",
        "TestsAssemblyInitializer runs once per run, before the first test of any kind.",
        [
            new GuideVisual(TestingVisuals.Run),
            new GuideCode(TestingFacts.AssemblyInit),
            //#if (aspire == true)
            new GuideList(
                "It starts the AppHost with Aspire.Hosting.Testing, without its projects: only what they depend on, such as the database and the e-mail server, in Docker or Podman containers, so one of the two must be running. The AppHost's telemetry relay and DbGate, its web UI for the database, are left out too, as tests have no use for them.",
                "Each connection string the AppHost hands out becomes a `ConnectionStrings__<name>` environment variable, which every test server then reads in place of its appsettings value.",
                "It waits for each resource to run, and up to 10 seconds for it to report healthy; a resource that can't start stops the run with its name and state."),
            new GuideText("Aspire.Hosting.Testing could run the whole app, the projects included, but a test then couldn't replace a single service. Running only the dependencies and starting the app with `AppTestServer` gives both: the real containers, and a server each test can change."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("This project has no Aspire, so the tests read the connection strings from the server's appsettings files, and the database they name must be reachable."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideText("Then it starts one test server and applies the migrations to the database, in the Development environment only. The seeded data, the test account among it, comes with them."),
            new GuideCode(TestingFacts.InitializeDatabase),
            new GuideCallout(true, "It runs for unit tests too", "Assembly initialization runs before the first test of any kind, so even a run of unit tests alone starts the test dependencies and migrates the database first.")
        ],
        new("slow", "You run only the unit tests, and the run still takes a while to start. Why?",
        [
            new("init", "The assembly initializer prepares the database before any test", true, "It runs once per run, whatever kind of test comes first."),
            new("server", "Each unit test starts its own AppTestServer", false, "A unit test calls its code directly; in a run of unit tests, only the initializer starts a server."),
            new("filter", "The category filter builds every test first", false, "The build is the same either way; the wait is the initializer.")
        ]));

    public static readonly GuideStop Server = new("server", "AppTestServer", BitIconName.Server, "AppTestServer: the real app, per test",
        "Each test builds its own server, changes what it must, and starts it on a port of its own.",
        [
            new GuideText("`AppTestServer` builds the app the way its own `Program` does, in the test's process, with the Development environment and every middleware, authentication and authorization rule in place. `Build` takes the test's changes, `Start` starts it, and `await using` stops it when the test ends."),
            new GuideCode(TestingFacts.Build),
            new GuideTable(["Lambda", "What it changes"],
            [
                ["`configureTestServices`", "the services of Server.Web and Server.Api alike, so the test doesn't need to know which of the two a service lives in. Prefer it."],
                ["`configureTestWebAppServices`", "Server.Web's services, including the client's services it runs for Blazor Server and pre-rendering"],
                ["`configureTestApiAppServices`", "Server.Api's services"],
                ["`configureTestConfiguration`", "Server.Web's and Server.Api's configuration alike"]
            ]),
            new GuideText("Pass each lambda as a named argument. Reach for one host's lambda only when a registration makes sense there alone, such as a type built from that host's own services."),
            new GuideVisual(TestingVisuals.Hosts),
            new GuideText(TestingFacts.HostsText),
            new GuideList(
                "Each server gets a free port between 20000 and 32767, never one handed out before in the run, so tests running at once never collide.",
                "Its Hangfire keeps its jobs in an in-memory SQLite database of its own, and its identity e-mails (confirmation links, one-time codes) are captured in memory instead of being sent."),
            new GuideCode(TestingFacts.TestServices),
            new GuideText("Two helpers wait on that work instead of polling for its side effects:"),
            new GuideCode(TestingFacts.WaitHelpers),
            new GuideList(
                "`WaitForBackgroundJobsToComplete` returns once Hangfire has no job waiting or running, and gives up after 30 seconds.",
                "`WaitForCapturedEmail` returns the newest captured e-mail to that address that matches, with its `Kind`, `Token` and `Link`, so a test reads a confirmation link or a one-time code without parsing a message.")
        ],
        new("lambda", "Your test fakes a service, and you're not sure whether Server.Web or Server.Api uses it. Which lambda?",
        [
            new("both", "configureTestServices", true, "It replaces the service on both hosts, so it lands wherever the service is used.", IsCode: true),
            new("api", "configureTestApiAppServices", false, "If Server.Web resolves it too, that host keeps the real one.", IsCode: true),
            new("config", "configureTestConfiguration", false, "That changes settings, not services.", IsCode: true)
        ]));

    public static readonly GuideStop Api = new("api", "Calling the api", BitIconName.PlugConnected, "Calling the api: the app without its UI",
        "An AppClient is one user's app: it signs in, then calls the api through the app's own clients.",
        [
            new GuideCode(TestingFacts.SignInTest),
            new GuideList(
                "`server.CreateAppClient()` is the app as a client of the api, with a DI scope of its own, as one user's app has in production. It calls anonymously until its `AuthManager` signs a user in, and as that user from then on. A test that needs two users creates two.",
                "`client.GetController<T>()` is the app's own client of an api controller, `IUserController` and the rest. Prefer it.",
                "`client.HttpClient` is the HttpClient those clients are built on, which works exactly like the app's: `ExceptionDelegatingHandler` turns an error response into the exception the app would get, so a test tests the way the client connects too."),
            new GuideCode(TestingFacts.Unauthorized),
            new GuideCode(TestingFacts.AppClient),
            new GuideText("`server.CreateRawHttpClient()` goes straight to Server.Api, with none of the app's handlers: an error stays a response, nothing is retried and no header is added. Use it for a test about the response itself, such as a status code, a header or a redirect. It adds no header, the access token included, and the test disposes it."),
            new GuideText("Signing in through `AuthManager` needs browser storage, and an api test has no browser. So on every server built without one, `AppTestServer` swaps the client services that need a browser for in-memory ones: the test never registers them."),
            new GuideCode(TestingFacts.Browserless),
            new GuideCode(TestingFacts.Storage),
            new GuideText("`TestStorageService` keeps a persistent and a temporary store, like the real ones, because `AuthManager` asks which of the two a token is in to know whether the user chose to stay signed in. `TestAuthTokenProvider` reads the access token from it."),
            new GuideTable(["To resolve", "Take it from"],
            [
                ["the app's own services: `AuthManager`, `IStorageService`", "an `AppClient`'s `Services`"],
                ["what runs in Server.Web: pages, pre-rendering", "`server.WebApp.Services`"],
                ["what runs in Server.Api: `AppDbContext`, Hangfire, the captured e-mails", "`server.ApiApp.Services`"]
            ]),
            new GuideText("A method that holds more than one DI scope names each after its host, `scopeWebApp` and `scopeApiApp`. An `AppClient` is `client`, or named after its user's role when a test has several, such as `adminClient`."),
            new GuideText("The tests sign in with a known account, so they can assert on it. Its values live in `TestData`, and the account itself is seeded with `HasData` in the user's configuration, so every migrated database has it. `SignInTest` asserts on its seeded `Id`:"),
            new GuideCode(TestingFacts.TestData),
            new GuideCode(TestingFacts.Seed)
        ],
        new("raw", "Your test checks that an endpoint answers 404 with a header of its own. Which client?",
        [
            new("raw", "server.CreateRawHttpClient()", true, "The response stays a response, status and headers as the server sent them.", IsCode: true),
            new("controller", "client.GetController<T>()", false, "The app's handlers turn the 404 into an exception, and you never see the header.", IsCode: true),
            new("http", "client.HttpClient", false, "Same handlers as the app: ExceptionDelegatingHandler throws before you can read the response.", IsCode: true)
        ]));

    public static readonly GuideStop Fakes = new("fakes", "Faking a service", BitIconName.Switch, "Fake only what you must",
        "Replace the one service a test must control; everything else stays real.",
        [
            new GuideText("A test fakes what it can't control or must not reach: the clock, a payment provider, an external api. It replaces that service in `configureTestServices`, with `services.Replace`, a class of its own or a FakeItEasy fake, and leaves the rest of the app as it ships, so the test still catches what goes wrong between the parts."),
            new GuideCode(TestingFacts.Fake),
            new GuideText("`FakeExternalStatistics` is the project's own example: pre-rendering the home page would call nuget.org, so the tests that pre-render it fake that one controller, and every other service is the real one."),
            //#if (advancedTests == true)
            new GuideText("For time, the test project references `Microsoft.Extensions.TimeProvider.Testing`: create a `FakeTimeProvider` and replace `TimeProvider` with it, as the comment in `SignInTest` shows, then move the clock with `Advance`."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("For time, add the `Microsoft.Extensions.TimeProvider.Testing` package, create a `FakeTimeProvider` and replace `TimeProvider` with it, as the comment in `SignInTest` shows, then move the clock with `Advance`."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideCallout(false, "Writing a test, in order", "A new `AppTestServer`; `Build` with only the fakes the test needs, then `Start`; an `AppClient` per user, or the browser's `Page`; act through the app's own clients or pages; assert on what the user or the api would see.")
        ],
        new("clock", "A code expires after 2 minutes, and your test must see it expire. What do you do?",
        [
            new("time", "Replace TimeProvider with a FakeTimeProvider and advance it", true, "The server reads the fake clock; the test moves it 2 minutes on at once."),
            new("delay", "await Task.Delay(TimeSpan.FromMinutes(2))", false, "It works, but every run waits 2 minutes, and a slow runner turns it flaky.", IsCode: true),
            new("mock", "Fake the service that checks the code", false, "Then the test checks your fake, not the expiry the app ships.")
        ]));

    public static readonly GuideStop Playwright = new("playwright", "Playwright", BitIconName.Globe, "UI tests with Playwright: a real browser",
        "A Playwright test drives the app in a real browser against its own test server.",
        [
            new GuideCode(TestingFacts.UITest),
            new GuideList(
                "The class inherits `AppPageTest`, the project's base on top of Playwright's `PageTest`, which gives it `Page`, `Context` and `TestContext` and starts and stops the browser.",
                "`new AppTestServer(Context)` hands the server the browser's context, so the app in the browser calls this server's api. A server a browser drives has no `AppClient`: the test signs in through the browser's pages.",
                "Locators use the app's own resource strings, `AppStrings.SignInPageTitle` and the rest, so a test breaks when the text it looks for changes.",
                "Prefer `GetByRole` and `GetByPlaceholder` to CSS selectors: they survive a change of markup, and they make the page keep its roles and labels right.",
                "`Expect` waits and retries until its condition holds, so a test never needs a `Task.Delay`."),
            new GuideText("With pre-rendering, the sign-in form is on screen before the app is interactive, and a value typed into it then is lost when Blazor takes over the page. `SignInPanelUtils.FillCredentials` fills the e-mail first through `FillEmail`, which waits for Blazor to attach to the page, then retries the fill until the form's send button turns on, the sign that the app's C# holds the address:"),
            new GuideCode(TestingFacts.FillCredentials),
            new GuideCode(TestingFacts.PageTest),
            new GuideList(
                "Everything waits up to a minute before giving up, the pages a test opens later included.",
                "The consent banner is answered (refused) before the app asks, and the notice the app shows while its status page reports an incident is closed whenever it is in the way: both sit over the page and take the clicks meant for what's under them. A test of the banner itself overrides `AnswersConsentBanner` to return false.",
                "`NewBrowserContext(server)` opens a second, isolated browser with the same settings, for a test with two users.",
                "A headless run uses Chromium's small headless shell, and `[DoNotParallelize]` makes the Playwright tests run one at a time.")
        ],
        new("hydrate", "Your Playwright test fills the e-mail right after the page loads, and Continue bounces back asking for one. Why?",
        [
            new("prerender", "It typed into the pre-rendered form before Blazor took it over", true, "The value was lost when the app became interactive; FillCredentials waits for that first."),
            new("locator", "GetByPlaceholder found the wrong input", false, "The input was right; nobody was listening to it yet."),
            new("timeout", "The default timeout is too short", false, "Nothing timed out: the fill succeeded on markup the app then replaced.")
        ]));

    public static readonly GuideStop Videos = new("videos", "Videos", BitIconName.Video, "When a UI test fails: its video",
        "A failing UI test is retried, and its retries are recorded; the videos stay only when it fails for good.",
        [
            new GuideText("Recording costs CPU on every test, which is what makes tests flaky on a small CI runner. So the first attempt runs without a video, and `AppPageTest` records only from the first retry on, which is when a test already failing is worth watching. The sample UI tests are marked `Retry(2)`: two retries, so up to three attempts."),
            new GuideVisual(TestingVisuals.Video),
            new GuideCode(TestingFacts.Video),
            new GuideList(
                "After each attempt, `FinalizeVideoRecording` deletes the test's video folder unless that attempt failed, so videos are left only when the last attempt failed, and the test with it.",
                "Videos land in `src/Tests/TestResults/Videos/`, a folder per test, named after its display name, so the data rows of one method never share one.",
                "Recording is `AppPageTest`'s: never override `ContextOptions()` in a test class to switch it on. A second browser from `NewBrowserContext` records the same way.")
        ],
        new("retry", "A UI test failed once, then passed on its retry. Is there a video?",
        [
            new("none", "No: the first attempt wasn't recorded, and the passing retry deleted its video", true, "Videos stay only when the test's last attempt fails."),
            new("first", "Yes, of the failed first attempt", false, "The first attempt never records; that keeps every run cheap."),
            new("both", "Yes, one for each attempt", false, "Videos of passing attempts are deleted as soon as they end.")
        ]));

    public static readonly GuideStop Bunit = new("bunit", "bUnit", BitIconName.WebComponents, "UI tests with bUnit: no browser",
        "bUnit renders one component in memory, against the same real test server.",
        [
            new GuideText("Playwright proves the app works in a browser, HTML, CSS, JavaScript and all, but each test boots a browser and loads the app. bUnit renders a single component with Blazor's renderer: no browser, no WebAssembly, JavaScript interop in loose mode. It's much faster and focused on one component, and it doesn't prove the browser's rendering or JavaScript work. Both call the same real server."),
            new GuideCode(TestingFacts.BunitContext),
            new GuideText("`server.CreateBunitContext()` shares the server's whole service container, as Blazor Server does, except the services that only work over a live Blazor Server connection (a circuit), which bUnit replaces with its own. Storage is in memory, and the component renders as interactive on the server."),
            new GuideCode(TestingFacts.BunitTest),
            new GuideList(
                "Render only the component under test, here the sign-in panel inside `CascadingAuthenticationState`.",
                "`Change()` sets a bound value straight in C#, and `Submit()` submits the form: the sign-in is a real HTTP call to the test server.",
                "`WaitForAssertionAsync` retries an assertion until the async work it waits on has settled.",
                "`BunitUITests` has no `TestContext` property, so it passes `CancellationToken.None`; add `public TestContext TestContext { get; set; }` to pass the test's own token, as the integration tests do.")
        ],
        new("pick", "You want to check, quickly and often, that a form's Save button stays disabled while it's invalid. Which test?",
        [
            new("bunit", "A bUnit test of that form", true, "One component, its state in C#, no browser: fast and focused."),
            new("playwright", "A Playwright test of the whole page", false, "It works, but boots a browser for a check that never leaves the component."),
            new("unit", "A unit test of the form's class", false, "A component needs Blazor's renderer and its services to show a disabled button.")
        ]));

    public static readonly GuideStop Unit = new("unit", "Unit tests", BitIconName.Code, "Unit tests: code that needs no server",
        "A plain MSTest test calls its code directly: no server, no database, no browser.",
        [
            new GuideCode(TestingFacts.UnitTest),
            new GuideList(
                "No `AppTestServer`: the test calls `CultureService.ExtractUiCulture`, which reads the UI culture out of the `.AspNetCore.Culture` cookie, directly.",
                "`[DataRow]` runs the same method once per input, and `DisplayName` names a row in the results.",
                "The class's other method feeds it malformed cookies, an empty one among them, which once threw before the app could render."),
            new GuideText("Nothing in the app writes a malformed cookie, which is exactly why it gets a unit test: the inputs that break a parser are the ones the app never produces for itself, so running the app never finds them.")
        ],
        new("why", "The app always writes this cookie correctly. Why test what it does with a broken one?",
        [
            new("inputs", "A cookie can arrive in a shape the app never writes, and running the app never tries it", true, "Running the app only ever tries the inputs it writes itself."),
            new("coverage", "To raise the code coverage figure", false, "Coverage counts lines run, not inputs that break them."),
            new("never", "There's no need: it never happens", false, "An empty cookie once stopped the app from starting until the user cleared their cookies.")
        ]));

    public static readonly GuideStop Run = new("run", "Running them", BitIconName.Play, "Running and debugging tests",
        "From Visual Studio, VS Code or the command line, with switches in .runsettings for watching a UI test.",
        [
            new GuideList(
                "Visual Studio: Test Explorer (Test, then Test Explorer) runs all, or right-click a test to run or debug it.",
                "VS Code: with the C# extension (`ms-dotnettools.csharp`), Run Test or Debug Test above a test method or class.",
                "The command line, in `src/Tests`. bUnit and Playwright tests share the `UITest` category, so pick one of them by class name:"),
            new GuideCode(TestingFacts.Commands),
            new GuideText("`bit setup`, the bit CLI's command that gets a project ready, builds it and installs Playwright's Chromium for the UI tests; the `playwright.ps1` lines do the same by hand, once the tests are built. `dotnet test` here runs on Microsoft.Testing.Platform, which `global.json` selects: `--logger` isn't one of its options, and `--output Detailed` shows each test's output."),
            new GuideCode(TestingFacts.RunSettings),
            new GuideList(
                "Uncomment `HEADED` to watch a UI test in a browser window, `PWDEBUG` to step through it in Playwright's inspector, and `BROWSER` to run it on Firefox or WebKit.",
                "`PLAYWRIGHT_SERVER_ENDPOINT` runs that browser on another computer, such as WebKit on a Mac, after starting `npx playwright run-server` there, as the file's `COMMAND_TO_RUN_IN_REMOTE_MACHINE` spells out.",
                "Any `Section__Key` variable here overrides `appsettings.json` for every test of the run, such as `Logging__LogLevel__Default`; `configureTestConfiguration` changes a setting for one test.",
                "Test servers stop in 1 second instead of waiting 30 for open Blazor circuits."),
            new GuideCode(TestingFacts.Csproj),
            new GuideText("The csproj passes `.runsettings` to the runner and asks for the trx report in `TestResults`: Microsoft.Testing.Platform ignores a runsettings `LoggerRunSettings` section.")
        ],
        new("watch", "A UI test fails and you want to watch it happen. What do you change?",
        [
            new("headed", "Uncomment HEADED in .runsettings and run it again", true, "The browser opens in a window; PWDEBUG also pauses it step by step."),
            new("video", "Override ContextOptions() in the test class to record it", false, "AppPageTest owns recording; a test that fails on its last retry already leaves its videos."),
            new("verbose", "Run dotnet test --logger \"console;verbosity=detailed\"", false, "That's VSTest's option; this runner rejects it, and it shows no browser anyway.", IsCode: true)
        ]));

    public static readonly GuideStop Ci = new("ci", "In CI", BitIconName.Rocket, "In CI: before every deployment",
        "ci.yml builds and tests the project before each deployment goes out, and keeps what a failure left.",
        [
            new GuideText("`ci.yml` runs only as part of a deployment, never on a pull request or a push: the deployment workflow, `cd-template.yml`, calls it, and the deployment goes out only once it passes. It checks the formatting, builds with `bit setup`, checks with `bit api check` that the api still works for the app versions it supports, then runs the tests, in parallel as on your machine."),
            new GuideCode(TestingFacts.Ci),
            new GuideList(
                "When the tests fail, `src/Tests/TestResults` is uploaded as the run's `tests-artifact`, kept for 14 days: the trx report and the videos of the UI tests that failed.",
                "So a pull request gets no CI run: before opening one, run your change's own tests and `dotnet format whitespace --folder . --verify-no-changes` yourself, or the deployment is the first to find the failure."),
            new GuideText("A question this board doesn't answer? [Ask your own](https://bitplatform.dev/ask).")
        ],
        new("artifact", "A deployment stopped at its Test step. Where do you see what the failed UI test saw?",
        [
            new("artifact", "In the run's tests-artifact: TestResults/Videos", true, "CI uploads TestResults when the tests fail, the failed test's videos with it."),
            new("log", "Only in the step's console log", false, "The log has the error; the artifact also has the trx report and the videos."),
            new("rerun", "Nowhere: rerun it locally with HEADED", false, "You can, but the run already kept the failed test's videos.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Kinds, Layout, Startup, Server, Api, Fakes, Playwright, Videos, Bunit, Unit, Run, Ci];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.TestBeaker, "Tests run the real server and fake only the one service they must control."),
        new(BitIconName.FabricFolder, "Tests go in src/Tests/Features/<Feature>, with a TestCategory; three run at once, Playwright ones one by one."),
        new(BitIconName.Rocket, "Once per run, before any test, the dependencies start and the database is migrated."),
        new(BitIconName.Server, "Each test builds its own AppTestServer; configureTestServices changes both hosts."),
        new(BitIconName.PlugConnected, "An AppClient per user calls the api through the app's own clients; CreateRawHttpClient for the raw response."),
        new(BitIconName.Globe, "Playwright tests inherit AppPageTest, find elements by role and AppStrings, and let Expect wait."),
        new(BitIconName.Video, "A UI test's retries are recorded; the videos stay, in TestResults/Videos, only when it fails for good."),
        new(BitIconName.Switch, "Fake only what a test can't control, in configureTestServices; everything else stays real."),
        new(BitIconName.WebComponents, "bUnit renders one component against the real server, with no browser."),
        new(BitIconName.Code, "Code that needs no server gets a plain unit test, with a DataRow per input."),
        new(BitIconName.Play, "dotnet test in src/Tests; filter by TestCategory; HEADED or PWDEBUG in .runsettings to watch."),
        new(BitIconName.Rocket, "CI tests before every deployment and keeps TestResults when they fail.")
    ];
}
