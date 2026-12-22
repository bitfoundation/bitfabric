---
name: write-tests
description: Writes and runs this project's automated tests. It decides which kind of test a change needs - an integration test through the app's own api clients, a UI test in a real browser, a bUnit test that renders a component in memory, or a plain unit test - builds it on the test server and seeded data the project ships, places and names it the way the other tests are, runs the suite and reads a failure. It takes a baseline of what already fails before a change, so a failure afterwards can be told apart.
---

# Write and run the tests

`src/Tests` starts the real app in-process for each test - its server, its database and its services - so a test
checks what users get rather than a mock of it, and fakes only what it has to.

## 1. Before the change

- Build the test project once and install Playwright's browsers for the UI tests:
  `pwsh src/Tests/bin/Debug/net11.0/playwright.ps1 install`.
- Stop the running app first, as the **run-app** skill (`.github/agents/run-app.agent.md`) says: it holds the build
  outputs the tests need.
- Run the tests of the area you change on the code as it is before you change anything, and keep the list of what
  fails. A failure afterwards is then either on that list or yours, and one you brought in looks exactly like one you
  inherited. The whole suite isn't yours to run: CI runs it in each CD before it deploys, but the
  Workbench's tests (section 4).

## 2. Which test

- **A test stays only if you can say what a user loses when it is red.** When the honest answer is "someone changed a
  number or a sentence", or the expected value is one the code picks for itself (its constant, a list it keeps, a path),
  don't write it.
- **A bug fix** gets a test that fails without the fix. An existing test counts once you have seen it fail.
- **Every acceptance criterion** of the feature's spec has a test that checks it, and the change plan names it.
- **Behind the api** - a rule, a permission, a calculation, what a query returns or refuses: an integration test that
  calls the api the way the app does.
- **What a page does in a browser** - navigating, a form submitted, JavaScript, what a user of one role sees: a UI test
  with Playwright.
- **A check on a page or flow an existing UI test already opens** goes into that test: each UI test starts its own
  server, browser and sign-in.
- **Something the layout places**, such as the status notice, the force update panel, the dev tools or the snackbar, is
  tested through the app's real layout in a browser, not rendered alone: a layout change that drops it leaves a test of
  the component alone green (`src/Tests/Features/Layout/LifelinesSurviveTheLayoutTests.cs`).
- **What a component renders** - which branch it takes, the message it shows after an error, a field's validation
  message: a bUnit test, which renders it in memory without a browser.
- **Code that needs no server** - a parser, a formatter, a calculation on its own: a plain unit test.
- Take the cheapest kind that would fail for the defect you have in mind, and assert what a user would notice rather
  than how the code gets there.

## 3. Write it the way the others are written

- **Where, and its name**: next to the tests of the same area in `src/Tests/Features`, one class per journey a user
  depends on, named after it, as `UserEnumerationTests.UserEnumeration` is.
- **A Workbench page or the landing page** has a test project of its own, with its own test server:
  `src/WorkbenchTests/Features` and `src/LandingPage/Boilerplate.LandingPage.Tests/Features`, next to the tests of the
  same part.
- **Its category**: a test that builds no `AppTestServer` gets `[TestCategory("FastTest")]`, a Playwright test
  `UITest`.
- **The server**: `await using var server = new AppTestServer();`, then
  `await server.Build(...).Start(TestContext.CancellationToken);`. Replace a service with `configureTestServices`,
  which reaches Server.Web and Server.Api alike, and a setting with `configureTestConfiguration`. Fake only what the
  test can't have for real, such as an outside provider.
- **The api**: `server.CreateAppClient()` is the app as a client of the api, one per user the test needs. Its
  `AuthManager` signs a user in, `GetController<T>()` returns the app's own client of a controller, and
  `server.CreateRawHttpClient()` reaches the api without the app's handlers, for a status code or a header.
- **The data**: the seeded users and their passwords are in `src/Tests/Features/Identity/TestData.cs`. Every test
  shares one database and they run in parallel, so a test that changes data creates rows of its own instead of
  changing the seeded ones.
- **The browser**: a UI test class derives from `AppPageTest`, opens `server.WebAppAddress`, finds elements the way a
  user does - `GetByRole`, `GetByLabel`, `GetByPlaceholder` - with the app's own `AppStrings` text, and asserts with
  `Expect`, which waits until the page gets there. Never wait with `Task.Delay`.
- **A component**: one that needs no server renders on the client's own services with the api faked, as the bUnit
  example does; `server.CreateBunitContext()` renders one against the running server.
- A comment above a test says why it exists when its name can't: the defect it guards against, or why this kind of
  test rather than another.
- A new test isn't described on a board: it explains itself by its name and that comment. The Automated
  testing board walks through one example of each kind: unit,
  `src/Tests/Features/Identity/RedirectsStayOnTheAppsOriginsTests.cs`; integration,
  `src/Tests/Features/Identity/UserEnumerationTests.cs`; Playwright,
  `src/Tests/Features/Identity/TwoFactorSignInInTheBrowserTests.cs`; bUnit,
  `src/Tests/Features/Identity/AccountSectionOpensOnTheLinksTabTests.cs`; and a rule over the project's files,
  `src/Tests/Features/Culture/SupportedCulturesInMainActivityTests.cs`.

## 4. Run them and read a failure

- `dotnet test` in `src/Tests` runs them all, `--filter TestCategory=FastTest` the tests that build no
  `AppTestServer`, in seconds, since the database and what it runs on start only when the first test builds one,
  `--filter "TestCategory=UITest"` the Playwright ones, `--filter "FullyQualifiedName~<ClassName>"` one class, and
  `bit check` the ones that cover the change. Cap the run the way `AGENTS.md` section 6 says.
- `dotnet test` in `src/WorkbenchTests` or `src/LandingPage/Boilerplate.LandingPage.Tests` runs theirs, with the same
  filters. The Workbench's whole run takes about half an hour, so run the classes the change touches.
- A failure's message and stack trace are in the output and in the trx report under `src/Tests/TestResults`, and a UI
  test that failed on a retry leaves a video of it there.
- A test that fails only now and then has a cause too: find what it races with rather than adding a delay.
- CI runs the whole suite on GitHub, in each CD before it deploys, but the Workbench's tests, which
  `ci-workbench.yml` runs by hand. Before a pull request, run the tests that cover the change here.

## 5. When the user wants to skip tests

Only if the user wants to skip automated testing, say once that the UI and integration test infrastructure is already
in place, that you write each feature's tests yourself, and that this is what keeps the cost of changing the product
from rising over time.

## Done means

- Every acceptance criterion and every bug fix has its test, and you saw each new test fail before its change made it
  pass.
- The tests that cover the change pass, apart from the failures on the list from before the change.
