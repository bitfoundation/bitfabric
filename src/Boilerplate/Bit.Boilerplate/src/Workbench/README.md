# Workbench

The Workbench is where you and your AI agent build the app together. A page is designed here before the app builds it:
the Workbench runs pages on sample data, with the components, the theme and the styles of this project, and shows them
on phones, tablets and desktops side by side, in light and dark, in every language the app speaks and in every state the
data can be in. It also makes the screenshots the App Store, Google Play and the Microsoft Store ask for, and it is
where an agent shows how its long tasks, like a first deployment or a new feature, are going and asks you what it needs.

It starts with pages made by the bit platform team, such as an AI assistant and the Theme page with this app's design
system, next to this app's own pages and one of the landing page's samples, and fills up with this project's own pages
as they are designed. Its demo, [workbench.bitfabric.co](https://workbench.bitfabric.co), shows more: every design
system bit Boilerplate offers, side by side on the Theme page, pages and boards about made-up businesses, and sample
Progress tasks.

## Run it

- `dotnet watch --artifacts-path ../../artifacts/workbench` in this folder, then open the address in
  `Properties/launchSettings.json`. It runs this way only, not from an app host. The artifacts path keeps its build apart
  from every other build, so your editor and the tests build while it runs.
- Edits to `.cs`, `.razor`, `.scss` and `.ts` files show up while it runs. A `.resx` edit needs a restart.

Running under `dotnet watch` is the Workbench's dev mode, which is how its agent skill starts it. Only in dev mode do
Inspect and Edit text write into the code, the review take page statuses, and the agent connect. Any other copy,
like a published demo or the plain `dotnet run` bit CLI starts, has no hot reload to show a change and no agent to answer a
comment, so those stay read-only there, and a small notice on every page says no agent is connected. The rest works:
comments, the pages and their states, what a visitor changes on a page, which stays in their browser, screenshots and
checks.

Its server and its pages send their logs, traces and metrics the way the app's do, sampled the same way
(the Logging, OpenTelemetry and health checks board, `/boards/logging-telemetry-health`): to the Aspire dashboard while the app runs with `aspire start`, as `Properties/launchSettings.json`
points the `OTEL_` variables at it, and to Application Insights when a build wrote its connection string in.

Screenshots are taken by a headless Chromium-based browser on the machine that runs the Workbench: Playwright's own
Chromium when it is installed, otherwise Microsoft Edge or Google Chrome. To install Playwright's Chromium, run
`pwsh bin/Debug/net11.0/playwright.ps1 install chromium` here after a build.

## What it offers

- **Home page**: the agents' tasks, the pages with thumbnails, and why the Workbench exists.
- **`/progress`**: every long task your agents run, one per chat, side by side: its steps with the ones only you can
  take, what the agent does now, its notes and links, its activity and the report it ends with. A question it asks you
  is answered there with a click, a few words or your voice, a step of yours is marked done with a button, you can write
  to it, remove a note or a line of its activity you don't need, or stop the task; it gets each one at once. A task written in Persian
  or Arabic reads right to left, English terms and all. A new question plays a sound, unless the Workbench is muted, and
  the tab's title counts what waits for you. With no task yet, it says what will show there, and anyone neither at this
  computer nor invited to review sees no task.
- **Boards**: a section of their own, next to Pages and Progress, where your agent shows you something instead of
  a long answer in the chat, such as options compared side by side or how this project ships, visual first and
  in few words, with the app's own components and theme, in light and dark and on every device. How this project ships
  comes with it, next to guides to each part of the project; ask your agent to show you something, and its board shows up under Boards, at an address you can come back to. Its
  `boards` skill builds them. Each board shows its version, which opens what changed in each one, in the board's language; hover a date for its time.
  A board that asks you to pick, like which providers to set up, has a Submit button at its foot, «ثبت» on a board in Persian: what
  you pick goes into a file of that board's as you go, `Boards/<board>.json` in the Workbench's folder next to the review,
  where your agent reads it, and Submit tells your agent you're done.
- **Dictation**: the microphone next to a comment, a reply, an answer or a message turns speech into text, with the
  browser's own speech recognition, in the language its menu picks.
- **`/pages/<page>`**: one page with its tools. Pick the device, its orientation and frame, the data state
  (live, loading, empty, error, mixed or slow), the signed-in state, the app's navigation, a colored background with a
  caption for store screenshots, the theme (Auto, the default, shows the Workbench's own) and the language. Compare
  devices, themes, languages, data states or accounts side by side, download screenshots, and copy a link that opens the
  same views.
- **Any size**: drag the edge or corner of a view, or type its size. The bar above each view shows the app's
  breakpoints, the same ones its styles and components switch at, and snaps the view to one of them.
- **This page**: a page can offer design options to compare (a table or cards, say) and switches for its own cases, like
  how many items there are or how long the names are.
- **Try the theme**: another primary color on this view only.
  Text size, reduced motion, increased contrast and color blindness are a switch away too.
- **Modes**: Comment pins a note on any spot of the page, Inspect names the component under the pointer with its size,
  spacing, font and the theme colors it uses, and Edit text changes a text in every language, straight into the
  translation files. A click in Inspect mode opens the component's parameters, the ones it inherits too, its styles
  and classes and the CSS variables it uses: a change is written into its tag in the code, and hot reload shows it.
- **Review**: the comments of every view as a list with a status for the page (draft, in review, approved, built). Your
  agent answers on each comment, shows its plan as a checklist and ticks it as it goes.
- **Checks**: an accessibility check of the selected view (axe-core) and a search for colors that don't come from the
  theme, on the page and on each tab, panel and menu it opens. Send a finding to your agent as a comment pinned on its
  element, or all of them as one prompt with **Export all**.
- **Review sheet**: every view, its settings and the comments in one HTML or PDF file to send around.
- **`/preview/<page>`**: the page alone, with its settings in the query string. This is what each view shows.

The Workbench remembers the views you had open, and each view remembers what was done on its page (a search, an open
panel, an accent color), so a reload or a restart comes back to the same place. A screenshot carries that
too: it shows the view as it was when the button was pressed.

On a phone the view fills the screen, with the comment and tools buttons in the header, and every setting reaches it as it does on a wider screen; its tour still shows everything, one part at a time.

## Add a page

1. Make a folder for it under `Components/Pages/`, with the page, its parts and a `Data` folder holding its own models
   and an in-memory service. Load data through the scenario state, so the data-state switches reach the page.
2. Keep what the user can change on the page in a bit Blex store of its own, so it survives reloads and reaches the
   screenshots.
3. Add the page to `Infrastructure/Services/WorkbenchPageCatalog.cs`.
4. Put its text in a `<Page>Strings.resx` in its folder, and the texts its catalog entry names in
   `Resources/WorkbenchStrings.resx`. The build makes all of the Workbench's `*Strings.resx` files the one
   `WorkbenchStrings` class.

The page uses the project's components and theme the way any page of the app does, and calls nothing the app's server
provides. When the design is approved, the page is rebuilt in the app the way the rest of the app is built and gets
real data; its Workbench code is a design, not something to copy over as it is.

An AI agent working on this project does all of this through its `workbench` skill, and offers to design a new page here
first when it plans one. It can also bring one of the app's existing pages in, for screenshots or a redesign.

## Review with your agent

The comments, page statuses and the agents' tasks live in a bit Bcrdt document the Workbench keeps in your own
folder, outside the repository: `bit-workbench` in your local application data, under a folder named after the project
and shared by every worktree of the same clone. So the review outlives rebuilds, restarts and a move to another worktree
or branch, and stays on your machine; the review sheet is the way to send it around. A copy outside git keeps it
in `App_Data/Reviews` next to it instead, and a published one only in memory, so its comments go when it stops. One Workbench runs at a time, and every chat working on the project
uses that one, whichever worktree or window it works in: `GET /api/workbench` tells an agent which working tree and branch
it shows. While it runs, it lists itself in `~/.bitplatform/workbenches/<port>.json`, where bit CLI finds every Workbench
running from the project for bit's VS Code extension, which reads their boards, pages and tasks from `/api/boards`,
`/api/pages` and `/api/progress`. Every browser that has the page open holds a copy and sees changes as they happen, whether
they come from you or from your agent. The agent reaches the same document through the Workbench's HTTP endpoints under
`/api/review`. While it works on the Workbench it listens without being asked: a new comment reaches it as you send it, it
changes the page, hot reload shows the change in your view, and it replies and ticks the comment. Each reply plays a short sound, and with "Notify me"
turned on, in the Review tab or under a task's message field, it also shows a notification, on a phone too. What you have
typed but not sent stays in its browser tab, per page, reply, task and question, until you send it; a secret never does.

The agents' tasks live in the same document. An agent starts one and keeps it current under `/api/progress`, and waits
there for your answers. Only this machine, or a browser an invite link was opened in, sees the real tasks and answers
them; anyone else sees none.

The endpoints your agent uses answer only this machine, and only in dev mode. Your agent hears you, and whoever opened
an invite link you sent: their comments and answers are marked as a guest's.

Comments can be written in every copy, and while no agent is connected each one says what happens next. On this machine
they go into the review, even outside dev mode, and wait there for the agent. Anywhere else, through a shared link or a
public address, the review's own comments, replies and statuses can only be read, the agent shows as offline, and a
visitor's comments stay in their tab until it reloads.

## How it stays in step with the app

- It references `Client.Core`, so the theme, the styles and the components are the app's own.
- Every page is drawn in the app's own frame, `AppShell`: its menu, header, account menu and bottom bar show the
  signed-out, signed-in and multi-account states on the stand-ins in `Infrastructure/Services/StandIns`.
- The host page in `Components/App.razor`, what `PreviewSurface.razor` puts around a page and the storage service start
  with `[mirror]` comments naming the app's originals, which name them back.
- The app's pages in the list are the app's own components, not copies: `Infrastructure/Services/WorkbenchPageCatalog.cs`
  names them, and the stand-ins in `Components/Pages/AppPages` and `Infrastructure/Services/StandIns` answer in place of
  the server. A page is copied here only to redesign it.
- Packages the Workbench needs are referenced here only, so the app's own size does not change.

## Sharing it

On this machine, the Share button in the header asks the connected agent for a public link to the Workbench, open only
to the email addresses you write in its dialog: Cloudflare emails each visitor a code before the page opens. The agent
makes it with `bit share` on the address your browser has the Workbench at, and the dialog shows it with its QR code,
to the page you are on, until Stop sharing ends it. The link works while your machine, the Workbench and `bit share`
keep running. The dialog also picks the link they get: View only, or View and comment, which adds the invite key so
their comments reach the agent; through a View only link, what they comment stays in their own tab. A link to a
Progress page always adds the key, as only an invited browser sees the agents' tasks there. A browser that
once opened a View and comment link keeps its invite for 30 days, through a View only link too, unless you delete
`reviewer-key.txt` in the Workbench's `bit-workbench` folder (above), which revokes every invite.

The Workbench is not deployed with the app. To show a page to someone else while you go on working, publish it to a
folder, run it from there and ask your agent for a link to that copy, or run `bit share <port> --allowed-mail <email>`
yourself. To keep it online, publish it like any ASP.NET Core app to a server that has a Chromium-based browser for the screenshots. The
`Screenshots` section of
`appsettings.json` caps how many captures run at once and how many each client may ask for per minute.
