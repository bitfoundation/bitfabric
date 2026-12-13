# Features

What this project already does, one line each, in the groups of bit Fabric's Feature Audit checklist, with the spec that says more where there is one. A feature marked bit Fabric or bit CLI is done by that tool, not by this code; one marked with another bit library comes from that library, added when a page needs it.
<!--#if (IsInsideProjectTemplate == true)-->

A tool writes this file from bit Fabric's Feature Audit checklist, so a change goes into the checklist. Each group ends with the features the template doesn't have yet, which a new project doesn't get.
<!--#endif-->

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
- **QR and barcode scanning** (bit BbScanner): Scans QR codes and barcodes with the camera.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Google Play listing**: The Android app is published on Google Play with signing set up.
- **App Store listing**: The iOS app is published on Apple's App Store with signing set up.
- **Microsoft Store listing**: The Windows app is published on the Microsoft Store.
- **Mac App Store listing**: The macOS app is published on the Mac App Store.
- **Other Android stores**: The Android app also reaches phones without Google Play, such as through AppGallery.
- **Share to other apps**: Shares links, text or files through the system's share menu.
- **Receive shared content**: The app appears in the share menu, so other apps can send content into it.
- **Location**: Reads the device's location with the user's permission.
- **Biometric app lock**: Face or fingerprint unlocks the app or confirms a sensitive action.
- **Local reminders**: Reminders scheduled on the device, without a server.
- **Background work on devices**: Mobile and desktop apps keep syncing or uploading when they aren't in front.
- **App shortcuts**: Long-press menus or jump lists open common actions directly.
- **Home screen widgets**: Glanceable information on the phone's home screen.
- **Browser extension**: A companion extension for Chrome, Edge or Firefox.
- **Watch and TV apps**: Companion apps for smartwatches or TVs.
<!--#endif-->

## Identity

- **Sign up with email** (`specs/sign-in.md`): People create an account with their email address.
- **Sign up with a phone number** (`specs/sign-in.md`): People create an account with a phone number confirmed by text message.
- **Password sign-in** (`specs/sign-in.md`): Sign in with an email or phone number and a password.
- **Sign-in code or magic link by email** (`specs/sign-in.md`): A one-time code or link by email signs the user in without a password.
- **Sign-in code by text message** (`specs/sign-in.md`): A one-time code by SMS signs the user in.
- **Code autofill from SMS** (`specs/sign-in.md`): The browser or the Android app fills in the texted code by itself.
<!--#if (signalR == true || notification == true)-->
- **Sign-in code on your other devices** (`specs/push-notifications.md`): The code also appears on devices where the user is already signed in.
<!--#endif-->
- **Social sign-in** (`specs/sign-in.md`): Sign in with Google, Microsoft, GitHub or another account the user already has.
- **Sign in with Apple** (`specs/sign-in.md`): Apple's sign-in, which the App Store requires when an iOS app offers other social sign-ins.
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
<!--#endif-->
- **Stay signed in** (`specs/sessions.md`): Users stay signed in across visits until they sign out.
- **Short-lived tokens that renew** (`specs/sessions.md`): Access expires quickly and renews silently, so a stolen token is worth little.
- **Active sessions** (`specs/sessions.md`): Users see every device signed in to their account.
- **Sign out other devices** (`specs/sessions.md`): Users end any session, or all of them, from anywhere.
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
<!--#endif-->
- **Your app as an OAuth provider** (`specs/connected-apps.md`): Other apps and AI assistants sign in to your app to act for a user.
- **Connected apps** (`specs/connected-apps.md`): Users see which apps and AI assistants they gave access, and revoke them.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **SAML single sign-on**: Sign-in for companies whose identity provider only speaks SAML.
- **Breached password check**: Passwords known from public breaches are refused.
- **Disposable email blocking**: Sign-ups from throwaway email domains are refused.
- **New sign-in alerts**: Users are told when their account is used on a new device.
- **Sign in as a user for support**: Support staff see the app as a user sees it, with every use recorded.
- **Personal API keys**: Users create keys for their own scripts and integrations.
- **Try before signing up**: Visitors use the app anonymously and keep their work when they sign up.
<!--#endif-->

## Access & tenants

- **Roles** (`specs/users-and-groups.md`): What users may do is grouped into roles such as admin and member.
- **Fine-grained permissions** (`specs/users-and-groups.md`): Each action needs a permission that roles or users can be given.
- **Roles and permissions screen** (`specs/users-and-groups.md`): Admins create roles and grant permissions without a developer.
- **Every action checked on the server**: The server enforces who may do what, never only the hidden buttons.
- **Users reach only their own data**: Every query is limited to the records the user may see.
<!--#if (multitenant == true)-->
- **Multi-tenancy** (`specs/tenants.md`): Several customer companies share one app, each seeing only its own data.
- **Tenant isolation by default** (`specs/tenants.md`): Every query is filtered by tenant automatically, so a forgotten filter leaks nothing.
- **Self-service organization sign-up** (`specs/tenants.md`): A new company creates its organization and starts without your help.
- **Organization members** (`specs/tenants.md`): An organization's admins invite, manage and remove its members.
- **Several organizations per user** (`specs/tenants.md`): One person works in several organizations and switches between them.
- **Roles per organization** (`specs/users-and-groups.md`): A person can be an admin in one organization and a member in another.
- **Custom domain per customer** (`specs/tenants.md`): Each customer reaches the app on a domain of its own.
<!--#endif-->
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Branding per organization**: Each customer sees its own logo and colors.
- **Limits per plan**: Features and quotas follow the customer's plan.
- **Teams and groups**: Users are grouped into teams that share access.
- **Sharing records**: Users share a record with chosen people and set what they may do with it.
<!--#endif-->

## Data & storage

- **Database migrations**: Schema changes are versioned files, applied the same way in every environment.
- **Zero-downtime migrations**: Schema changes come in steps that the running version keeps working with.
- **Seed data**: A new database starts with the data the app needs.
- **Database schema stays private**: Clients get shaped data objects, never the database tables themselves.
- **Validation on the server**: Every input is checked on the server, whatever the client did.
- **One set of validation rules**: Forms show the same rules the server enforces, written once.
- **Edit conflict protection**: Two people editing one record can't silently overwrite each other.
- **Migration rollback on a failed deploy**: A release that fails takes its schema change back with it.
- **Paging, filtering and sorting on the server**: Long lists load page by page, with filters and sorting done by the database.
<!--#if ((module == "Admin" || module == "Sales") && (database == "PostgreSQL" || database == "SqlServer"))-->
- **Semantic search** (`specs/search.md`): Content is indexed by meaning, results are re-ranked, and the same index feeds the AI's answers (RAG).
<!--#endif-->
- **File storage**: Uploaded files go to storage that survives restarts and grows (disk, S3, Azure Blob).
- **Image resizing**: Uploaded images are resized and compressed for each use.
- **Photo location data removed** (`specs/profile-and-privacy.md`): GPS and other metadata are stripped from uploaded photos.
- **Your choice of database**: The app runs on PostgreSQL, SQL Server, MySQL or SQLite without rewriting.
<!--#if (offlineDb == true)-->
- **Offline database on the device** (`specs/todo.md`): The app keeps data on the device and works without a connection.
- **Sync when back online** (`specs/todo.md`): Changes made offline reach the server, and the server's reach the device.
- **Sync conflict handling** (`specs/todo.md`): The app decides what happens when one record changed in two places.
- **Opens offline** (`specs/apps.md`): The app starts without a connection and shows what it has.
<!--#endif-->
- **Time zones** (`specs/languages.md`): Times are stored once and shown in each user's own time zone.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Undo a delete**: Deleted records can be brought back for a while.
- **Change history**: Each record keeps who changed what and when.
- **Full-text search**: Users find records by the words in them, quickly and ranked.
- **Automatic backups**: The database is backed up on a schedule and kept away from its server.
- **Tested restore**: A backup has been restored, so you know it works and how long it takes.
- **Point-in-time restore**: The database can go back to any minute, not only to last night.
- **Spreadsheet import and export**: Users bring data in from Excel or CSV and take it out the same way.
- **PDF documents**: The app produces invoices, reports or certificates as PDF.
- **Archiving old data**: Old records move out of the way and stay retrievable.
<!--#endif-->

## Backend & APIs

- **Background jobs**: Slow work, like sending email or building reports, runs outside the user's request.
- **Background jobs across servers**: Jobs are stored centrally, in Redis or a database, so any server runs them and none twice.
- **Scheduled jobs**: Work runs on a timetable, like a nightly cleanup.
- **Job retries**: Failed jobs retry with a growing delay and end up somewhere you can see.
<!--#if (signalR == true)-->
- **Live job progress**: Users watch a long job's progress as it runs.
<!--#endif-->
- **Jobs dashboard**: Shows queued, running and failed jobs, and retries them.
- **Distributed locks**: Only one server at a time does a given piece of work.
<!--#if (signalR == true)-->
- **Real-time updates**: Screens change live when data changes, without a refresh.
<!--#endif-->
<!--#if (signalR == true && redis == true)-->
- **Real-time across servers**: Live updates reach users whichever server they're connected to.
<!--#endif-->
- **Typed API client**: The client calls the server through generated, type-checked methods.
- **API documentation**: Every endpoint is described with OpenAPI and can be tried in the browser.
- **API versioning**: Old clients keep working while the API grows.
- **Breaking change check** (bit CLI): A change that would break app versions still installed is caught before release.
- **Public API for customers**: Your customers' developers integrate through a documented API.
- **Resilient outside calls**: Calls to other services retry briefly and back off from one that's down.
- **Configuration per environment**: Settings differ between development, test and production without code changes.
- **Graceful shutdown**: Work in progress finishes when the server restarts.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Message queue**: Services hand work over through a queue, so a spike or an outage loses nothing.
- **Reliable events**: Events are saved with the data change, so none get lost when sending fails.
- **Outgoing webhooks**: Your app tells other systems when something happens.
- **Verified incoming webhooks**: Calls from payment and other providers are checked by their signature.
- **Safe retries**: A request repeated by a flaky network doesn't charge or create twice.
- **Settings changed at runtime**: Admins change settings without a new release.
<!--#endif-->

<!--#if (IsInsideProjectTemplate == true || (signalR == true))-->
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
<!--#endif-->
<!--#if (signalR == true && module == "Sales" && (database == "PostgreSQL" || database == "SqlServer"))-->
- **Answers from your own content** (`specs/search.md`): The assistant searches your documents and data before it answers.
<!--#endif-->
<!--#if (signalR == true)-->
- **Assistant limited to the user's rights** (`specs/ai-chat.md`): The assistant can only do what the signed-in user may do, whatever a prompt says.
- **AI usage limits** (`specs/ai-chat.md`): Caps per user or plan keep the AI bill predictable.
- **AI cost tracking** (`specs/ai-chat.md`): Tokens and cost are recorded per user and per feature.
- **Feedback on answers** (`specs/ai-chat.md`): Users rate answers, so you see where the assistant fails.
- **Suggested follow-up questions** (`specs/ai-chat.md`): The assistant offers the next questions to ask.
- **Regenerate an answer** (`specs/ai-chat.md`): Users ask for another answer to the same question.
- **Visible steps** (`specs/ai-chat.md`): Users see what the assistant is doing while it works.
- **Tamper-proof chat history** (`specs/ai-chat.md`): Answers are signed, so a history sent back can't put words in the assistant's mouth.
<!--#endif-->
<!--#if (signalR == true && multitenant == true)-->
- **Instructions per customer** (`specs/ai-chat.md`): Each customer organization gets its own assistant instructions.
<!--#endif-->
<!--#if (signalR == true && (module == "Admin" || module == "Sales"))-->
- **AI alt text for images** (`specs/products.md`): Uploaded images get a description for screen readers.
- **AI checks of uploaded images** (`specs/products.md`): An uploaded image is checked to be what it should be.
<!--#endif-->
<!--#if (signalR == true)-->
- **Handoff to a person** (`specs/ai-chat.md`): The assistant passes a conversation to your team when it can't help.
- **AI calls traced** (`specs/ai-chat.md`): Each AI call is traced with its tokens, duration and errors.
- **Your app inside your users' AI** (`specs/connected-apps.md`): Users connect ChatGPT, Claude or Copilot to your app and use it from there (MCP).
<!--#endif-->
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Content safety**: Harmful input and output are filtered.
- **AI quality tests**: Automated checks keep answers right after a prompt or model change.
- **Users told it's an AI**: The app says when users are talking to an AI, as the EU AI Act asks.
<!--#endif-->

<!--#endif-->
## Experience & languages

- **Responsive screens**: Every screen works on phones, tablets and desktops.
- **Dark mode**: A dark theme that follows the device or the user's choice.
- **Brand theme in one place**: Colors, fonts and shapes change from one place to fit a brand.
- **Design system presets**: The app switches between looks such as Fluent, Material or Cupertino.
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
- **Long lists stay fast**: Only the visible part of a long list is drawn.
- **Data grid**: Tables sort, filter, page and choose their columns.
- **Charts**: Numbers are shown as charts on dashboards.
- **Rich text editor**: Users write formatted text with headings, lists and links.
- **Image editor**: Users crop, rotate and adjust images before uploading them.
- **Splash screen and app icons**: Each platform gets its icons and a launch screen.
- **Unsaved changes warning**: Leaving a form with changes asks first.
- **Clear app data**: Users reset the app's stored files when something goes wrong.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Notification center**: A bell lists the user's recent notifications.
- **Onboarding tour**: New users are guided through the main screens.
- **Search across the app**: One search box finds pages and records.
- **Keyboard shortcuts**: Frequent actions have shortcuts.
- **Drag and drop**: Users reorder or move items by dragging.
- **Pull to refresh**: Pulling down a list on a phone refreshes it.
- **Help and FAQ**: Answers to common questions inside the app.
- **Feedback from the app**: Users send feedback or a bug report, with its context, from any screen.
- **Print-friendly pages**: Pages print cleanly.
<!--#endif-->

## Messaging

- **Transactional emails** (`specs/sign-in.md`): The app emails codes, confirmations and receipts.
- **Branded email templates**: Emails share one designed layout.
- **Emails in the user's language** (`specs/languages.md`): Each email is written in its reader's language.
- **Email deliverability**: SPF, DKIM and DMARC are set, so emails don't land in spam.
- **Text messages** (`specs/sign-in.md`): The app sends SMS for codes and alerts.
<!--#if (notification == true)-->
- **Web push notifications** (`specs/push-notifications.md`): Notifications reach users through the browser, even with the site closed.
- **Android push notifications** (`specs/push-notifications.md`): Notifications reach the Android app.
- **iOS push notifications** (`specs/push-notifications.md`): Notifications reach the iPhone and iPad app.
<!--#endif-->
<!--#if (notification == true || signalR == true)-->
- **Windows notifications** (`specs/push-notifications.md`): The Windows app shows system notifications.
<!--#endif-->
<!--#if (notification == true)-->
- **macOS push notifications** (`specs/push-notifications.md`): Notifications reach the Mac app.
- **Push opens the right screen** (`specs/push-notifications.md`): Tapping a notification lands on the page it's about.
<!--#endif-->
<!--#if (notification == true || signalR == true)-->
- **Push to groups of users** (`specs/push-notifications.md`): Send to a role, an organization or a segment, not only to one person.
<!--#endif-->
<!--#if (notification == true)-->
- **Push in each user's language** (`specs/push-notifications.md`): A notification reaches each user in their own language.
- **Notifications off per device** (`specs/push-notifications.md`): Users turn notifications off on one device and keep them on others.
<!--#endif-->
<!--#if (signalR == true)-->
- **Live alerts in the app** (`specs/push-notifications.md`): Signed-in users see an alert the moment something happens.
<!--#endif-->
- **One-click unsubscribe** (`specs/landing-page.md`): Every non-essential email can be unsubscribed from with one click.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **WhatsApp messages**: The app sends codes and notifications over WhatsApp.
- **Telegram messages**: The app sends notifications through a Telegram bot.
- **Push with custom actions**: A notification carries an action or buttons of your choice.
- **Scheduled notifications**: Notifications go out at a set time.
- **In-app announcements**: A banner or message shown inside the app to everyone or a segment.
- **Notification preferences**: Users choose what they're told about, and through which channel.
- **Live chat with support**: Users chat with a person from inside the app.
- **Contact form**: Visitors and users reach you from the app or the site.
- **Newsletter**: You email news to subscribers who asked for it.
<!--#endif-->

## Payments

- **Pricing page**: Plans and prices shown clearly before anyone signs up.
<!--#if (ads == true)-->
- **In-app ads with consent** (`specs/ads.md`): Ads, such as rewarded ones, shown only to users who agreed.
<!--#endif-->
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Online payments**: Customers pay by card or a local method on the web.
- **Subscriptions**: Plans bill monthly or yearly by themselves.
- **Local payment methods**: iDEAL, SEPA, Pix, UPI or the way people pay where you sell.
- **Free trials**: Customers try a paid plan before they pay.
- **Upgrade, downgrade and cancel**: Customers change or cancel their plan themselves, with fair proration.
- **Billing self-service**: Customers update their card and download invoices themselves.
- **Invoices and receipts**: Every payment produces a proper invoice.
- **VAT and sales tax**: Tax is charged and reported per country.
- **Merchant of record**: A provider sells on your behalf and handles tax worldwide.
- **Payment events handled**: The app reacts reliably to payments that succeed, fail or get refunded.
- **Failed payment recovery**: Retries and reminders when a card is declined.
- **Refunds**: Staff refund a payment in full or in part.
- **Coupons and discounts**: Codes and offers lower the price.
- **Usage-based billing**: Customers are charged by what they use.
- **Several currencies**: Prices are shown and charged in the customer's currency.
- **Google Play purchases**: In-app purchases and subscriptions in the Android app.
- **App Store purchases**: In-app purchases and subscriptions in the iOS app.
- **Marketplace payouts**: Payments are split and paid out to sellers.
<!--#endif-->

## Admin & support

- **Admin panel** (`specs/users-and-groups.md`): An area where your staff run the app.
<!--#if (module == "Admin" && signalR == true)-->
- **Live dashboard** (`specs/products.md`): Key numbers and charts that update as they change.
<!--#endif-->
- **User management** (`specs/users-and-groups.md`): Staff find, view, lock, unlock and delete users.
- **A user's sessions for staff** (`specs/sessions.md`): Staff see and end a user's sessions.
<!--#if (notification == true || signalR == true)-->
- **Message users from the admin panel** (`specs/push-notifications.md`): Staff send a notification to a user or to everyone.
<!--#endif-->
<!--#if (multitenant == true)-->
- **Customer organizations for staff** (`specs/tenants.md`): Staff see and manage the customer organizations.
<!--#endif-->
- **A user's data for staff** (`specs/profile-and-privacy.md`): Staff export a user's personal data when the user asks for it by email.
- **Diagnostics screen**: One screen shows the version, settings and checks needed to troubleshoot.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Audit log**: Who did what, and when, for staff to look up.
- **Content management**: Staff edit pages, questions and announcements without a developer.
- **Maintenance mode**: Users see a notice while you work, then carry on.
- **Support lookup**: Staff look up an account and its recent activity to help a user.
- **Business reports**: Exports of the data the business runs on.
<!--#endif-->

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
- **Security event log**: Sign-ins, failures and permission changes are recorded.
- **Two-factor required where it matters**: Staff areas and sensitive actions can demand a second factor.
- **Vulnerable package alerts**: Packages with known vulnerabilities are flagged automatically.
- **Scans of the live app** (bit Fabric): The deployed app is checked regularly for weaknesses visitors could find.
- **Signed app builds**: Mobile and desktop builds are signed, so stores and users trust them.
- **security.txt**: Researchers know how to report a vulnerability to you.
- **Open redirect protection**: Links that send users back after sign-in can't point to another site.
- **Development keys refused in production**: The app won't start in production with the development signing key.
- **Locked-down repository**: Only collaborators run the pipelines, tokens are read-only, and outsiders need approval.
- **Build provenance**: Each release is attested, so anyone can check where it was built.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Malware scan of uploads**: Uploaded files are scanned for malware.
- **Encryption at rest**: The database, files and backups are encrypted on disk.
- **Sensitive fields encrypted**: Fields such as ID numbers are encrypted inside the database too.
- **Secret scanning**: A key committed by mistake is caught.
- **Static security analysis**: The code is scanned for insecure patterns on each change.
- **Genuine app check**: The server tells real app installs from tampered ones, such as with Play Integrity.
- **Penetration test**: Someone outside the team tried to break in and reported what they found.
<!--#endif-->

## Privacy & compliance

- **Privacy policy** (`specs/profile-and-privacy.md`): Says what personal data is collected, why, and for how long.
- **Terms of service** (`specs/profile-and-privacy.md`): The rules of using the product.
<!--#if (appInsights == true || ads == true)-->
- **Cookie consent** (`specs/profile-and-privacy.md`): Asks before setting cookies that aren't essential, and keeps the answer.
<!--#endif-->
- **Nothing tracked by default**: Nothing but error logging runs before the user consents: no tracking cookie or script.
- **See my data** (`specs/profile-and-privacy.md`): Users see the personal data you hold on them (GDPR right of access).
- **Download my data** (`specs/profile-and-privacy.md`): Users download their data in a machine-readable file (GDPR portability).
- **Erasure everywhere** (`specs/profile-and-privacy.md`): Deleting an account removes the person's data everywhere, logs and providers included.
- **Correct my data** (`specs/profile-and-privacy.md`): Users correct their personal data themselves.
<!--#if (appInsights == true || ads == true)-->
- **Opt out of processing** (`specs/profile-and-privacy.md`): Users refuse marketing, analytics or profiling, and the app honors it.
<!--#endif-->
- **Retention rules**: Data is deleted automatically once it's no longer needed.
- **Data residency**: You choose the country where data is stored.
- **iOS privacy manifest**: The iOS app declares the data and APIs it uses, as Apple requires.
- **Sign-in data kept out of device backups**: Tokens aren't copied into the phone's cloud backup.
- **Accessibility statement** (`specs/landing-page.md`): States how accessible the product is, as the European Accessibility Act asks.
- **Legal notice (imprint)** (`specs/landing-page.md`): Your company's details, as some countries require on a site.
- **Open-source license notices**: Lists the packages the app uses and their licenses.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Consent records**: Who agreed to what, when, and to which version of the terms.
- **No personal data in logs**: Logs and traces leave out or mask personal data.
- **Subprocessor list**: A public list of the services that process your users' data.
- **Data processing agreement**: A DPA your business customers can sign.
- **Records of processing**: What you process, why and where, written down as the GDPR asks.
- **Breach response plan**: You know who to tell, and within how long, when data leaks.
- **Store privacy labels**: Google Play's data safety form and Apple's privacy labels are filled in truthfully.
- **Age check and parental consent**: Children's accounts get the consent the law asks for.
- **Software bill of materials**: A machine-readable list of every dependency and its version.
<!--#endif-->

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
<!--#endif-->
- **Real user performance**: Load and response times are measured on real users' devices.
- **Client and server correlated**: An error a user hits links to the server's logs for the same request.
- **Health checks**: An endpoint says whether the app and what it depends on are healthy.
- **Uptime monitoring** (bit Fabric): An outside service checks the app every minute.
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
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Log retention limits**: Logs are kept only as long as needed, for cost and privacy.
- **Scheduled journey checks**: A robot signs in and walks the main flows on a schedule.
<!--#endif-->

## Releases & updates

- **Force update** (`specs/apps.md`): App versions too old to work are told to update before they go on.
- **Update prompt** (`specs/apps.md`): Users are told a new version is available.
- **Web update without a broken page** (`specs/apps.md`): Open browser tabs move to a new release cleanly.
- **Windows auto-update** (`specs/apps.md`): The Windows app updates itself.
- **Client version known** (`specs/apps.md`): The server knows which app version each request comes from.
- **Store rating prompt** (`specs/apps.md`): Happy users are asked to rate the app at the right moment.
- **Feature flags** (`specs/users-and-groups.md`): Features turn on or off for some users without a release.
- **Versioned releases**: Every release has a version number tied to its code.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **macOS auto-update**: The Mac app updates itself.
- **Google Play in-app update**: Android users update without leaving the app.
- **What's new**: Users see what changed after an update.
- **Gradual rollout**: A release reaches a few users before everyone.
- **Remote configuration**: The app's behavior changes from the server without a store release.
- **Kill switch**: A broken feature is turned off at once.
- **A/B testing**: Two versions of a screen are compared on real users.
- **Release notes**: Each release lists what changed.
<!--#endif-->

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
<!--#endif-->
- **Response caching**: Whole responses are cached on the server and at the edge.
<!--#if (cloudflare == true)-->
- **Cache refreshed on change**: Cached pages refresh when their data changes.
<!--#endif-->
- **Runs on several servers**: Servers keep no state of their own, so you add more when needed.
- **Indexed queries**: Frequent queries have the indexes they need.
- **Slow query tracking**: Slow database queries are spotted automatically.
- **Good web performance score**: Key pages score well on Lighthouse and Core Web Vitals.
- **Client-side response cache**: The app reuses recent answers instead of asking the server again.
- **Web client on static hosting**: The web app can be served from a static host such as Cloudflare Pages.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Autoscaling**: Servers are added and removed with the load.
- **Read replicas**: Reads go to copies of the database, so the main one stays fast.
<!--#endif-->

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
- **Waitlist** (`specs/landing-page.md`): Collects emails before launch.
- **Launch email to the waitlist** (`specs/landing-page.md`): Everyone on the waitlist hears the day you launch.
- **Store rating on the site** (`specs/landing-page.md`): The site shows the app's live rating from the stores.
- **AI chat on the landing page** (`specs/landing-page.md`): Visitors ask an assistant about the product before signing up.
- **Product analytics**: Shows which features people use and where they drop off.
- **Store listing assets**: Screenshots, descriptions and preview videos for each app store.
- **Get-the-app banner**: The website points phone visitors to the app in their store.
- **Campaign tracking**: You see which campaign brought each sign-up.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Cookieless analytics**: Visits are counted without tracking people.
- **Documentation for users**: A guide to using the product.
- **Blog**: Articles that bring visitors from search.
- **Referral program**: Users are rewarded for bringing others.
<!--#endif-->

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
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Tests against a deployed environment**: The suite also runs against a real deployment.
- **Tests on mobile and desktop apps**: The native apps are tested, not only the web.
- **Load tests**: You know how many users the app handles before it slows.
- **Visual regression tests**: Screenshots are compared to catch unintended changes.
- **Code coverage**: You see which code no test runs.
<!--#endif-->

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
<!--#endif-->
- **Secrets in the pipeline**: Deployments read keys from encrypted secrets, never from files.
- **Mobile and desktop builds in CI**: Android, iOS and desktop apps are built and signed by the pipeline.
- **Keys and certificates made for you** (bit CLI): Signing keys and certificates are generated and stored safely.
- **One-command setup** (bit CLI): A new machine runs the project after one command.
<!--#if (aspire == true)-->
- **Whole app runs locally**: The database, cache and services start together for development, with a dashboard.
- **Emails caught in development**: Development emails land in a local inbox, never with real people.
<!--#endif-->
- **Dev container**: The development environment is defined in files and opens ready to code.
- **Develop in the cloud** (bit CLI): The project runs in a browser-based environment such as GitHub Codespaces.
- **Share a local build** (bit CLI): A temporary link shows the app on your machine to a phone or a colleague.
<!--#if (aspire == true)-->
- **Database browser for development**: A tool to look into the development database.
<!--#endif-->
- **Development machine check** (bit CLI): One command finds and fixes what's missing on a developer's machine.
- **Pinned tool versions**: Everyone on the team runs the same versions of the project's tools.
- **Dependency updates**: Packages and tools are updated regularly, with their changes read.
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Preview per pull request**: Each pull request gets its own temporary deployment.
- **Store uploads from CI**: Builds reach Google Play, the App Store or the Microsoft Store without manual steps.
- **Disaster recovery plan**: You know how to bring the app back on a new server, and how long it takes.
- **Several regions**: The app runs in more than one region and survives losing one.
<!--#endif-->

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
<!--#if (IsInsideProjectTemplate == true)-->

Not in the template yet:

- **Demo videos**: Tutorials and demos are recorded from the running app.
<!--#endif-->

<!--#if (IsInsideProjectTemplate == true)-->
## Integrations & collaboration

<!--#if (IsInsideProjectTemplate == true)-->
Not in the template yet:

- **Slack and Teams notifications**: The app posts to your customers' Slack or Microsoft Teams.
- **Zapier, Make and n8n**: Customers connect the app to other tools without code.
- **Connected accounts**: Users link their Google, Microsoft or other accounts so the app acts there for them.
- **Calendar sync**: Events go to and come from Google or Outlook calendars.
- **Maps and addresses**: Addresses are completed as users type and shown on a map.
- **Files from cloud drives**: Users pick files from Google Drive, OneDrive or Dropbox.
- **CRM sync**: Customers and leads flow to HubSpot, Salesforce or similar.
- **Accounting sync**: Invoices flow to the accounting software.
- **E-signatures**: Users sign documents inside the app.
- **Activity feed**: Users see what changed recently, and who changed it.
- **Comments and mentions**: Users discuss a record and mention each other.
- **Messages between users**: Users chat with each other inside the app.
- **Real-time co-editing**: Several people edit the same thing at once.
- **Who's online**: Users see who else is online or on the same page.
- **Video calls**: Users meet by video inside the app.
<!--#endif-->

<!--#endif-->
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
- **Operating system APIs** (`specs/sign-in.md`): The apps call Windows', Android's and Apple's own APIs directly, with no plugin in between.
