# App settings

## Purpose

An admin changes the app's business settings on the App settings page, without a developer and without a deployment: the password rules, how long a code sent by email or SMS lasts, how long unconfirmed accounts are kept, what `/llms.txt` says about the app, whether pages are prerendered and how the app loads.
<!--#if (signalR == true)-->
It also sets how long a voice call with the AI lasts.
<!--#endif-->
Its Features group switches features off, or keeps them to signed-in users, the moment the business needs it, such as to cut a cost or close sign-up.
Technical settings, such as connection strings, keys and the email and SMS services, stay in `appsettings.json` and in the deployment's secrets and variables, and change with a deployment.

## Requirements

- **A setting is a property of one of the app's settings classes** (`ServerApiSettings`, `SharedSettings`, `ServerWebSettings`, `ClientCoreSettings` and the clients' own) that carries `[EditableSetting]`, with its group (`AppSettingGroup`) and the `AppStrings` keys of its name and, only where the name doesn't say enough, of its description. The property's `[Range]`, `[StringLength]`, `[RegularExpression]` and `[Required]` check a new value, on the page and on the server. A property of a class the app doesn't own, such as ASP.NET Core Identity's `PasswordOptions`, is marked on a metadata class that `[EditableSettingsMetadata]` names.
  - Acceptance: a value outside a setting's range is refused with the range's message, and a key no class marks editable, such as `WebAppRender:BlazorMode`, never changes the app, whoever saves it.
- **The page** (`/app-settings`, the `AppSettings_Manage` feature, elevated access, `sessions.md`) lists the settings by group, each with its name, its description, its value and the value it goes back to when reset. A duration is a number with its unit, a switch a toggle, a choice a dropdown, and a number where `-1` means no limit has a "No limit" box. Each setting is saved or reset on its own, and a value someone else saved since the page loaded is refused.
  - At its top it says that a user group or a user can get limits of its own on its Quota tab (`users-and-groups.md`), and links to the User groups and Users pages.
<!--#if (multitenant == true)-->
  - It starts on the current tenant's brand, name and domain (`tenants.md`), for whoever has `Tenant_Manage`, which opens the page too. `?view=tenant` opens it on the tenant rather than on the whole app, for a global admin.
<!--#endif-->
  - At its bottom it says that technical settings are changed in the GitHub repository's secrets and variables, by an AI agent or a developer, with a deployment without downtime.
  - Acceptance: an admin sets the minimum password length to 12, and the next password of 11 characters is refused; after a reset, `appsettings.json`'s value is back.
<!--#if (multitenant == true)-->
- **A tenant has values of its own** for the settings marked `Scope = AppSettingScope.Tenant`; every other setting is the whole app's (`Global`, the default). The `AppSettings` table's `TenantId` is null on the whole app's rows and a foreign key to its tenant on the others, unique indexes keep one row of a key for the whole app and one for each tenant, and a tenant's row overrides the whole app's for that tenant's members and for the anonymous visitors of its domain. What the app itself gives or pays for, such as how many of a user's devices have admin access at once or how long a voice call with the AI lasts, is the whole app's, so a tenant's admin can't raise it.
<!--#if (signalR == true)-->
  Today's tenant settings:
  - The assistant's name (`AssistantName`), part of the tenant's brand.
  - The AI chat's and the voice calls' switches, which a tenant only narrows (Feature switches, below).
<!--#endif-->
  - A tenant admin sees and changes only their tenant's values of tenant settings. Only a global admin (`Tenant_Manage_Global`) sees the whole app's settings and changes the whole app's values, and with a tenant selected, they switch on the page between the whole app's values and the tenant's.
  - Acceptance: a tenant's value reaches that tenant alone, while another tenant keeps the whole app's, and a tenant admin's attempt to change a whole app's value is refused.
<!--#endif-->
- **Feature switches**, in the Features group. A switch is a `bool`, on or off, or a `FeatureAccess`: Off, which keeps the feature from everyone, admins included; Signed-in users, who still need what their user group or user gives them, such as a call's minutes; or Everyone, visitors who aren't signed in included. `[AllowedValues]` on the property leaves out a state that makes no sense for it, on the page and on the server. The server enforces every switch, and the clients hide what a switch turns off, from the same values. A server action names a `FeatureAccess` switch in `[FeatureSwitch]`, which answers "This feature is turned off" while it is off and asks a visitor to sign in while it is for signed-in users, and a page wraps what it shows in `FeatureView`. Today's switches:
<!--#if (signalR == true)-->
  - **AI chat** (`FeatureSwitches:AiChat`, Everyone): Off hides the chat and the buttons that open it, and refuses its questions, images, dictation and read aloud; Signed-in users refuses visitors (`ai-chat.md`).
  - **Voice calls with the AI** (`FeatureSwitches:VoiceCalls`, Signed-in users; Off or Signed-in users only, since a visitor can't be given a call billed by the minute): The call button shows only to whom the switch lets call, so never to a visitor, and the server refuses anyone else a new call. The chat turned off turns calls off too. A call already under way isn't cut: it ends at its time limit.
<!--#endif-->
  - **Sign-up** (`FeatureSwitches:SignUp`, on): off, no way in creates an account (`sign-in.md`).
  - **Birthdate and gender** (`FeatureSwitches:BirthDateAndGender`, on): off, the profile doesn't ask for them, and what a user saved before stays (`profile-and-privacy.md`).
  - Acceptance: with sign-up off, signing up, or asking a one-time code or a magic link for a new address, creates no account, while an account that exists still confirms and signs in.
<!--#if (signalR == true)-->
  - Acceptance: with voice calls off, a new call is refused and never reaches the AI provider, and with the AI chat for signed-in users, a visitor's question never reaches the model.
<!--#endif-->
<!--#if (multitenant == true && signalR == true)-->
- **A tenant narrows the AI chat and voice calls for itself.** Of the whole app's value and the tenant's, the stricter applies, on the server, in prerendering and in every client. The page offers a tenant only the choices the whole app leaves open, and says so. Sign-up and Birthdate and gender are the whole app's alone: they are about an account, which belongs to no tenant.
  - Acceptance: a tenant turns the chat off, and its visitors and users see no chat button and are refused by the server, while every other tenant keeps the chat; a tenant's Everyone changes nothing while the whole app keeps the chat to signed-in users.
<!--#endif-->
- **BevTools' Features tab** (`AppFeaturesPanel`) shows each switch and each feature of `AppFeatures`, and whether it is on for the signed-in user now, for whoever supports a user. The switches are the values the app read when it started.
<!--#if (multitenant == true)-->
  - The switches a tenant may narrow are shown as they apply in the user's tenant.
<!--#endif-->
- **Read-only examples.** The Quota tab of the User groups and Users pages, and the App settings page, for settings and for feature switches, each have a collapsed Examples area: a few ideas of what the page can hold, such as projects a user can create, a maintenance banner or guest checkout, with a line saying they are examples and that a developer adds real ones in code. They can't be changed or saved. They are one list, `CapabilityExamples`' `examples`: a project deletes its rows to take them away.
- **A saved value applies at once on the server that saved it**, and within 5 minutes on every other instance of the server and on Server.Web. The web app picks it up from the next page it loads, and the apps on devices, and a web app whose service worker keeps its first page, from their next start: a running session keeps the settings it started with.
<!--#if (multitenant == true)-->
  - What a client reads of a tenant's own values it asks for each time it opens and after a switch of tenants (`tenants.md`), so the tenant's change needs no restart.
<!--#endif-->
  - Acceptance: after a change to a code's lifetime, the next email says the new lifetime, without a restart.
- **A change to a whole app's value purges every cached response**, on the server and on the CDN's edge, and again once every instance has loaded it, since a page cached in between may carry the old value. What is to be purged is saved with the change, and a job purges it at once; a purge that Redis or the CDN refuses is sent again every 5 minutes until it is confirmed, so an old copy doesn't outlive the change.
<!--#if (multitenant == true)-->
  - A tenant's value purges that tenant's cached responses alone, at the same two moments (`tenants.md`).
<!--#endif-->
- **Turning Prerender pages on or off** changes the pages at once, but whether the server checks sign-in before it renders a protected page follows it only from the server's next start (`Program.Middlewares`). In between, the page's own check (`AppRoutes`) still refuses a visitor who isn't signed in.

## Decisions

- **The settings classes are the catalog.** The page and the server find the editable settings by reflection over the classes the app already reads them through, instead of a list of their own, so a new setting is one attribute on the property that already reads it. The api describes the server's settings, and the page adds those of the classes it runs with and, in the browser and the apps on devices, Server.Web's from its `/app-settings-catalog`.
- **Business settings only.** A setting earns the attribute when someone who isn't a developer understands it. A business setting's default, and a quota's ceiling, live in configuration, never in code, and a value that both the client and the server read goes in `Shared/appsettings.json`.
- **The server keeps every row in memory.** `AppSettingsStore` loads the table when the server starts, every 5 minutes (`AppSettingsRefresher`), so a save on another instance reaches this one, and at once after a save here. The whole app's values feed `AppSettingsConfigurationProvider`, the last configuration source, so `IConfiguration` and `IOptionsMonitor` see them. Only the keys the process's settings classes mark editable get through it, so a saved row never reaches a connection string or a key.
- **`ServerApiSettings` and `ServerWebSettings` are scoped**, from `IOptionsMonitor<T>.CurrentValue`. `SharedSettings`, `ClientCoreSettings` and `ClientWebSettings` resolve to them. A singleton, a middleware that runs before authentication and code that runs once at startup read `IOptions<T>` instead.
<!--#if (multitenant == true)-->
  - `ServerApiSettings` has the request's tenant's values on top, bound once for each tenant until a value changes. A singleton that needs a tenant's value gets it from the request that starts its work.
<!--#endif-->
<!--#if (multitenant == true)-->
- **A scope without a request gets the whole app's values**, such as a Hangfire job, or a SignalR call that doesn't set `IHttpContextAccessor`: a hub that reads a tenant setting sets it itself, as `AppHub.Chatbot` does.
- **A setting can be per tenant only where a tenant's value reaches who reads it**: on the server, or in `TenantProfileDto`, the one answer that carries a tenant's values to prerendering and the clients. Server.Web and the clients read every other setting as the whole app's, so a test checks that each `Scope = Tenant` setting they share is in that answer. `GetClientValues` stays the same for everyone.
<!--#endif-->
- **Server.Web**: with the api integrated, it shares the api's configuration source; with the api standalone, `ServerWebAppSettingsRefresher` fetches the anonymous `GetClientValues` when it starts and every 5 minutes. Nothing in them is secret: `GetClientValues` leaves out the server's own settings.
- **The clients never wait for the values at startup.** They read a stored copy synchronously, where it overrides the built-in `appsettings.json`: the web app from local storage, which every page Server.Web serves writes before Blazor starts, unless the app fetched newer ones since that page was rendered (a service worker may keep it for weeks), and the apps on devices from their own storage. In every app `SavedAppSettingsService` fetches them in the background for the next start. A copy a client can't read, whatever the reason, is written to its console, and the client starts with its built-in values. The copy holds configuration keys and values, so it needs no version.
- **Feature switches are settings**, not a system of their own: a switch is one `[EditableSetting]` property of `SharedSettings.FeatureSwitches`, so it reaches the server, Server.Web and the clients the way every setting does, and a project adds one the same way. Who has a feature stays with the user groups and users (`users-and-groups.md`); a switch decides whether the feature runs at all, and whether visitors get it, which a user group can't say.
<!--#if (multitenant == true)-->
- **A tenant's switch only narrows**. An ordinary tenant value overrides the whole app's, so a tenant could turn on what the whole app turned off, such as to stop a cost. `AppSettingsCatalog.OpensMore` is the one rule both the server and the page follow. A tenant's wider value is kept, not refused, so it counts again once the whole app opens the feature.
<!--#endif-->
- **No Azure App Configuration code.** `AppSettingsConfigurationProvider` is a plain configuration source, which a project that moves the whole app's values there replaces.

## Open questions
