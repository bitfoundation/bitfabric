## Welcome!

Thank you for creating a new project with bit Fabric! We appreciate your trust in our platform and are excited to see what you'll build.

## On another computer, or a teammate's

Open [bitfabric.co/setup](https://bitfabric.co/setup), paste this repository's address and copy the line it gives for that
computer into a terminal there. It installs what's missing, clones the project, signs in to GitHub in the browser when the
repository is private, gets the project ready and opens it in VS Code.

## Seeded accounts

So that the app is usable and testable the moment it is generated, the database seed
(`src/Server/Boilerplate.Server.Api/Features/Identity/Configurations/UserConfiguration.cs`) creates
pre-confirmed accounts whose password is **`12345678`**:

| E-mail | Password | Role |
|---|---|---|
| `test@bitfabric.co` | `12345678` | `g-admin` - global administrator |
<!--#if (multitenant == true)-->
| `willow-admin@bitfabric.co` | `12345678` | `t-admin` of the seeded `willow` tenant, which every host shows that is no other tenant's |
| `willow-user@bitfabric.co` | `12345678` | member of the seeded `willow` tenant, in its `members` group |
| `summit-admin@bitfabric.co` | `12345678` | `t-admin` of the seeded `summit` tenant |
| `summit-user@bitfabric.co` | `12345678` | member of the seeded `summit` tenant, in its `members` group |
<!--#endif-->

These passwords are for development and are not for Production: the first deployment still creates the accounts, so
change the passwords right after it.


## Before you go live

A new project comes with samples. Outside Development the server doesn't start before the first two are yours; replace or
remove the others as they apply to your app:

- **Your company**, which the terms page names as responsible for your users' data: `Company` in `src/Shared/appsettings.json`.
- **The sender of the app's emails**: `Email:DefaultFromEmail`, in `src/Server/Boilerplate.Server.Api/appsettings.json` or in
  the deployment's settings.
- **The terms and privacy page** (`src/Client/Boilerplate.Client.Core/Components/Pages/TermsPage.razor`): how long you keep
  technical logs, and who else receives your users' data. Have a lawyer read it.
- **The logo**: `bit-logo.svg` in `src/Client/Boilerplate.Client.Core/wwwroot/images`, `bit-logo.png` (the emails' logo)
  and `bit-icon-512.png` in `src/Client/Boilerplate.Client.Web/wwwroot/images/icons`, each client's `wwwroot/favicon.ico`,
  and `appicon.svg` and `splash.svg` in `src/Client/Boilerplate.Client.Maui/Resources`. Keep the files' names.
- **The home page**, which introduces bit Fabric: `src/Client/Boilerplate.Client.Core/Components/Pages/Home`.
<!--#if (signalR == true)-->
- **The AI assistant's instructions**, which link to the apps of bit's demo: the *System prompts* page of the app.
<!--#endif-->
<!--#if (multitenant == true)-->
- **The sample tenants**: `src/Server/Boilerplate.Server.Api/Features/Tenants/TenantConfiguration.cs`.
<!--#endif-->
<!--#if (module == "Sales")-->
- **The sample products, with their reviews and ratings**: `src/Server/Boilerplate.Server.Api/Features/Products/SampleCatalog.cs`.
  If your country asks for it, say beside the prices whether they include tax and delivery.
<!--#elif (module == "Admin")-->
- **The sample products**: `src/Server/Boilerplate.Server.Api/Features/Products/SampleCatalog.cs`.
<!--#endif-->
<!--#if (ads == true)-->
- **The ad unit**, Google's own sample: `AdUnitPath` in `src/Client/Boilerplate.Client.Core/appsettings.json`.
<!--#endif-->
- **The installed web app's** id, description and colors: `src/Client/Boilerplate.Client.Web/wwwroot/manifest.json`.
- **The apps that open your links**: `assetlinks.json` and `apple-app-site-association.json` in
  `src/Client/Boilerplate.Client.Web/wwwroot/.well-known` name bit's demo apps.
- **The landing page's** company, legal texts, people, ratings and links: the sample you keep, in
  `src/LandingPage/Boilerplate.LandingPage.Client/Components/Pages`.

## Monitoring your project

Register your project at [bitfabric.co](https://bitfabric.co) for health checks and monitoring, SLA tracking, accessibility
and performance checks, a status page and more.

## Documentation

To help you get started, we have comprehensive documentation available. You can find detailed guides, samples, and more at:

[bitfabric.co](https://bitfabric.co)

If you have any questions, ask your AI agent: it reads this project's instructions and skills. You can also ask the
assistant at [bitfabric.co](https://bitfabric.co), by chat or by voice.

The **bit platform** team.
