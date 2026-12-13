# Features

What this project already does, one line each, with the spec that says more where there is one. It has more than 350 business features and this list holds the main ones, so before building something, search its keywords here, in `specs/` and in the code.

## Apps on every platform

- **Web app**: prerendered pages that open fast and that search engines read, installed as a PWA that updates in the background (`specs/apps.md`).
- **Android, iOS and macOS apps**: .NET MAUI Blazor Hybrid apps of the same pages, with full access to the device: camera, files, notifications and more (`specs/apps.md`).
- **Windows app**: a Windows Forms app of the same pages that updates itself with Velopack (`specs/apps.md`).
<!--#if (framework == 'net11.0')-->
- **Kiosk mode**: the Windows app alone fills the screen and can't be left, for shops, receptions and kiosks (`Kiosk:Enabled`, `specs/apps.md`).
<!--#endif-->
- **Linux app**: the same pages on Linux, on .NET MAUI's GTK backend (`Boilerplate.Client.Linux`).
- **Force update**: an app below its platform's minimum in `SupportedAppVersions` is asked to update before it carries on (`specs/apps.md`).
- **Links that open the app**: Universal Links and App Links open a link in the installed app, on the same page, and in the browser otherwise (`specs/apps.md`).
- **Store review prompt**: the Android, iOS and macOS apps ask for a store rating once, right after the user updates their profile (`specs/apps.md`).
<!--#if (multitenant == true)-->
- **Many companies, one app**: multi-tenancy, where each company sees only its own data, and a user who belongs to several switches between them (`specs/tenants.md`).
<!--#endif-->

## Sign-in and accounts

- **Sign-up and password sign-in** with an email or a phone number (`specs/sign-in.md`).
- **One-time codes and magic links**: a code by email or SMS, the SMS code filling itself in, and an email that carries a link and the code (`specs/sign-in.md`).
- **Two-step sign-in**: a code by SMS, email or an authenticator app (`specs/sign-in.md`).
- **Social sign-in**: Google, Microsoft Entra ID, Apple, Facebook, GitHub and X, each offered once its settings are filled in (`specs/sign-in.md`).
- **Enterprise single sign-on**: Keycloak, whose groups and attributes become the user's groups and features (`specs/sign-in.md`).
<!--#if (aspire == true)-->
  - In development, a Keycloak with demo accounts starts with the app.
<!--#endif-->
- **Passkeys**: Face ID, fingerprint and Windows Hello, without a password (`specs/sign-in.md`).
<!--#if (framework == 'net10.0')-->
  - On .NET 10 the Android, iOS and macOS apps offer none: MAUI's passkeys come with .NET 11.
<!--#endif-->
- **Sign-in dialog**: signs the user in without leaving the page, so a half-filled form or a chat carries on (`SignInModalService`, `specs/sign-in.md`).
- **Back on the same page**: every way in, a link opened on another device included, lands on the page sign-in started from (`return-url`, `specs/sign-in.md`).
- **Several accounts on one device**: switch between them without signing out, each one optionally behind a PIN (`specs/sign-in.md`).
- **Sessions**: every device the user is signed in on, listed in Settings and revoked one by one (`specs/sessions.md`).
- **Elevated access**: the user proves it's them again right before a sensitive action, and isn't asked again for 5 minutes (`specs/sessions.md`).
- **Privileged sessions**: a cap on how many devices reach the high-value pages at once, as streaming services do (`specs/sessions.md`).
<!--#if (captcha == "reCaptcha")-->
- **reCAPTCHA**: Google reCAPTCHA keeps bots out of sign-up (`specs/sign-in.md`).
<!--#endif-->

## Users, groups and the admin panel

- **Users and User groups pages**: the people of the app, their groups and what each may do (`specs/users-and-groups.md`).
- **Features by user group**: a feature is something a user may do, given by their groups, so admins, early adopters and higher plans each see their own (`AppFeatures`, `specs/users-and-groups.md`).
- **Quotas**: how much a user gets, a number given by their groups (`AppQuotas`, `specs/users-and-groups.md`).
<!--#if (notification == true || signalR == true)-->
- **Notify a user group**: a message to every member, on each device whose notifications are on (`specs/push-notifications.md`).
<!--#endif-->
<!--#if (module == "Admin")-->
- **Dashboard**: KPIs and charts, with widgets the user reorders, resizes and hides (`specs/products.md`).
<!--#if (signalR == true)-->
  - Products per category updates live as anyone changes the catalog.
<!--#endif-->
- **Categories and Products pages**: data grids to search, sort and page through, and a product form with a picture cropped in the image editor (`specs/products.md`).
<!--#endif-->
<!--#if (module == "Sales")-->
- **Online store**: a home page of products, a page per product that search engines read, and Buy (`specs/products.md`).
<!--#endif-->
<!--#if ((module == "Admin" || module == "Sales") && (database == "PostgreSQL" || database == "SqlServer"))-->
- **Search by meaning**: products are found by what they mean, not only by their words, with the vectors in the app's own database (`specs/search.md`).
<!--#endif-->
- **No lost changes**: an entity with a `long Version` refuses a save made from a stale copy, so one person's change never wipes out another's.
- **Background jobs**: Hangfire runs scheduled and queued work, with its dashboard at `/hangfire`.

## Other apps and AI assistants

- **Sign in from your AI**: the app is an OAuth 2.1 authorization server, so an AI or another app acts for a user once they approve it (`specs/connected-apps.md`).
<!--#if (signalR == true)-->
- **MCP: your app inside their AI**: `/mcp` gives a user's own AI app the AI chat's tools (`specs/connected-apps.md`).
<!--#endif-->
- **dev-mcp**: `/dev-mcp` lets the team's AI read a deployment's logs, traces, data, health and jobs, read-only (`specs/connected-apps.md`).
<!--#if (signalR == true)-->

## AI assistant

- **Stays on topic**: it answers about the app only, in the user's language, fitted to their device and time zone (`specs/ai-chat.md`).
- **Acts on the app**: it opens pages, changes the theme or language, signs the user in and reads the last error on their device (`specs/ai-chat.md`).
- **Human in the loop**: an action it can't undo waits for the user's tap on an approval card (`specs/ai-chat.md`).
- **Hands over to a person**: when it can't help, a contact form drafted with its summary of the conversation (`specs/ai-chat.md`).
- **Pictures, dictation, read aloud and voice calls** (`specs/ai-chat.md`).
- **System prompts page**: admins change how it behaves, with no new release (`specs/ai-chat.md`).
- **Ready for AI agents**: built on Microsoft Agent Framework, with tools the server runs (`AppChatbot`).
<!--#if (module == "Sales" && (database == "PostgreSQL" || database == "SqlServer"))-->
- **Product cards**: it searches the products by meaning and shows the best matches as cards (`specs/ai-chat.md`).
<!--#endif-->
<!--#if (module == "Admin")-->
- **Picture check**: an AI refuses a product picture that doesn't fit and writes the alt text of one that does (`specs/products.md`).
<!--#endif-->
<!--#endif-->

## Languages and time

- **Eleven languages**: English, Arabic, Danish, German, Spanish, Persian, French, Hindi, Dutch, Swedish and Chinese (`specs/languages.md`).
- **Right to left**: in Persian and Arabic the whole app turns right to left (`specs/languages.md`).
- **Time zone and calendar**: each user picks a time zone in the app's menu, and every date follows it, in their calendar (`specs/languages.md`).
- **AI translator**: missing translations are filled in by AI as the app deploys (`Bit.ResxTranslator.json`, `specs/languages.md`).
- **Found in every language**: each language has addresses of its own, which search engines index (`specs/languages.md`).

## Reaching users

- **Emails and SMS** from the app, with its logo and name, in the reader's language and direction (`specs/sign-in.md`).
<!--#if (notification == true)-->
- **Push notifications**: Web Push, Firebase Cloud Messaging and APNs, free of charge, and a tap opens the page the push names (`specs/push-notifications.md`).
<!--#endif-->
<!--#if (signalR == true)-->
- **In-app messages**: live messages to the open app, as a system notification or a snack bar (`specs/push-notifications.md`).
<!--#endif-->
<!--#if (ads == true)-->
- **Rewarded ads**: users earn something by watching an ad to its end, after their consent (`specs/ads.md`).
<!--#endif-->
- **Status notice**: the app reads its status page and tells its users, in their language, when something is broken or maintenance is planned (`StatusPageNotice`).

## Privacy

- **Profile**: name, birth date, gender and a picture the user crops in the image editor (`specs/profile-and-privacy.md`).
- **New email or phone number**: it takes two proofs, and signs every device out (`specs/profile-and-privacy.md`).
- **Download personal data**: a zip of everything the app keeps about the user, and why (`specs/profile-and-privacy.md`).
- **Delete the account**: the user erases it, with everything held under it, by themselves (`specs/profile-and-privacy.md`).
<!--#if (appInsights == true || ads == true)-->
- **Consent per purpose** for what the app doesn't need to work, asked in a banner that doesn't block the app (`specs/profile-and-privacy.md`).
<!--#endif-->

## Designing in the Workbench

- **Design with the real thing**: pages drawn on sample data with the app's own components and theme, before any server code (`src/Workbench`, the `workbench` skill).
- **Every state, every device**: ready, loading, empty and failed, on phones, tablets and desktops side by side, in light, dark and right to left.
- **Review comments**: pinned on the page, they reach the AI as they are written.
- **Store screenshots**: App Store, Google Play and Microsoft Store images, pixel-exact, with a colored background and a caption.
- **Boards**: what the AI shows as a page instead of a long answer, such as options side by side or how pages lead to one another (the `boards` skill).
- **Progress page**: a long task's steps as the AI works through them, and the questions only the user can answer.

## Landing page

- **A landing page that scores 100**: nine samples and a gallery, prerendered, in every language, with its own AI chat and a waitlist (`src/LandingPage`, `specs/landing-page.md`, the `landing-page` skill).

## Components and libraries

- **bit BlazorUI**: 100+ components and 2,300+ icons, a data grid, a full calendar, charts, a map, a PDF viewer, a resumable file upload and a resource timeline among them, each in the project's theme.
- **Image editor**: crop, rotate, resize and draw on a picture in the app (bit Bmage, `ImageEditorService`).
- **More bit libraries**, which AGENTS.md lists, such as a barcode scanner (bit BbScanner), ready to add when a request needs one.

## The AI's skills

- **AI as your developer**: the `ai-dlc` skill builds each feature as an experienced team would: questions, a plan, a design to approve, then code with automated tests.
- **Rebrand**: the app takes the look of a site or a design the user likes (the `rebrand` skill).
- **Port**: an app the user already has is brought over, feature by feature (the `port` skill).
- **Deploy**: to the user's own server and domain, securely and at a low cost (the `deploy` skill).
- **Troubleshoot**: a problem on the live app is found without changing anything there, and fixed with a test (the `troubleshoot` skill).
- **Always up to date**: each new template version comes into the project, keeping the team's own changes (the `template-diff` skill).
- **Works with every agent**: Copilot, Codex, Claude Code, Gemini, Antigravity and Cursor read the same AGENTS.md and skills, on macOS, Windows and Linux.

## Fast, safe and watched

- **Caching**: `[AppResponseCache]` keeps an answer in the browser, the server and the CDN in front of it, so users wait less and the server does less.
<!--#if (cloudflare == true)-->
- **Cloudflare**: its edge cache is purged when the data behind a cached page changes, and it gives each session its city and country.
<!--#endif-->
- **Telemetry**: logs, traces and metrics from the browser, the apps and the server, with bit Belemetry and smart sampling.
<!--#if (sentry == true)-->
- **Sentry**: errors from the server and every app as Sentry issues, and crash reports from the MAUI app.
<!--#endif-->
<!--#if (appInsights == true)-->
- **Application Insights**: the app's logs, traces and errors in Azure Monitor.
<!--#endif-->
- **Health checks**: every part the app depends on is checked, in a report the team and bit Fabric read (`AddServerApiHealthChecks`).
- **Everything it runs**: the landing page, blog and docs listed in `HealthChecks:Websites` are checked with the app, whatever they're built with (`WebsiteHealthCheck`).
- **Email that reaches the inbox**: the sender domain's SPF and DMARC are checked with the rest, so codes and receipts don't land in spam (`EmailDeliveryHealthCheck`).
- **Zero downtime deployment**: the new version starts beside the old one and takes over once it answers as healthy (the `deploy` skill).
- **Behind closed doors**: the `deploy` skill serves the app through a Cloudflare Tunnel with no inbound port open, with DDoS protection, and the team's tools behind Cloudflare Access.

## bit Fabric watches the live app

These run in bit Fabric, not in this code, which reads the app's health report through the `/bitfabric` resource (`specs/connected-apps.md`).

- **Health monitoring**: the app's health report read from several regions, with alerts that say what broke for its users.
- **Scanners**: security, performance, SEO and accessibility, after every deployment and every week, each finding with a fix the AI applies.
- **Status page**: on the app's own domain, the one the app's status notice reads.
- **Alerts**: in Slack, Teams and Discord, and by push, email and SMS.

## How it's built

<!--#if (database == "PostgreSQL")-->
- **Database**: PostgreSQL, through EF Core.
<!--#elif (database == "SqlServer")-->
- **Database**: SQL Server, through EF Core.
<!--#elif (database == "MySql")-->
- **Database**: MySQL, through EF Core.
<!--#elif (database == "Sqlite")-->
- **Database**: SQLite, through EF Core.
<!--#else-->
- **Database**: an EF Core provider of the team's choice.
<!--#endif-->
<!--#if (filesStorage == "S3")-->
- **File storage**: S3, through FluentStorage.
<!--#elif (filesStorage == "AzureBlobStorage")-->
- **File storage**: Azure Blob Storage, through FluentStorage.
<!--#elif (filesStorage == "Local")-->
- **File storage**: a folder on the server, through FluentStorage.
<!--#else-->
- **File storage**: a FluentStorage provider of the team's choice.
<!--#endif-->
<!--#if (api == "Standalone")-->
- **API**: a server of its own, apart from the web server.
<!--#else-->
- **API**: served by the web server itself, as one deployment.
<!--#endif-->
<!--#if (aspire == true)-->
- **.NET Aspire**: the AppHost starts the app with everything it depends on, and its dashboard shows the logs and traces.
<!--#endif-->
<!--#if (redis == true)-->
- **Redis**: the distributed cache, Hangfire's storage, the SignalR backplane and the distributed lock.
<!--#endif-->
<!--#if (offlineDb == true)-->
- **Offline data**: an EF Core database on the device that keeps working without a connection and syncs when it's back (`specs/todo.md`).
<!--#endif-->
<!--#if (brouter == true)-->
- **bit Brouter**: nested routes, route guards, data loaders, pages kept alive and view transitions.
<!--#endif-->
<!--#if (theme == "Fluent2")-->
- **Design system**: Fluent 2, in light and dark.
<!--#elif (theme == "Fluent")-->
- **Design system**: Fluent, in light and dark.
<!--#elif (theme == "Cupertino")-->
- **Design system**: Cupertino, in light and dark.
<!--#elif (theme == "Material")-->
- **Design system**: Material, in light and dark.
<!--#endif-->
