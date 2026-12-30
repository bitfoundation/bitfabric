# Features

What this project already does, one line each, in the groups of bit Fabric's Feature Audit checklist, with the spec that says more where there is one. A feature marked bit Fabric or bit CLI is done by that tool, not by this code. One marked with a package comes from that package: install it when a page needs it; bit's packages are tested with this project. One that comes with a template option this project was created without says so: the `template-diff` skill brings it in.

## Platforms & devices

- **Web app** (`specs/apps.md`): Runs in any modern browser, with nothing to install.
- **Android app** (`specs/apps.md`): A native app for Android phones and tablets.
- **iOS app** (`specs/apps.md`): A native app for iPhone and iPad.
- **Windows app** (`specs/apps.md`): A native desktop app for Windows.
- **macOS app** (`specs/apps.md`): A native desktop app for Mac.
- **Linux app** (`specs/apps.md`): A desktop app for Linux.
- **Installable web app (PWA)** (`specs/apps.md`): The website installs to the home screen or desktop and opens like an app.
- **Tablet layouts**: Screens use a tablet's space instead of a stretched phone layout.
- **Older Windows versions**: The Windows app runs on versions companies still use, back to Windows 7.
<!--#if (framework == 'net11.0')-->
- **Kiosk mode** (`specs/apps.md`): The Windows app runs locked full screen on a shared device.
<!--#else-->
- **Kiosk mode**: The Windows app runs locked full screen on a shared device. This project was created without it: the `template-diff` skill brings it in with `framework == 'net11.0'`.
<!--#endif-->
- **Outdated WebView check** (`specs/apps.md`): Android users with an outdated system WebView are sent to update it.
- **Signed desktop installer** (`specs/apps.md`): Desktop users download a signed installer from your own site.
- **Deep links** (`specs/apps.md`): A link opens the right screen in the installed app, or the web page when it isn't installed.
- **Sign-in through the system browser**: Mobile and desktop apps finish social sign-in in the system browser, as providers require.
- **Notches and system bars**: Layouts stay clear of notches, rounded corners and system bars.
- **Online and offline awareness** (`specs/apps.md`): The app notices a lost connection and tells the user.
- **Camera and photos**: Takes a photo or picks one from the device's gallery.
- **Device files**: Opens and saves files on the device.
- **Clipboard**: Copies and pastes text and images.
- **QR and barcode scanning** (Bit.BbScanner): Scans QR codes and barcodes with the camera.
- **Face or fingerprint confirmation** (`specs/sign-in.md`): The user's face or fingerprint confirms a sensitive action.
- **App shortcuts**: Long-press menus or jump lists open common actions directly. The installed web app has them, the phone and desktop apps don't.

## Identity

- **Sign up with email** (`specs/sign-in.md`): People create an account with their email address.
- **Sign up with a phone number** (`specs/sign-in.md`): People create an account with a phone number confirmed by text message.
- **Password sign-in** (`specs/sign-in.md`): Sign in with an email or phone number and a password.
- **Sign-in code or magic link by email** (`specs/sign-in.md`): A one-time code or link by email signs the user in without a password.
- **Sign-in code by text message** (`specs/sign-in.md`): A one-time code by SMS signs the user in.
- **Code autofill from SMS** (`specs/sign-in.md`): The browser or the Android app fills in the texted code by itself.
<!--#if (signalR == true || notification == true)-->
- **Sign-in code on your other devices** (`specs/push-notifications.md`): The code also appears on devices where the user is already signed in.
<!--#else-->
- **Sign-in code on your other devices**: The code also appears on devices where the user is already signed in. This project was created without it: the `template-diff` skill brings it in with `signalR == true || notification == true`.
<!--#endif-->
- **Social sign-in** (`specs/sign-in.md`): Sign in with Google, Microsoft, GitHub or another account the user already has.
- **Sign in with Apple** (`specs/sign-in.md`): Apple's sign-in, the usual way to meet the App Store's rule for iOS apps that offer other social sign-ins.
- **Enterprise single sign-on** (`specs/sign-in.md`): Companies sign in through Entra ID, Keycloak, Okta or any OpenID Connect provider.
- **Identity provider groups as roles** (`specs/sign-in.md`): Groups from the company's identity provider become roles in the app.
- **Passkeys** (`specs/sign-in.md`): Sign in with a fingerprint, face or device PIN instead of a password.
- **Two-factor with an authenticator app** (`specs/sign-in.md`): A second step with codes from an app such as Google or Microsoft Authenticator.
- **Two-factor by email** (`specs/sign-in.md`): A second step with a code sent by email.
- **Two-factor by text message** (`specs/sign-in.md`): A second step with a code sent by SMS.
- **Recovery codes** (`specs/sign-in.md`): One-time codes let users in when they lose their second factor.
- **Email confirmation** (`specs/sign-in.md`): Proves the user owns an email address before the app trusts it.
- **Phone confirmation** (`specs/sign-in.md`): Proves the user owns a phone number before the app trusts it.
- **Password reset** (`specs/sign-in.md`): Users who forget their password set a new one safely.
- **Password rules**: Passwords must meet a minimum length and strength.
- **Lockout after failed attempts**: An account locks for a while after repeated wrong passwords or codes.
<!--#if (captcha == "reCaptcha")-->
- **Bot protection on sign-up** (`specs/sign-in.md`): A CAPTCHA or similar check stops scripts from creating accounts.
<!--#else-->
- **Bot protection on sign-up**: A CAPTCHA or similar check stops scripts from creating accounts. This project was created without it: the `template-diff` skill brings it in with `captcha == "reCaptcha"`.
<!--#endif-->
- **Disposable email blocking**: Sign-ups from throwaway email domains are refused.
- **Stay signed in** (`specs/sessions.md`): Users stay signed in across visits until they sign out.
- **Short-lived tokens that renew** (`specs/sessions.md`): Access expires quickly and renews silently, so a stolen token is worth little.
- **Active sessions** (`specs/sessions.md`): Users see every device signed in to their account.
- **Sign out other devices** (`specs/sessions.md`): Users end any session, or all of them, from anywhere.
- **New sign-in alerts** (`specs/audit-log.md`): Users are told by email, text and push when their account is signed into from an IP address it hasn't used.
- **Your activity** (`specs/audit-log.md`): Users see their own changes, sign-ins and failed sign-ins, and what others did to their account.
- **Password change ends other sessions** (`specs/sessions.md`): Changing the password or revoking a session invalidates every token issued before.
- **Sign-out across tabs**: Signing out in one tab signs out every open tab.
- **Limit on devices** (`specs/sessions.md`): Caps how many devices one account may use at once.
- **Several accounts on one device** (`specs/sign-in.md`): Switch between signed-in accounts without signing in again.
- **PIN lock per account** (`specs/sign-in.md`): An account on a shared device is locked with its own PIN.
- **Confirm again for sensitive actions** (`specs/sessions.md`): A fresh code is asked for before changing the email or password or deleting the account.
- **Several ways into one account** (`specs/sign-in.md`): One account signs in with a password, Google or a passkey alike.
- **Profile editing** (`specs/profile-and-privacy.md`): Users change their name, photo and other details.
- **Profile photo** (`specs/profile-and-privacy.md`): Users upload and crop a photo of themselves.
- **Change email or phone** (`specs/profile-and-privacy.md`): Users switch to a new email or number after confirming it.
- **Delete my account** (`specs/profile-and-privacy.md`): Users delete their own account from inside the app, as the app stores require.
<!--#if (multitenant == true)-->
- **Invitations** (`specs/tenants.md`): Users invite others by email or link to join them.
<!--#else-->
- **Invitations**: Users invite others by email or link to join them. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
<!--#endif-->
- **Your app as an OAuth provider** (`specs/connected-apps.md`): Other apps and AI assistants sign in to your app to act for a user.
- **Connected apps** (`specs/connected-apps.md`): Users see which apps and AI assistants they gave access, and revoke them.

## Access & tenants

- **Roles** (`specs/users-and-groups.md`): What users may do is grouped into roles such as admin and member.
- **Fine-grained permissions** (`specs/users-and-groups.md`): Each action needs a permission that roles or users can be given.
- **Roles and permissions screen** (`specs/users-and-groups.md`): Admins create roles and grant permissions without a developer.
- **Every action checked on the server**: The server enforces who may do what, never only the hidden buttons.
- **Users reach only their own data**: Every query is limited to the records the user may see.
<!--#if (multitenant == true)-->
- **Multi-tenancy** (`specs/tenants.md`): Several customer companies share one app, each seeing only its own data.
- **Tenant isolation by default** (`specs/tenants.md`): Data that implements `ITenantAware` is filtered by tenant automatically, so a forgotten filter on it leaks nothing. A query on users, user groups, sessions, memberships, push subscriptions, settings or the activity log names the tenant itself.
- **Self-service organization sign-up** (`specs/tenants.md`): A new company creates its organization and starts without your help.
- **Organization members** (`specs/tenants.md`): An organization's admins invite, manage and remove its members.
- **Several organizations per user** (`specs/tenants.md`): One person works in several organizations and switches between them.
- **Roles per organization** (`specs/users-and-groups.md`): A person can be an admin in one organization and a member in another.
- **Branding per organization** (`specs/tenants.md`): Each customer sees its own logo and colors.
- **Custom domain per customer** (`specs/tenants.md`): Each customer reaches the app on a domain of its own, once a DNS record proves it is theirs.
<!--#else-->
- **Multi-tenancy**: Several customer companies share one app, each seeing only its own data. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Tenant isolation by default**: Data that implements `ITenantAware` is filtered by tenant automatically, so a forgotten filter on it leaks nothing. A query on users, user groups, sessions, memberships, push subscriptions, settings or the activity log names the tenant itself. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Self-service organization sign-up**: A new company creates its organization and starts without your help. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Organization members**: An organization's admins invite, manage and remove its members. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Several organizations per user**: One person works in several organizations and switches between them. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Roles per organization**: A person can be an admin in one organization and a member in another. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Branding per organization**: Each customer sees its own logo and colors. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
- **Custom domain per customer**: Each customer reaches the app on a domain of its own. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
<!--#endif-->
- **Teams and groups** (`specs/users-and-groups.md`): Users are grouped into teams that share access.

## Data & storage

- **Database migrations**: Schema changes are versioned files, applied the same way in every environment.
- **Zero-downtime migrations**: Schema changes come in steps that the running version keeps working with.
- **Seed data**: A new database starts with the data the app needs.
- **Database schema stays private**: Clients get shaped data objects, never the database tables themselves.
- **Validation on the server**: Every input is checked on the server, whatever the client did.
- **One set of validation rules**: Forms show the same rules the server enforces, written once.
- **Edit conflict protection**: Two people editing one record can't silently overwrite each other, or delete a copy someone changed since.
- **Change history** (`specs/audit-log.md`): Each record keeps who changed what and when, each field with its value before and after.
- **Migration rollback on a failed deploy**: A release that fails takes its schema change back with it.
- **Paging, filtering and sorting on the server**: Long lists load page by page, with filters and sorting done by the database.
<!--#if ((database == "PostgreSQL" || database == "SqlServer") && module == "Admin")-->
- **Semantic search** (`specs/search.md`): Content is indexed by meaning, results are re-ranked, and the same index feeds the AI's answers (RAG). It's off as shipped: `AppDbContext.IsEmbeddingEnabled` and a migration turn it on.
<!--#elif ((database == "PostgreSQL" || database == "SqlServer") && module == "Sales")-->
- **Semantic search** (`specs/search.md`): Content is indexed by meaning, results are re-ranked, and the same index feeds the AI's answers (RAG). It's off as shipped: `AppDbContext.IsEmbeddingEnabled` and a migration turn it on.
<!--#else-->
- **Semantic search**: Content is indexed by meaning, results are re-ranked, and the same index feeds the AI's answers (RAG). It's off as shipped: `AppDbContext.IsEmbeddingEnabled` and a migration turn it on. This project was created without it: the `template-diff` skill brings it in with `(module == "Admin" || module == "Sales") && (database == "PostgreSQL" || database == "SqlServer")`.
<!--#endif-->
- **File storage**: Uploaded files go to storage that survives restarts and grows (disk, S3, Azure Blob).
- **Image resizing**: Uploaded images are resized and compressed for each use.
- **Photo location data removed** (`specs/profile-and-privacy.md`): GPS and other metadata are stripped from uploaded photos.
- **Your choice of database**: The app runs on PostgreSQL, SQL Server, MySQL or SQLite without rewriting.
<!--#if (offlineDb == true)-->
- **Offline database on the device** (`specs/todo.md`): The app keeps data and photos on the device and works without a connection.
- **Sync when back online** (`specs/todo.md`): Changes made offline reach the server, and the server's reach the device.
- **Sync conflict handling** (`specs/todo.md`): The app decides what happens when one record changed in two places.
- **Opens offline** (`specs/apps.md`): The app starts without a connection and shows what it has.
<!--#else-->
- **Offline database on the device**: The app keeps data and photos on the device and works without a connection. This project was created without it: the `template-diff` skill brings it in with `offlineDb == true`.
- **Sync when back online**: Changes made offline reach the server, and the server's reach the device. This project was created without it: the `template-diff` skill brings it in with `offlineDb == true`.
- **Sync conflict handling**: The app decides what happens when one record changed in two places. This project was created without it: the `template-diff` skill brings it in with `offlineDb == true`.
- **Opens offline**: The app starts without a connection and shows what it has. This project was created without it: the `template-diff` skill brings it in with `offlineDb == true`.
<!--#endif-->
- **Time zones** (`specs/languages.md`): Times are stored once and shown in each user's own time zone.

## Backend & APIs

- **Background jobs**: Slow work, like sending email or building reports, runs outside the user's request.
- **Background jobs across servers**: Jobs are stored centrally, in Redis or a database, so any server runs them and none twice.
- **Scheduled jobs**: Work runs on a timetable, like a nightly cleanup.
- **Job retries**: Failed jobs retry with a growing delay and end up somewhere you can see.
<!--#if (signalR == true)-->
- **Live job progress**: Users watch a long job's progress as it runs.
<!--#else-->
- **Live job progress**: Users watch a long job's progress as it runs. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
<!--#endif-->
- **Jobs dashboard**: Shows queued, running and failed jobs, and retries them.
- **Distributed locks**: Only one server at a time does a given piece of work.
<!--#if (signalR == true)-->
- **Real-time updates**: Screens change live when data changes, without a refresh.
<!--#else-->
- **Real-time updates**: Screens change live when data changes, without a refresh. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
<!--#endif-->
<!--#if (signalR == true && redis == true)-->
- **Real-time across servers**: Live updates reach users whichever server they're connected to.
<!--#else-->
- **Real-time across servers**: Live updates reach users whichever server they're connected to. This project was created without it: the `template-diff` skill brings it in with `signalR == true && redis == true`.
<!--#endif-->
- **Typed API client**: The client calls the server through generated, type-checked methods.
- **API documentation**: Every endpoint is described with OpenAPI and can be tried in the browser.
- **API versioning**: Old clients keep working while the API grows.
- **Breaking change check** (bit CLI): A change that would break app versions still installed is caught before release.
- **Public API for customers**: Your customers' developers integrate through a documented API.
- **Resilient outside calls**: Calls to other services retry briefly and back off from one that's down.
- **Configuration per environment**: Settings differ between development, test and production without code changes.
- **Settings changed at runtime** (`specs/app-settings.md`): Admins change settings without a new release.
- **Graceful shutdown**: Work in progress finishes when the server restarts.

## AI features

<!--#if (signalR == true)-->
- **AI assistant in the app** (`specs/ai-chat.md`): An assistant inside the app answers users in plain language.
- **Streaming answers** (`specs/ai-chat.md`): Answers appear word by word as they're written.
- **Chat history** (`specs/ai-chat.md`): Conversations are kept and can be picked up again.
- **Assistant that takes actions** (`specs/ai-chat.md`): The assistant calls the app's own functions to do things, not only to talk.
- **Approval before risky actions** (`specs/ai-chat.md`): The assistant asks the user before it does something that can't be undone.
- **Assistant opens the right page** (`specs/ai-chat.md`): The assistant knows the app's pages and takes the user there.
- **System prompt changed at runtime** (`specs/ai-chat.md`): Admins change the assistant's instructions without a release.
- **Speech to text** (`specs/ai-chat.md`): Users talk instead of typing.
- **Text to speech** (`specs/ai-chat.md`): Answers are read aloud.
- **Live voice conversation** (`specs/ai-chat.md`): Users talk with the assistant in real time, like a call.
- **Files and images in chat** (`specs/ai-chat.md`): Users attach documents or photos for the assistant to read.
- **Switchable AI provider** (`specs/ai-chat.md`): OpenAI, Azure, Anthropic or another provider is a setting, not a rewrite.
- **Self-hosted models** (`specs/ai-chat.md`): The assistant runs on a model you host, so prompts never leave.
<!--#else-->
- **AI assistant in the app**: An assistant inside the app answers users in plain language. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Streaming answers**: Answers appear word by word as they're written. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Chat history**: Conversations are kept and can be picked up again. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Assistant that takes actions**: The assistant calls the app's own functions to do things, not only to talk. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Approval before risky actions**: The assistant asks the user before it does something that can't be undone. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Assistant opens the right page**: The assistant knows the app's pages and takes the user there. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **System prompt changed at runtime**: Admins change the assistant's instructions without a release. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Speech to text**: Users talk instead of typing. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Text to speech**: Answers are read aloud. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Live voice conversation**: Users talk with the assistant in real time, like a call. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Files and images in chat**: Users attach documents or photos for the assistant to read. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Switchable AI provider**: OpenAI, Azure, Anthropic or another provider is a setting, not a rewrite. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Self-hosted models**: The assistant runs on a model you host, so prompts never leave. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
<!--#endif-->
<!--#if ((database == "PostgreSQL" || database == "SqlServer") && signalR == true && module == "Sales")-->
- **Answers from your own content** (`specs/search.md`): The assistant searches your documents and data before it answers.
<!--#else-->
- **Answers from your own content**: The assistant searches your documents and data before it answers. This project was created without it: the `template-diff` skill brings it in with `signalR == true && module == "Sales" && (database == "PostgreSQL" || database == "SqlServer")`.
<!--#endif-->
<!--#if (signalR == true)-->
- **Assistant limited to the user's rights** (`specs/ai-chat.md`): The assistant can only do what the signed-in user may do, whatever a prompt says.
- **AI usage limits** (`specs/ai-chat.md`): Each user's questions a minute are capped. What caps the bill is a spend limit you set on the AI provider's key.
- **AI cost tracking** (`specs/ai-chat.md`): Tokens are recorded per model and agent.
- **Feedback on answers** (`specs/ai-chat.md`): Users rate answers, so you see where the assistant fails.
- **Suggested follow-up questions** (`specs/ai-chat.md`): The assistant offers the next questions to ask.
- **Regenerate an answer** (`specs/ai-chat.md`): Users ask for another answer to the same question.
- **Visible steps** (`specs/ai-chat.md`): Users see what the assistant is doing while it works.
- **Tamper-proof chat history** (`specs/ai-chat.md`): Answers are signed, so a history sent back can't put words in the assistant's mouth.
<!--#else-->
- **Assistant limited to the user's rights**: The assistant can only do what the signed-in user may do, whatever a prompt says. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **AI usage limits**: Each user's questions a minute are capped. What caps the bill is a spend limit you set on the AI provider's key. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **AI cost tracking**: Tokens are recorded per model and agent. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Feedback on answers**: Users rate answers, so you see where the assistant fails. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Suggested follow-up questions**: The assistant offers the next questions to ask. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Regenerate an answer**: Users ask for another answer to the same question. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Visible steps**: Users see what the assistant is doing while it works. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Tamper-proof chat history**: Answers are signed, so a history sent back can't put words in the assistant's mouth. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
<!--#endif-->
<!--#if (signalR == true && multitenant == true)-->
- **Instructions per customer** (`specs/ai-chat.md`): Each customer organization gets its own assistant instructions.
<!--#else-->
- **Instructions per customer**: Each customer organization gets its own assistant instructions. This project was created without it: the `template-diff` skill brings it in with `signalR == true && multitenant == true`.
<!--#endif-->
<!--#if ((module == "Admin" || module == "Sales") && signalR == true)-->
- **AI alt text for images** (`specs/products.md`): Uploaded images get a description for screen readers.
- **AI checks of uploaded images** (`specs/products.md`): An uploaded image is checked to be what it should be.
<!--#else-->
- **AI alt text for images**: Uploaded images get a description for screen readers. This project was created without it: the `template-diff` skill brings it in with `signalR == true && (module == "Admin" || module == "Sales")`.
- **AI checks of uploaded images**: An uploaded image is checked to be what it should be. This project was created without it: the `template-diff` skill brings it in with `signalR == true && (module == "Admin" || module == "Sales")`.
<!--#endif-->
<!--#if (signalR == true)-->
- **Handoff to a person** (`specs/ai-chat.md`): The assistant passes a conversation to your team when it can't help. Your team answers on a page of the app, and the assistant gives the answer back.
- **AI calls traced** (`specs/ai-chat.md`): Each AI call is traced with its tokens, duration and errors.
- **Your app inside your users' AI** (`specs/connected-apps.md`): Users connect ChatGPT, Claude or Copilot to your app and use it from there (MCP).
<!--#else-->
- **Handoff to a person**: The assistant passes a conversation to your team when it can't help. Your team answers on a page of the app, and the assistant gives the answer back. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **AI calls traced**: Each AI call is traced with its tokens, duration and errors. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
- **Your app inside your users' AI**: Users connect ChatGPT, Claude or Copilot to your app and use it from there (MCP). This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
<!--#endif-->

## Experience & languages

- **Responsive screens**: Every screen works on phones, tablets and desktops.
- **Dark mode**: A dark theme that follows the device or the user's choice.
- **Brand theme in one place**: Colors, fonts and shapes change from one place to fit a brand.
- **Design systems**: The app is drawn in Fluent 2, in Material 3 Expressive, in Apple's Liquid Glass or, for a brand of its own, in bit BlazorUI's Fluent 2 preset alone (Basic), picked when the project is made.
- **Several languages** (`specs/languages.md`): The interface is translated and users pick their language.
- **Right-to-left languages** (`specs/languages.md`): Arabic, Persian and Hebrew are shown mirrored and correct.
- **Local dates, numbers and currencies** (`specs/languages.md`): Formats follow each user's language and region.
- **Starts in the user's language** (`specs/languages.md`): The app opens in the browser's or device's language.
- **Missing translations filled by AI** (`specs/languages.md`): New texts are translated into every language by an AI, and checked in CI.
- **Other calendars** (`specs/languages.md`): Dates show in calendars such as the Persian one where users expect them.
- **Accessible**: Screen readers, keyboards and contrast work, as WCAG asks.
- **Larger text respected**: Text follows the user's font size setting.
- **Reduced motion respected**: Animations calm down for users who ask the system for less motion.
- **Loading, empty and error states**: Every screen shows clearly when it's loading, empty or failed.
- **Friendly error pages**: Custom pages for "not found", "no access" and server errors.
- **Clear error messages**: Users see what went wrong and what to do, never a stack trace.
- **Confirmations and alerts**: Short messages confirm actions or warn about problems.
- **Onboarding tour** (Bit.Bonboarding): New users are guided through the main screens.
- **Keyboard shortcuts**: Frequent actions have shortcuts.
- **Long lists stay fast**: Only the visible part of a long list is drawn.
- **Data grid**: Tables sort, filter, page and choose their columns.
- **Charts**: Numbers are shown as charts on dashboards.
- **Rich text editor**: Users write formatted text with headings, lists and links.
- **Image editor**: Users crop, rotate and adjust images before uploading them.
- **Drag and drop** (Bit.Bdnd): Users reorder or move items by dragging.
- **Diagrams and visual editors** (Bit.Blow): Users build flowcharts, diagrams or node-based workflows inside the app.
- **Pull to refresh**: Pulling down a list on a phone refreshes it.
- **Splash screen and app icons**: Each platform gets its icons and a launch screen.
- **Unsaved changes warning**: Leaving a form with changes asks first.
- **Clear app data**: Users reset the app's stored files when something goes wrong.

## Messaging

- **Transactional emails** (`specs/sign-in.md`): The app emails codes, confirmations and receipts.
- **Branded email templates**: Emails share one designed layout.
- **Emails in the user's language** (`specs/languages.md`): Each email is written in its reader's language.
- **Email deliverability**: A health check warns when your domain's SPF or DMARC record is missing.
- **Text messages** (`specs/sign-in.md`): The app sends SMS for codes and alerts.
- **WhatsApp messages**: The app sends codes or notifications over WhatsApp.
- **Telegram messages**: The app sends codes or notifications through Telegram.
<!--#if (notification == true)-->
- **Web push notifications** (`specs/push-notifications.md`): Notifications reach users through the browser, even with the site closed.
- **Android push notifications** (`specs/push-notifications.md`): Notifications reach the Android app.
- **iOS push notifications** (`specs/push-notifications.md`): Notifications reach the iPhone and iPad app.
<!--#else-->
- **Web push notifications**: Notifications reach users through the browser, even with the site closed. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
- **Android push notifications**: Notifications reach the Android app. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
- **iOS push notifications**: Notifications reach the iPhone and iPad app. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
<!--#endif-->
<!--#if (notification == true || signalR == true)-->
- **Windows notifications** (`specs/push-notifications.md`): The Windows app shows system notifications.
<!--#else-->
- **Windows notifications**: The Windows app shows system notifications. This project was created without it: the `template-diff` skill brings it in with `notification == true || signalR == true`.
<!--#endif-->
<!--#if (notification == true)-->
- **macOS push notifications** (`specs/push-notifications.md`): Notifications reach the Mac app.
- **Push with custom actions** (`specs/push-notifications.md`): A notification carries an action or buttons of your choice.
- **Push opens the right screen** (`specs/push-notifications.md`): Tapping a notification lands on the page it's about.
<!--#else-->
- **macOS push notifications**: Notifications reach the Mac app. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
- **Push with custom actions**: A notification carries an action or buttons of your choice. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
- **Push opens the right screen**: Tapping a notification lands on the page it's about. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
<!--#endif-->
<!--#if (notification == true || signalR == true)-->
- **Push to groups of users** (`specs/push-notifications.md`): Send to a role, an organization or a segment, not only to one person.
<!--#else-->
- **Push to groups of users**: Send to a role, an organization or a segment, not only to one person. This project was created without it: the `template-diff` skill brings it in with `notification == true || signalR == true`.
<!--#endif-->
<!--#if (notification == true)-->
- **Push in each user's language** (`specs/push-notifications.md`): A notification reaches each user in their own language.
- **Notifications off per device** (`specs/push-notifications.md`): Users turn notifications off on one device and keep them on others.
<!--#else-->
- **Push in each user's language**: A notification reaches each user in their own language. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
- **Notifications off per device**: Users turn notifications off on one device and keep them on others. This project was created without it: the `template-diff` skill brings it in with `notification == true`.
<!--#endif-->
<!--#if (signalR == true)-->
- **Live alerts in the app** (`specs/push-notifications.md`): Signed-in users see an alert the moment something happens.
<!--#else-->
- **Live alerts in the app**: Signed-in users see an alert the moment something happens. This project was created without it: the `template-diff` skill brings it in with `signalR == true`.
<!--#endif-->
- **One-click unsubscribe** (`specs/landing-page.md`): Every non-essential email can be unsubscribed from with one click.

## Payments

- **Pricing page**: Plans and prices shown clearly before anyone signs up.
<!--#if (ads == true)-->
- **In-app ads with consent** (`specs/ads.md`): Ads, such as rewarded ones, shown only to users who agreed.
<!--#else-->
- **In-app ads with consent**: Ads, such as rewarded ones, shown only to users who agreed. This project was created without it: the `template-diff` skill brings it in with `ads == true`.
<!--#endif-->

## Admin & support

- **Admin panel** (`specs/users-and-groups.md`): An area where your staff run the app.
<!--#if (module == "Admin" && signalR == true)-->
- **Live dashboard** (`specs/products.md`): Key numbers and charts that update as they change.
<!--#else-->
- **Live dashboard**: Key numbers and charts that update as they change. This project was created without it: the `template-diff` skill brings it in with `module == "Admin" && signalR == true`.
<!--#endif-->
<!--#if (multitenant == true)-->
- **User management** (`specs/users-and-groups.md`): Staff find, view, disable, enable and delete users, and a global admin sees every organization's users in one list.
<!--#else-->
- **User management** (`specs/users-and-groups.md`): Staff find, view, disable, enable and delete users.
<!--#endif-->
- **A user's sessions for staff** (`specs/sessions.md`): Staff see and end a user's sessions.
<!--#if (notification == true || signalR == true)-->
- **Message users from the admin panel** (`specs/push-notifications.md`): Staff send a notification to a user or to everyone.
<!--#else-->
- **Message users from the admin panel**: Staff send a notification to a user or to everyone. This project was created without it: the `template-diff` skill brings it in with `notification == true || signalR == true`.
<!--#endif-->
<!--#if (multitenant == true)-->
- **Customer organizations for staff** (`specs/tenants.md`): Staff see and manage the customer organizations.
<!--#else-->
- **Customer organizations for staff**: Staff see and manage the customer organizations. This project was created without it: the `template-diff` skill brings it in with `multitenant == true`.
<!--#endif-->
- **A user's data for staff** (`specs/profile-and-privacy.md`): Staff export a user's personal data when the user asks for it by email.
- **Audit log** (`specs/audit-log.md`): Who did what, and when, for staff to look up, filter and export to CSV or Excel.
- **Diagnostics screen**: One screen shows the version, settings and checks needed to troubleshoot.

## Security

- **HTTPS everywhere**: All traffic is encrypted, and browsers are told never to use plain HTTP.
- **Security headers**: Content Security Policy and other headers block common browser attacks.
- **Strict CORS**: Only your own sites may call your API from a browser.
- **Cross-site request forgery protection**: Other sites can't make a signed-in user's browser act for them.
- **Safe output**: Text users enter is never run as code in the page.
- **Injection-safe queries**: Database queries are parameterized, never built from user text.
- **Secrets outside the code**: Keys and passwords aren't in the repository, apart from development values the CI/CD pipeline replaces.
- **No secrets in the client**: The browser and app bundles hold no key that opens your data; keys meant to be public, such as an OpenTelemetry ingestion key, are fine.
- **Modern password hashing**: Passwords are stored only as slow, salted hashes.
- **Rate limiting**: Requests per user or address are capped to stop abuse and guessing.
- **DDoS protection and firewall**: Traffic passes a shield, such as Cloudflare, before it reaches the server.
- **No open inbound ports**: The server is reached through a tunnel, so nothing on it faces the internet.
- **Safe file uploads**: Uploads are checked for type and size and never served as runnable code.
- **Secure storage on devices**: Tokens on phones and desktops sit in the system's secure storage.
- **Key rotation**: Signing keys and certificates are replaced without signing everyone out.
- **No account enumeration**: Sign-in and reset answers don't reveal which emails have accounts.
- **Security event log** (`specs/audit-log.md`): Sign-ins, failures and permission changes are recorded.
- **Two-factor required where it matters**: Staff areas and sensitive actions can demand a second factor.
- **Vulnerable package alerts**: Packages with known vulnerabilities are flagged automatically.
- **Scans of the live app** (bit Fabric): The deployed app is checked regularly for weaknesses visitors could find.
- **Signed app builds**: Mobile and desktop builds are signed, so stores and users trust them.
- **security.txt**: Researchers know how to report a vulnerability to you.
- **Open redirect protection**: Links that send users back after sign-in can't point to another site.
- **Development keys refused in production**: The app won't start in production with the development signing key.
- **Locked-down repository**: Only collaborators run the pipelines, tokens are read-only, and outsiders need approval.
- **Build provenance**: Each release is attested, so anyone can check where it was built.

## Privacy & compliance

- **Privacy policy** (`specs/profile-and-privacy.md`): Says what personal data is collected, why, and for how long.
- **Terms of service** (`specs/profile-and-privacy.md`): The rules of using the product.
<!--#if (appInsights == true || ads == true)-->
- **Cookie consent** (`specs/profile-and-privacy.md`): Asks before setting cookies that aren't essential, and keeps the answer.
<!--#else-->
- **Cookie consent**: Asks before setting cookies that aren't essential, and keeps the answer. This project was created without it: the `template-diff` skill brings it in with `appInsights == true || ads == true`.
<!--#endif-->
- **Nothing tracked by default**: Nothing but error logging runs before the user consents: no tracking cookie or script.
- **See my data** (`specs/profile-and-privacy.md`): Users see the personal data you hold on them (GDPR right of access).
- **Download my data** (`specs/profile-and-privacy.md`): Users download their data in a machine-readable file (GDPR portability).
- **Erasure everywhere** (`specs/profile-and-privacy.md`): Deleting an account removes the person's data everywhere, logs and providers included.
- **Correct my data** (`specs/profile-and-privacy.md`): Users correct their personal data themselves.
<!--#if (appInsights == true || ads == true)-->
- **Opt out of processing** (`specs/profile-and-privacy.md`): Users refuse marketing, analytics or profiling, and the app honors it.
<!--#else-->
- **Opt out of processing**: Users refuse marketing, analytics or profiling, and the app honors it. This project was created without it: the `template-diff` skill brings it in with `appInsights == true || ads == true`.
<!--#endif-->
- **Retention rules**: Data is deleted automatically once it's no longer needed.
- **Record of data exports** (`specs/audit-log.md`): Each export of personal data records who took whose data, and when.
- **Data residency**: You choose the country where data is stored.
- **iOS privacy manifest**: The iOS app declares the data and APIs it uses, as Apple requires.
- **Sign-in data kept out of device backups**: Tokens aren't copied into the phone's cloud backup.
- **Accessibility statement** (`specs/landing-page.md`): States how accessible the product is, as the European Accessibility Act asks.
- **Legal notice (imprint)** (`specs/landing-page.md`): Your company's details, as some countries require on a site.
- **Open-source license notices**: Lists the packages the app uses and their licenses.

## Observability

- **Structured logs**: Logs are records with fields, searchable by user, request or error.
- **Logs in one place**: Logs from every server and app land in one searchable place.
- **Distributed tracing**: One request is followed through the app, the server, the database and other services.
- **Metrics**: Counts and timings, like requests, errors and queue length, over time.
- **Open telemetry format (OTLP)**: Telemetry goes out in an open format that any vendor or self-hosted tool reads.
- **Cost-effective sampling**: Every error and slow request is kept, and only a sample of the rest.
- **Client error reporting**: Errors in the browser and the apps reach you with their context.
<!--#if (sentry == true || appInsights == true)-->
- **Error tracking**: Exceptions are grouped, counted and alerted on, not just logged.
<!--#else-->
- **Error tracking**: Exceptions are grouped, counted and alerted on, not just logged. This project was created without it: the `template-diff` skill brings it in with `sentry == true || appInsights == true`.
<!--#endif-->
- **Real user performance**: Load and response times are measured on real users' devices.
- **Client and server correlated**: An error a user hits links to the server's logs for the same request.
- **Health checks**: An endpoint says whether the app and what it depends on are healthy.
- **Uptime monitoring** (bit Fabric): An outside service checks the app every minute and tells you when it's down.
- **Checks from several regions** (bit Fabric): The app is checked from several parts of the world, so a regional outage shows.
- **Health of every dependency**: The database, email, SMS, push, AI and the rest each report their own health.
- **Alerts** (bit Fabric): The team is told by email, SMS or chat the moment something breaks.
- **Alerts in team chat** (bit Fabric): Alerts land in Slack, Teams or Discord.
- **On-call escalation** (bit Fabric): An alert nobody acknowledges goes to the next person after a delay.
- **Incidents** (bit Fabric): An outage is opened, updated and closed with a timeline.
- **Public status page** (bit Fabric): Customers see whether the app is up and what's being fixed.
- **Scheduled maintenance notices** (bit Fabric): Planned work is announced ahead of time on the status page.
- **Status page followers** (bit Fabric): Visitors follow the status page by push or RSS.
- **Outage notice in the app**: Users see a notice inside the app during an incident or maintenance.
- **SLA reports** (bit Fabric): Monthly uptime reports to show business customers.
- **Deployment history** (bit Fabric): Each release is recorded, so an incident can be tied to what changed.
- **Certificate and domain expiry alerts** (bit Fabric): You're warned before the TLS certificate or the domain runs out.
- **Readable release stack traces**: Stack traces from release builds are turned back into readable ones.
- **Operations dashboard**: Traffic, errors and response times on one screen.
- **Diagnostics from users**: A user sends a diagnostic report to support in one tap.

## Releases & updates

- **Force update** (`specs/apps.md`): App versions too old to work are told to update before they go on.
- **Update prompt** (`specs/apps.md`): Users are told a new version is available.
- **Web update without a broken page** (`specs/apps.md`): Open browser tabs move to a new release cleanly.
- **Windows auto-update** (`specs/apps.md`): The Windows app updates itself.
- **Client version known** (`specs/apps.md`): The server knows which app version each request comes from.
- **Store rating prompt** (`specs/apps.md`): Happy users are asked to rate the app at the right moment.
- **Feature flags** (`specs/users-and-groups.md`): Features turn on or off for some users without a release.
- **Remote configuration** (`specs/app-settings.md`): The app's behavior changes from the server without a store release.
- **Kill switch** (`specs/app-settings.md`): A broken or costly feature is turned off at once, for everyone, from the App settings page.
- **Versioned releases**: Every release has a version number tied to its code.

## Performance & scale

- **Fast first screen**: The first screen arrives as ready HTML, before the app finishes loading.
- **CDN**: Images, scripts and styles come from servers near the user.
- **Compression**: Responses are compressed with Brotli or gzip.
- **Long-lived asset caching**: Files carry a version in their name, so browsers cache them safely.
- **Lazy loading**: Code for rarely used screens downloads only when it's needed.
- **Small download size**: Unused code is trimmed so the first download stays small.
- **Optimized images**: Images are sized for the screen and served in modern formats.
<!--#if (redis == true)-->
- **Shared cache**: Expensive results are cached once and shared across servers.
<!--#else-->
- **Shared cache**: Expensive results are cached once and shared across servers. This project was created without it: the `template-diff` skill brings it in with `redis == true`.
<!--#endif-->
- **Response caching**: Whole responses are cached on the server and at the edge.
<!--#if (cloudflare == true)-->
- **Cache refreshed on change**: Cached pages refresh when their data changes.
<!--#else-->
- **Cache refreshed on change**: Cached pages refresh when their data changes. This project was created without it: the `template-diff` skill brings it in with `cloudflare == true`.
<!--#endif-->
- **Runs on several servers**: Servers keep no state of their own, so you add more when needed.
- **Indexed queries**: Frequent queries have the indexes they need.
- **Slow query tracking**: Slow database queries are spotted automatically.
- **Good web performance score**: Key pages score well on Lighthouse and Core Web Vitals.
- **Client-side response cache**: The app reuses recent answers instead of asking the server again.
- **Web client on static hosting**: The web app can be served from a static host such as Cloudflare Pages.

## SEO & growth

- **Landing page** (`specs/landing-page.md`): A public page explains the product and turns visitors into users.
- **Pages search engines can read**: Public pages are rendered on the server, so search engines see their content.
- **Title and description per page**: Each page has its own title and description for search results.
- **Link previews**: Shared links show a title, a description and an image in social apps and chats.
- **Sitemap**: Search engines get the list of your pages.
- **robots.txt**: Tells crawlers what to read and what to skip.
- **SEO checks of the live site** (bit Fabric): The deployed site is checked for titles, descriptions, canonical links and the like.
- **Structured data**: Pages describe themselves to search engines with schema.org.
- **Readable by AI search**: AI assistants get a clean, complete text of your site, such as through llms.txt.
- **Language versions linked** (`specs/languages.md`): Search engines know each page's translations (hreflang).
- **Waitlist** (`specs/landing-page.md`): Collects emails before launch. Connect a store first: as shipped, the list is kept in memory and every restart empties it.
- **Launch email to the waitlist** (`specs/landing-page.md`): Everyone on the waitlist hears the day you launch. The email is ready; the project has to send it.
- **Store rating on the site** (`specs/landing-page.md`): The site shows the app's live rating from the stores.
- **AI chat on the landing page** (`specs/landing-page.md`): Visitors ask an assistant about the product before signing up.
- **Product analytics**: Shows which features people use and where they drop off.
- **Store listing assets**: Screenshots, descriptions and preview videos for each app store.
- **Get-the-app banner**: The website points phone visitors to the app in their store.
- **Campaign tracking**: You see which campaign brought each sign-up.

## Testing & quality

- **Unit tests**: Small tests of logic run in seconds.
- **Integration tests**: Tests call the real API on a real database.
- **UI tests in a real browser**: Tests click through the screens like a user.
- **Component tests**: Single UI components are tested in memory.
- **Test data and test server**: Tests start from known data on a server built for tests.
- **Accessibility tests**: Accessibility is checked automatically.
- **A test for every bug fixed**: A fixed bug gets a test, so it can't come back unnoticed.
- **SEO tests**: Tests check that pages stay readable for search engines.
- **Translations checked in CI**: A missing translation fails the build.
- **Enforced formatting**: One code style, checked automatically.
- **Static analysis**: The compiler or a linter stops common mistakes, with warnings treated as errors.
- **Type-checked code**: Types and null checks catch mistakes before the code runs.
- **Checks before merging**: A change can't merge while its build or tests fail.
- **Every change reviewed**: Each change is reviewed before it's merged.
- **Developer documentation**: How the project is built, and why, is written down in the repository.

## DevOps & delivery

- **CI pipeline**: Every change is built and tested automatically.
- **CD pipeline**: Releases deploy automatically, with nothing copied by hand.
- **Separate test environment**: Changes are seen in a test environment before users get them.
- **Infrastructure as code**: Servers and services are described in files, so they can be rebuilt.
- **Containers**: The app ships as container images that run the same everywhere.
- **Runs on your own server**: Deploys to any Linux machine, not to one vendor's platform.
- **No cloud lock-in**: Moving to another provider needs no rewrite.
- **Your domain with automatic TLS**: The app runs on your domain with certificates renewed by themselves.
- **Zero-downtime deploys**: Users aren't cut off while a release goes out.
- **Rollback**: A bad release is undone in minutes.
- **Deploy waits for health**: A release finishes only once the new version reports healthy.
<!--#if (cloudflare == true)-->
- **CDN purged on deploy**: Cached pages are refreshed when a release goes out.
<!--#else-->
- **CDN purged on deploy**: Cached pages are refreshed when a release goes out. This project was created without it: the `template-diff` skill brings it in with `cloudflare == true`.
<!--#endif-->
- **Secrets in the pipeline**: Deployments read keys from encrypted secrets, never from files.
- **Mobile and desktop builds in CI**: Android, iOS and desktop apps are built and signed by the pipeline.
- **Keys and certificates made for you** (bit CLI): Signing keys and certificates are generated and stored safely.
- **One-command setup** (bit CLI): A new machine runs the project after one command.
<!--#if (aspire == true)-->
- **Whole app runs locally**: The database, cache and services start together for development, with a dashboard.
- **Emails caught in development**: Development emails land in a local inbox, never with real people.
<!--#else-->
- **Whole app runs locally**: The database, cache and services start together for development, with a dashboard. This project was created without it: the `template-diff` skill brings it in with `aspire == true`.
- **Emails caught in development**: Development emails land in a local inbox, never with real people. This project was created without it: the `template-diff` skill brings it in with `aspire == true`.
<!--#endif-->
- **Dev container**: The development environment is defined in files and opens ready to code.
- **Develop in the cloud** (bit CLI): The project runs in a browser-based environment such as GitHub Codespaces.
- **Share a local build** (bit CLI): A temporary link shows the app on your machine to a phone or a colleague.
<!--#if (aspire == true)-->
- **Database browser for development**: A tool to look into the development database.
<!--#else-->
- **Database browser for development**: A tool to look into the development database. This project was created without it: the `template-diff` skill brings it in with `aspire == true`.
<!--#endif-->
- **Development machine check** (bit CLI): One command finds and fixes what's missing on a developer's machine.
- **Pinned tool versions**: Everyone on the team runs the same versions of the project's tools.
- **Dependency updates**: Packages and tools are updated regularly, with their changes read.

## AI-ready development

- **Instructions for AI agents**: The repository tells any AI agent how the project is built and the rules it follows (AGENTS.md).
- **Not tied to one AI company**: Claude Code, Codex, Copilot, Cursor and others read the same instructions and skills.
- **Development lifecycle skill**: A skill takes each task from the requirement through plan, design, code, tests and review.
- **Code review skill**: A skill reviews each change against the project's own rules.
- **Test-writing skill**: A skill writes and runs the right kind of test for each change.
- **Dependency update skill**: A skill updates packages and reports what changed and what broke.
- **Troubleshooting skill**: A skill finds the cause of a problem in Test or Production from logs and data.
- **Deployment skill**: A skill sets up the server, the secrets and the domain, and deploys.
- **Scaffolding skill**: A skill adds a whole data feature, from the database to its screens and tests.
- **Run-the-app skill**: A skill starts the app and checks a change in a real browser and on devices.
- **Rebrand skill**: A skill restyles the app from a website, a Figma file or a brand guide.
- **Port skill**: A skill rebuilds an existing app's features in the project.
- **Upgrade skill**: A skill brings in new versions of the base the project started from.
- **Localization skill**: A skill moves texts into translation files and translates them.
- **Landing page skill**: A skill changes and launches the product's landing page.
- **Component cleanup skill**: A skill turns raw markup into the design system's components.
- **Parallel tasks in worktrees** (bit CLI): Several AI tasks run side by side, each on a branch and folder of its own.
- **Ready prompts to fix problems** (bit Fabric): Monitoring and scan findings hand your AI a prompt that fixes them.
- **Current docs for the AI**: The AI reads up-to-date docs of the libraries the project uses (MCP).
- **Your environments readable by the AI**: The AI reads the logs, traces, jobs and data of Test and Production, without changing them.
- **Design before building**: Pages are designed on sample data in every device, theme and language before they're built.
- **Comments on designs**: You pin comments on a design, and the AI reads and answers them.
- **Boards in your project**: Diagrams, comparisons and reports the AI makes stay in your project, not in an AI vendor's chat.
- **Task progress page**: Long AI tasks show their steps and ask their questions on a page you keep.
- **Secrets never pass through the chat**: Keys the AI needs are typed into a form that stores them where they go.
- **Design checks**: Each design is checked for accessibility and colors outside the theme.
- **Edit texts and components on the page**: Change a text or a component's setting on the design, and it's written into the code.
- **Voice answers to the AI**: Answer the AI's questions by talking.
- **Designs shared by link**: A colleague or client opens a design from a link, read-only.
- **Store screenshots made for you**: App Store and Google Play screenshots are made from the real pages.
- **Decisions kept in the repository**: Product decisions live as files next to the code, for every person and AI to read.

## Integrations & collaboration

- **E-signatures** (Bit.Bink): Users sign documents inside the app.
- **Drawing and sketches** (Bit.Bink): Users draw, sketch and annotate inside the app.
- **Real-time co-editing** (Bit.Bcrdt): Several people edit the same thing at once.

## Architecture

- **One codebase for every platform**: Web, mobile and desktop share one codebase, so each feature is built once and tested once, with less effort and fewer AI tokens.
- **One component library**: Every screen is built from one set of components: the app feels like one product, themes from one place, stays accessible, and the AI spends fewer tokens building it.
- **JavaScript libraries**: The app uses JavaScript packages and browser APIs directly.
- **C# libraries**: The app uses C# packages from NuGet directly.
- **Java libraries**: The Android app calls Java libraries straight from Maven.
- **Kotlin libraries**: The Android app calls Kotlin libraries.
- **Swift libraries**: The iOS and macOS apps call Swift libraries.
- **Objective-C libraries**: The iOS and macOS apps call Objective-C libraries.
- **C and C++ libraries**: The app calls native C or C++ libraries where a platform needs one.
- **Python libraries** (CSnakes.Runtime): The app calls Python libraries.
- **Operating system APIs** (`specs/sign-in.md`): The apps call Windows', Android's and Apple's own APIs directly, with no plugin in between.
