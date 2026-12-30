# The checklist

What today's apps are expected to have, whatever they're built with. Your own business features aren't here.

**Weight:**
- 5: users or the business are hurt without it.
- 4: expected of any serious product.
- 3: matters for most apps.
- 2: helps.
- 1: nice to have.

**Checked:**
- `code`: the code, its configuration, workflows and docs show whether the project has it.
- `you`: the code usually can't show it, because it's a setting in a provider's dashboard, a document, a measurement of the live app or something people do. It counts as there when the code does show it; otherwise the user checks it.

## Platforms & devices (`platforms`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| web-app | Web app | 5 | Runs in any modern browser, with nothing to install. | code |
| android-app | Android app | 5 | A native app for Android phones and tablets. | code |
| ios-app | iOS app | 5 | A native app for iPhone and iPad. | code |
| windows-app | Windows app | 3 | A native desktop app for Windows. | code |
| macos-app | macOS app | 3 | A native desktop app for Mac. | code |
| linux-app | Linux app | 1 | A desktop app for Linux. | code |
| pwa | Installable web app (PWA) | 3 | The website installs to the home screen or desktop and opens like an app. | code |
| tablet-layouts | Tablet layouts | 2 | Screens use a tablet's space instead of a stretched phone layout. | code |
| older-windows | Older Windows versions | 1 | The Windows app runs on versions companies still use, back to Windows 7. | code |
| kiosk-mode | Kiosk mode | 1 | The Windows app runs locked full screen on a shared device. | code |
| webview-check | Outdated WebView check | 1 | Android users with an outdated system WebView are sent to update it. | code |
| desktop-installer | Signed desktop installer | 2 | Desktop users download a signed installer from your own site. | code |
| deep-links | Deep links | 4 | A link opens the right screen in the installed app, or the web page when it isn't installed. | code |
| external-browser-sign-in | Sign-in through the system browser | 3 | Mobile and desktop apps finish social sign-in in the system browser, as providers require. | code |
| safe-areas | Notches and system bars | 2 | Layouts stay clear of notches, rounded corners and system bars. | code |
| network-awareness | Online and offline awareness | 2 | The app notices a lost connection and tells the user. | code |
| camera-photos | Camera and photos | 2 | Takes a photo or picks one from the device's gallery. | code |
| device-files | Device files | 2 | Opens and saves files on the device. | code |
| share-sheet | Share to other apps | 2 | Shares links, text or files through the system's share menu. | code |
| share-target | Receive shared content | 1 | The app appears in the share menu, so other apps can send content into it. | code |
| biometric-lock | Face or fingerprint confirmation | 2 | The user's face or fingerprint confirms a sensitive action. | code |
| local-notifications | Local reminders | 1 | Reminders scheduled on the device, without a server. | code |
| background-work-device | Background work on devices | 2 | Mobile and desktop apps keep syncing or uploading when they aren't in front. | code |
| app-shortcuts | App shortcuts | 1 | Long-press menus or jump lists open common actions directly. | code |
| home-widgets | Home screen widgets | 1 | Glanceable information on the phone's home screen. | code |
| browser-extension | Browser extension | 1 | A companion extension for Chrome, Edge or Firefox. | code |
| watch-tv-apps | Watch and TV apps | 1 | Companion apps for smartwatches or TVs. | code |

## Identity (`identity`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| sign-up-email | Sign up with email | 5 | People create an account with their email address. | code |
| sign-up-phone | Sign up with a phone number | 4 | People create an account with a phone number confirmed by text message. | code |
| password-sign-in | Password sign-in | 4 | Sign in with an email or phone number and a password. | code |
| email-code-sign-in | Sign-in code or magic link by email | 4 | A one-time code or link by email signs the user in without a password. | code |
| sms-code-sign-in | Sign-in code by text message | 3 | A one-time code by SMS signs the user in. | code |
| code-autofill | Code autofill from SMS | 3 | The browser or the Android app fills in the texted code by itself. | code |
| code-on-other-devices | Sign-in code on your other devices | 1 | The code also appears on devices where the user is already signed in. | code |
| social-sign-in | Social sign-in | 4 | Sign in with Google, Microsoft, GitHub or another account the user already has. | code |
| apple-sign-in | Sign in with Apple | 3 | Apple's sign-in, the usual way to meet the App Store's rule for iOS apps that offer other social sign-ins. | code |
| enterprise-sso | Enterprise single sign-on | 3 | Companies sign in through Entra ID, Keycloak, Okta or any OpenID Connect provider. | code |
| idp-groups-to-roles | Identity provider groups as roles | 1 | Groups from the company's identity provider become roles in the app. | code |
| saml-sso | SAML single sign-on | 1 | Sign-in for companies whose identity provider only speaks SAML. | code |
| passkeys | Passkeys | 4 | Sign in with a fingerprint, face or device PIN instead of a password. | code |
| twofa-app | Two-factor with an authenticator app | 4 | A second step with codes from an app such as Google or Microsoft Authenticator. | code |
| twofa-email | Two-factor by email | 3 | A second step with a code sent by email. | code |
| twofa-sms | Two-factor by text message | 3 | A second step with a code sent by SMS. | code |
| recovery-codes | Recovery codes | 3 | One-time codes let users in when they lose their second factor. | code |
| email-confirmation | Email confirmation | 4 | Proves the user owns an email address before the app trusts it. | code |
| phone-confirmation | Phone confirmation | 3 | Proves the user owns a phone number before the app trusts it. | code |
| password-reset | Password reset | 5 | Users who forget their password set a new one safely. | code |
| password-rules | Password rules | 2 | Passwords must meet a minimum length and strength. | code |
| breached-passwords | Breached password check | 2 | Passwords known from public breaches are refused. | code |
| lockout | Lockout after failed attempts | 4 | An account locks for a while after repeated wrong passwords or codes. | code |
| sign-up-bot-protection | Bot protection on sign-up | 3 | A CAPTCHA or similar check stops scripts from creating accounts. | code |
| disposable-email-block | Disposable email blocking | 1 | Sign-ups from throwaway email domains are refused. | code |
| stay-signed-in | Stay signed in | 3 | Users stay signed in across visits until they sign out. | code |
| short-lived-tokens | Short-lived tokens that renew | 3 | Access expires quickly and renews silently, so a stolen token is worth little. | code |
| sessions-list | Active sessions | 3 | Users see every device signed in to their account. | code |
| revoke-sessions | Sign out other devices | 3 | Users end any session, or all of them, from anywhere. | code |
| password-change-signs-out | Password change ends other sessions | 3 | Changing the password or revoking a session invalidates every token issued before. | code |
| sign-out-all-tabs | Sign-out across tabs | 1 | Signing out in one tab signs out every open tab. | code |
| session-limit | Limit on devices | 1 | Caps how many devices one account may use at once. | code |
| multi-account | Several accounts on one device | 2 | Switch between signed-in accounts without signing in again. | code |
| account-pin-lock | PIN lock per account | 1 | An account on a shared device is locked with its own PIN. | code |
| step-up | Confirm again for sensitive actions | 3 | A fresh code is asked for before changing the email or password or deleting the account. | code |
| new-sign-in-alert | New sign-in alerts | 2 | Users are told when their account is used on a new device. | code |
| account-linking | Several ways into one account | 2 | One account signs in with a password, Google or a passkey alike. | code |
| profile | Profile editing | 4 | Users change their name, photo and other details. | code |
| profile-photo | Profile photo | 2 | Users upload and crop a photo of themselves. | code |
| change-email-phone | Change email or phone | 3 | Users switch to a new email or number after confirming it. | code |
| delete-account | Delete my account | 5 | Users delete their own account from inside the app, as the app stores require. | code |
| invitations | Invitations | 3 | Users invite others by email or link to join them. | code |
| impersonation | Sign in as a user for support | 2 | Support staff see the app as a user sees it, with every use recorded. | code |
| oauth-provider | Your app as an OAuth provider | 2 | Other apps and AI assistants sign in to your app to act for a user. | code |
| connected-apps | Connected apps | 2 | Users see which apps and AI assistants they gave access, and revoke them. | code |
| personal-api-keys | Access for scripts and integrations | 2 | Users let their own scripts and integrations into their account, through OAuth or API keys. | code |
| guest-mode | Try before signing up | 2 | Visitors use the app anonymously and keep their work when they sign up. | code |

## Access & tenants (`access`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| roles | Roles | 5 | What users may do is grouped into roles such as admin and member. | code |
| permissions | Fine-grained permissions | 4 | Each action needs a permission that roles or users can be given. | code |
| roles-screen | Roles and permissions screen | 3 | Admins create roles and grant permissions without a developer. | code |
| server-side-checks | Every action checked on the server | 5 | The server enforces who may do what, never only the hidden buttons. | code |
| own-data-only | Users reach only their own data | 5 | Every query is limited to the records the user may see. | code |
| multi-tenancy | Multi-tenancy | 4 | Several customer companies share one app, each seeing only its own data. | code |
| tenant-isolation-default | Tenant isolation by default | 4 | Every query is filtered by tenant automatically, so a forgotten filter leaks nothing. | code |
| tenant-sign-up | Self-service organization sign-up | 3 | A new company creates its organization and starts without your help. | code |
| tenant-members | Organization members | 3 | An organization's admins invite, manage and remove its members. | code |
| tenant-switching | Several organizations per user | 2 | One person works in several organizations and switches between them. | code |
| tenant-roles | Roles per organization | 2 | A person can be an admin in one organization and a member in another. | code |
| tenant-branding | Branding per organization | 2 | Each customer sees its own logo and colors. | code |
| custom-domains | Custom domain per customer | 2 | Each customer reaches the app on a domain of its own. | code |
| plan-limits | Limits per plan | 3 | Features and quotas follow the customer's plan. | code |
| teams | Teams and groups | 2 | Users are grouped into teams that share access. | code |
| record-sharing | Sharing records | 2 | Users share a record with chosen people and set what they may do with it. | code |

## Data & storage (`data`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| migrations | Database migrations | 5 | Schema changes are versioned files, applied the same way in every environment. | code |
| zero-downtime-migrations | Zero-downtime migrations | 2 | Schema changes come in steps that the running version keeps working with. | code |
| seed-data | Seed data | 3 | A new database starts with the data the app needs. | code |
| private-schema | Database schema stays private | 4 | Clients get shaped data objects, never the database tables themselves. | code |
| server-validation | Validation on the server | 5 | Every input is checked on the server, whatever the client did. | code |
| shared-validation | One set of validation rules | 3 | Forms show the same rules the server enforces, written once. | code |
| concurrency | Edit conflict protection | 3 | Two people editing one record can't silently overwrite each other. | code |
| migration-rollback | Migration rollback on a failed deploy | 2 | A release that fails takes its schema change back with it. | code |
| soft-delete | Undo a delete | 2 | Deleted records can be brought back for a while. | code |
| change-history | Change history | 3 | Each record keeps who changed what and when. | code |
| server-paging | Paging, filtering and sorting on the server | 4 | Long lists load page by page, with filters and sorting done by the database. | code |
| full-text-search | Full-text search | 3 | Users find records by the words in them, quickly and ranked. | code |
| semantic-search | Semantic search | 2 | Content is indexed by meaning, results are re-ranked, and the same index feeds the AI's answers (RAG). | code |
| file-storage | File storage | 4 | Uploaded files go to storage that survives restarts and grows (disk, S3, Azure Blob). | code |
| image-processing | Image resizing | 2 | Uploaded images are resized and compressed for each use. | code |
| photo-metadata | Photo location data removed | 2 | GPS and other metadata are stripped from uploaded photos. | code |
| backups | Automatic backups | 5 | The database is backed up on a schedule and kept away from its server. | you |
| restore-tested | Tested restore | 3 | A backup has been restored, so you know it works and how long it takes. | you |
| point-in-time-restore | Point-in-time restore | 2 | The database can go back to any minute, not only to last night. | you |
| database-choice | Your choice of database | 2 | The app runs on PostgreSQL, SQL Server, MySQL or SQLite without rewriting. | code |
| offline-database | Offline database on the device | 3 | The app keeps data on the device and works without a connection. | code |
| offline-sync | Sync when back online | 3 | Changes made offline reach the server, and the server's reach the device. | code |
| sync-conflicts | Sync conflict handling | 2 | The app decides what happens when one record changed in two places. | code |
| offline-shell | Opens offline | 3 | The app starts without a connection and shows what it has. | code |
| spreadsheet-import-export | Spreadsheet import and export | 3 | Users bring data in from Excel or CSV and take it out the same way. | code |
| time-zones | Time zones | 3 | Times are stored once and shown in each user's own time zone. | code |
| data-archiving | Archiving old data | 1 | Old records move out of the way and stay retrievable. | code |

## Backend & APIs (`backend`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| background-jobs | Background jobs | 4 | Slow work, like sending email or building reports, runs outside the user's request. | code |
| scalable-jobs | Background jobs across servers | 3 | Jobs are stored centrally, in Redis or a database, so any server runs them and none twice. | code |
| scheduled-jobs | Scheduled jobs | 4 | Work runs on a timetable, like a nightly cleanup. | code |
| job-retries | Job retries | 3 | Failed jobs retry with a growing delay and end up somewhere you can see. | code |
| job-progress | Live job progress | 1 | Users watch a long job's progress as it runs. | code |
| jobs-dashboard | Jobs dashboard | 2 | Shows queued, running and failed jobs, and retries them. | code |
| distributed-locks | Distributed locks | 2 | Only one server at a time does a given piece of work. | code |
| realtime | Real-time updates | 4 | Screens change live when data changes, without a refresh. | code |
| realtime-scale | Real-time across servers | 2 | Live updates reach users whichever server they're connected to. | code |
| message-queue | Message queue | 2 | Services hand work over through a queue, so a spike or an outage loses nothing. | code |
| outbox | Reliable events | 2 | Events are saved with the data change, so none get lost when sending fails. | code |
| api-docs | API documentation | 3 | Every endpoint is described with OpenAPI and can be tried in the browser. | code |
| api-versioning | API versioning | 2 | Old clients keep working while the API grows. | code |
| breaking-change-check | Breaking change check | 3 | A change that would break app versions still installed is caught before release. | code |
| public-api | Public API for customers | 2 | Your customers' developers integrate through a documented API. | code |
| outgoing-webhooks | Outgoing webhooks | 2 | Your app tells other systems when something happens. | code |
| verified-webhooks | Verified incoming webhooks | 2 | Calls from payment and other providers are checked by their signature. | code |
| idempotency | Safe retries | 2 | A request repeated by a flaky network doesn't charge or create twice. | code |
| resilient-calls | Resilient outside calls | 3 | Calls to other services retry briefly and back off from one that's down. | code |
| env-config | Configuration per environment | 4 | Settings differ between development, test and production without code changes. | code |
| runtime-settings | Settings changed at runtime | 2 | Admins change settings without a new release. | code |
| graceful-shutdown | Graceful shutdown | 2 | Work in progress finishes when the server restarts. | code |

## AI features (`ai`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| ai-chat | AI assistant in the app | 4 | An assistant inside the app answers users in plain language. | code |
| ai-streaming | Streaming answers | 3 | Answers appear word by word as they're written. | code |
| ai-history | Chat history | 2 | Conversations are kept and can be picked up again. | code |
| ai-tools | Assistant that takes actions | 4 | The assistant calls the app's own functions to do things, not only to talk. | code |
| ai-approval | Approval before risky actions | 3 | The assistant asks the user before it does something that can't be undone. | code |
| ai-navigation | Assistant opens the right page | 2 | The assistant knows the app's pages and takes the user there. | code |
| ai-runtime-prompt | System prompt changed at runtime | 3 | Admins change the assistant's instructions without a release. | code |
| ai-speech-to-text | Speech to text | 3 | Users talk instead of typing. | code |
| ai-text-to-speech | Text to speech | 2 | Answers are read aloud. | code |
| ai-live-voice | Live voice conversation | 2 | Users talk with the assistant in real time, like a call. | code |
| ai-file-upload | Files and images in chat | 3 | Users attach documents or photos for the assistant to read. | code |
| ai-provider-choice | Switchable AI provider | 3 | OpenAI, Azure, Anthropic or another provider is a setting, not a rewrite. | code |
| ai-local-model | Self-hosted models | 2 | The assistant runs on a model you host, so prompts never leave. | code |
| ai-own-content | Answers from your own content | 3 | The assistant searches your documents and data before it answers. | code |
| ai-user-scoped | Assistant limited to the user's rights | 4 | The assistant can only do what the signed-in user may do, whatever a prompt says. | code |
| ai-usage-limits | AI usage limits | 3 | Caps per user or plan keep the AI bill predictable. | code |
| ai-cost-tracking | AI cost tracking | 2 | Tokens and cost are recorded per user and per feature. | code |
| ai-safety | Content safety | 2 | Harmful input and output are filtered. | code |
| ai-feedback | Feedback on answers | 1 | Users rate answers, so you see where the assistant fails. | code |
| ai-suggestions | Suggested follow-up questions | 1 | The assistant offers the next questions to ask. | code |
| ai-regenerate | Regenerate an answer | 1 | Users ask for another answer to the same question. | code |
| ai-steps | Visible steps | 1 | Users see what the assistant is doing while it works. | code |
| ai-signed-answers | Tamper-proof chat history | 1 | Answers are signed, so a history sent back can't put words in the assistant's mouth. | code |
| ai-tenant-prompts | Instructions per customer | 1 | Each customer organization gets its own assistant instructions. | code |
| ai-alt-text | AI alt text for images | 1 | Uploaded images get a description for screen readers. | code |
| ai-image-check | AI checks of uploaded images | 1 | An uploaded image is checked to be what it should be. | code |
| ai-human-handoff | Handoff to a person | 2 | The assistant passes a conversation to your team when it can't help. | code |
| ai-tracing | AI calls traced | 2 | Each AI call is traced with its tokens, duration and errors. | code |
| ai-evals | AI quality tests | 2 | Automated checks keep answers right after a prompt or model change. | code |
| ai-mcp-for-users | Your app inside your users' AI | 3 | Users connect ChatGPT, Claude or Copilot to your app and use it from there (MCP). | code |
| ai-transparency | Users told it's an AI | 2 | The app says when users are talking to an AI, as the EU AI Act asks. | code |

## Experience & languages (`experience`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| responsive | Responsive screens | 5 | Every screen works on phones, tablets and desktops. | code |
| dark-mode | Dark mode | 3 | A dark theme that follows the device or the user's choice. | code |
| brand-theme | Brand theme in one place | 2 | Colors, fonts and shapes change from one place to fit a brand. | code |
| design-presets | Design system presets | 1 | The app switches between looks such as Fluent, Material or Cupertino. | code |
| many-languages | Several languages | 4 | The interface is translated and users pick their language. | code |
| right-to-left | Right-to-left languages | 2 | Arabic, Persian and Hebrew are shown mirrored and correct. | code |
| local-formats | Local dates, numbers and currencies | 3 | Formats follow each user's language and region. | code |
| language-detection | Starts in the user's language | 2 | The app opens in the browser's or device's language. | code |
| ai-translations | Missing translations filled by AI | 2 | New texts are translated into every language by an AI, and checked in CI. | code |
| other-calendars | Other calendars | 1 | Dates show in calendars such as the Persian one where users expect them. | code |
| accessibility | Accessible | 4 | Screen readers, keyboards and contrast work, as WCAG asks. | code |
| text-scaling | Larger text respected | 2 | Text follows the user's font size setting. | code |
| reduced-motion | Reduced motion respected | 1 | Animations calm down for users who ask the system for less motion. | code |
| loading-empty-error | Loading, empty and error states | 3 | Every screen shows clearly when it's loading, empty or failed. | code |
| error-pages | Friendly error pages | 3 | Custom pages for "not found", "no access" and server errors. | code |
| clear-errors | Clear error messages | 3 | Users see what went wrong and what to do, never a stack trace. | code |
| toasts | Confirmations and alerts | 2 | Short messages confirm actions or warn about problems. | code |
| notification-center | Notification center | 2 | A bell lists the user's recent notifications. | code |
| onboarding-tour | Onboarding tour | 2 | New users are guided through the main screens. | code |
| app-search | Search across the app | 2 | One search box finds pages and records. | code |
| keyboard-shortcuts | Keyboard shortcuts | 1 | Frequent actions have shortcuts. | code |
| long-lists | Long lists stay fast | 3 | Only the visible part of a long list is drawn. | code |
| diagrams | Diagrams and visual editors | 1 | Users build flowcharts, diagrams or node-based workflows inside the app. | code |
| unsaved-changes | Unsaved changes warning | 1 | Leaving a form with changes asks first. | code |
| help-center | Help and FAQ | 2 | Answers to common questions inside the app. | code |
| clear-app-data | Clear app data | 1 | Users reset the app's stored files when something goes wrong. | code |
| feedback-from-app | Feedback from the app | 2 | Users send feedback or a bug report, with its context, from any screen. | code |
| print-friendly | Print-friendly pages | 1 | Pages print cleanly. | code |

## Messaging (`messaging`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| transactional-email | Transactional emails | 5 | The app emails codes, confirmations and receipts. | code |
| email-templates | Branded email templates | 3 | Emails share one designed layout. | code |
| email-in-language | Emails in the user's language | 2 | Each email is written in its reader's language. | code |
| email-deliverability | Email deliverability | 3 | SPF, DKIM and DMARC are set, so emails don't land in spam. | you |
| sms | Text messages | 3 | The app sends SMS for codes and alerts. | code |
| whatsapp | WhatsApp messages | 2 | The app sends codes or notifications over WhatsApp. | code |
| telegram | Telegram messages | 1 | The app sends codes or notifications through Telegram. | code |
| web-push | Web push notifications | 3 | Notifications reach users through the browser, even with the site closed. | code |
| android-push | Android push notifications | 4 | Notifications reach the Android app. | code |
| ios-push | iOS push notifications | 4 | Notifications reach the iPhone and iPad app. | code |
| windows-notifications | Windows notifications | 1 | The Windows app shows system notifications. | code |
| macos-push | macOS push notifications | 1 | Notifications reach the Mac app. | code |
| push-actions | Push with custom actions | 2 | A notification carries an action or buttons of your choice. | code |
| push-opens-screen | Push opens the right screen | 3 | Tapping a notification lands on the page it's about. | code |
| push-to-groups | Push to groups of users | 3 | Send to a role, an organization or a segment, not only to one person. | code |
| push-by-language | Push in each user's language | 1 | A notification reaches each user in their own language. | code |
| push-per-device | Notifications off per device | 1 | Users turn notifications off on one device and keep them on others. | code |
| push-scheduled | Scheduled notifications | 1 | Notifications go out at a set time. | code |
| live-alerts | Live alerts in the app | 2 | Signed-in users see an alert the moment something happens. | code |
| announcements | In-app announcements | 2 | A banner or message shown inside the app to everyone or a segment. | code |
| notification-preferences | Notification preferences | 3 | Users choose what they're told about, and through which channel. | code |
| unsubscribe | One-click unsubscribe | 3 | Every non-essential email can be unsubscribed from with one click. | code |
| support-chat | Live chat with support | 2 | Users chat with a person from inside the app. | code |
| contact-form | Contact form | 2 | Visitors and users reach you from the app or the site. | code |
| newsletter | Newsletter | 1 | You email news to subscribers who asked for it. | code |

## Payments (`payments`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| card-payments | Online payments | 4 | Customers pay by card or a local method on the web. | code |
| subscriptions | Subscriptions | 4 | Plans bill monthly or yearly by themselves. | code |
| local-payment-methods | Local payment methods | 2 | iDEAL, SEPA, Pix, UPI or the way people pay where you sell. | code |
| free-trial | Free trials | 3 | Customers try a paid plan before they pay. | code |
| plan-changes | Upgrade, downgrade and cancel | 3 | Customers change or cancel their plan themselves, with fair proration. | code |
| billing-portal | Billing self-service | 3 | Customers update their card and download invoices themselves. | code |
| invoices | Invoices and receipts | 4 | Every payment produces a proper invoice. | code |
| sales-tax | VAT and sales tax | 4 | Tax is charged and reported per country. | code |
| merchant-of-record | Merchant of record | 2 | A provider sells on your behalf and handles tax worldwide. | code |
| payment-events | Payment events handled | 4 | The app reacts reliably to payments that succeed, fail or get refunded. | code |
| pricing-page | Pricing page | 3 | Plans and prices shown clearly before anyone signs up. | code |
| failed-payment-recovery | Failed payment recovery | 2 | Retries and reminders when a card is declined. | code |
| refunds | Refunds | 2 | Staff refund a payment in full or in part. | code |
| coupons | Coupons and discounts | 2 | Codes and offers lower the price. | code |
| usage-billing | Usage-based billing | 2 | Customers are charged by what they use. | code |
| multi-currency | Several currencies | 2 | Prices are shown and charged in the customer's currency. | code |
| google-play-billing | Google Play purchases | 3 | In-app purchases and subscriptions in the Android app. | code |
| app-store-purchases | App Store purchases | 3 | In-app purchases and subscriptions in the iOS app. | code |
| marketplace-payouts | Marketplace payouts | 1 | Payments are split and paid out to sellers. | code |
| ads | In-app ads with consent | 1 | Ads, such as rewarded ones, shown only to users who agreed. | code |

## Admin & support (`admin`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| admin-panel | Admin panel | 4 | An area where your staff run the app. | code |
| live-dashboard | Live dashboard | 3 | Key numbers and charts that update as they change. | code |
| user-management | User management | 4 | Staff find, view, disable, enable and delete users. | code |
| user-sessions-admin | A user's sessions for staff | 2 | Staff see and end a user's sessions. | code |
| message-users | Message users from the admin panel | 2 | Staff send a notification to a user or to everyone. | code |
| tenant-admin | Customer organizations for staff | 3 | Staff see and manage the customer organizations. | code |
| user-data-export-admin | A user's data for staff | 2 | Staff export a user's personal data when the user asks for it by email. | code |
| audit-log | Audit log | 3 | Who did what, and when, for staff to look up. | code |
| content-management | Content management | 2 | Staff edit pages, questions and announcements without a developer. | code |
| maintenance-mode | Maintenance mode | 2 | Users see a notice while you work, then carry on. | code |
| support-lookup | Support lookup | 2 | Staff look up an account and its recent activity to help a user. | code |
| diagnostics-screen | Diagnostics screen | 2 | One screen shows the version, settings and checks needed to troubleshoot. | code |
| business-reports | Business reports | 2 | Exports of the data the business runs on. | code |

## Security (`security`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| https-hsts | HTTPS everywhere | 5 | All traffic is encrypted, and browsers are told never to use plain HTTP. | code |
| security-headers | Security headers | 4 | Content Security Policy and other headers block common browser attacks. | code |
| strict-cors | Strict CORS | 3 | Only your own sites may call your API from a browser. | code |
| csrf | Cross-site request forgery protection | 4 | Other sites can't make a signed-in user's browser act for them. | code |
| output-encoding | Safe output | 5 | Text users enter is never run as code in the page. | code |
| injection-safe | Injection-safe queries | 5 | Database queries are parameterized, never built from user text. | code |
| secrets-outside-code | Secrets outside the code | 5 | Keys and passwords aren't in the repository, apart from development values the CI/CD pipeline replaces. | code |
| no-secrets-in-client | No secrets in the client | 5 | The browser and app bundles hold no key that opens your data; keys meant to be public, such as an OpenTelemetry ingestion key, are fine. | code |
| password-hashing | Modern password hashing | 5 | Passwords are stored only as slow, salted hashes. | code |
| rate-limiting | Rate limiting | 4 | Requests per user or address are capped to stop abuse and guessing. | code |
| ddos-protection | DDoS protection and firewall | 3 | Traffic passes a shield, such as Cloudflare, before it reaches the server. | you |
| no-open-ports | No open inbound ports | 2 | The server is reached through a tunnel, so nothing on it faces the internet. | you |
| safe-uploads | Safe file uploads | 4 | Uploads are checked for type and size and never served as runnable code. | code |
| upload-malware-scan | Malware scan of uploads | 1 | Uploaded files are scanned for malware. | code |
| secure-device-storage | Secure storage on devices | 3 | Tokens on phones and desktops sit in the system's secure storage. | code |
| key-rotation | Key rotation | 2 | Signing keys and certificates are replaced without signing everyone out. | code |
| encryption-at-rest | Encryption at rest | 3 | The database, files and backups are encrypted on disk. | you |
| field-encryption | Sensitive fields encrypted | 2 | Fields such as ID numbers are encrypted inside the database too. | code |
| no-account-enumeration | No account enumeration | 2 | Sign-in and reset answers don't reveal which emails have accounts. | code |
| security-log | Security event log | 3 | Sign-ins, failures and permission changes are recorded. | code |
| required-2fa | Two-factor required where it matters | 3 | Staff areas and sensitive actions can demand a second factor. | code |
| vulnerable-packages | Vulnerable package alerts | 4 | Packages with known vulnerabilities are flagged automatically. | you |
| secret-scanning | Secret scanning | 3 | A key committed by mistake is caught. | you |
| code-scanning | Static security analysis | 3 | The code is scanned for insecure patterns on each change. | you |
| live-app-scans | Scans of the live app | 2 | The deployed app is checked regularly for weaknesses visitors could find. | you |
| signed-builds | Signed app builds | 3 | Mobile and desktop builds are signed, so stores and users trust them. | code |
| app-integrity | Genuine app check | 1 | The server tells real app installs from tampered ones, such as with Play Integrity. | code |
| security-txt | security.txt | 1 | Researchers know how to report a vulnerability to you. | code |
| open-redirect | Open redirect protection | 3 | Links that send users back after sign-in can't point to another site. | code |
| dev-keys-refused | Development keys refused in production | 2 | The app won't start in production with the development signing key. | code |
| repo-hardening | Locked-down repository | 2 | Only collaborators run the pipelines, tokens are read-only, and outsiders need approval. | you |
| build-provenance | Build provenance | 1 | Each release is attested, so anyone can check where it was built. | code |
| pen-test | Penetration test | 2 | Someone outside the team tried to break in and reported what they found. | you |

## Privacy & compliance (`privacy`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| privacy-policy | Privacy policy | 5 | Says what personal data is collected, why, and for how long. | code |
| terms | Terms of service | 4 | The rules of using the product. | code |
| cookie-consent | Cookie consent | 3 | Asks before setting cookies that aren't essential, and keeps the answer. | code |
| essential-only-default | Nothing tracked by default | 3 | Nothing but error logging runs before the user consents: no tracking cookie or script. | code |
| gdpr-access | See my data | 3 | Users see the personal data you hold on them (GDPR right of access). | code |
| gdpr-portability | Download my data | 3 | Users download their data in a machine-readable file (GDPR portability). | code |
| gdpr-erasure | Erasure everywhere | 4 | Deleting an account removes the person's data everywhere, logs and providers included. | code |
| gdpr-rectification | Correct my data | 3 | Users correct their personal data themselves. | code |
| gdpr-objection | Opt out of processing | 2 | Users refuse marketing, analytics or profiling, and the app honors it. | code |
| consent-records | Consent records | 3 | Who agreed to what, when, and to which version of the terms. | code |
| retention | Retention rules | 3 | Data is deleted automatically once it's no longer needed. | code |
| data-residency | Data residency | 3 | You choose the country where data is stored. | you |
| no-personal-data-in-logs | No personal data in logs | 3 | Logs and traces leave out or mask personal data. | code |
| subprocessors | Subprocessor list | 2 | A public list of the services that process your users' data. | you |
| dpa | Data processing agreement | 2 | A DPA your business customers can sign. | you |
| processing-records | Records of processing | 2 | What you process, why and where, written down as the GDPR asks. | you |
| breach-plan | Breach response plan | 2 | You know who to tell, and within how long, when data leaks. | you |
| store-privacy-labels | Store privacy labels | 3 | Google Play's data safety form and Apple's privacy labels are filled in truthfully. | you |
| ios-privacy-manifest | iOS privacy manifest | 2 | The iOS app declares the data and APIs it uses, as Apple requires. | code |
| backup-exclusion | Sign-in data kept out of device backups | 1 | Tokens aren't copied into the phone's cloud backup. | code |
| age-check | Age check and parental consent | 1 | Children's accounts get the consent the law asks for. | code |
| accessibility-statement | Accessibility statement | 1 | States how accessible the product is, as the European Accessibility Act asks. | code |
| legal-notice | Legal notice (imprint) | 1 | Your company's details, as some countries require on a site. | code |
| license-notices | Open-source license notices | 1 | Lists the packages the app uses and their licenses. | code |
| sbom | Software bill of materials | 1 | A machine-readable list of every dependency and its version. | code |

## Observability (`observability`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| structured-logs | Structured logs | 4 | Logs are records with fields, searchable by user, request or error. | code |
| central-logs | Logs in one place | 4 | Logs from every server and app land in one searchable place. | code |
| tracing | Distributed tracing | 3 | One request is followed through the app, the server, the database and other services. | code |
| metrics | Metrics | 3 | Counts and timings, like requests, errors and queue length, over time. | code |
| otlp | Open telemetry format (OTLP) | 3 | Telemetry goes out in an open format that any vendor or self-hosted tool reads. | code |
| smart-sampling | Cost-effective sampling | 3 | Every error and slow request is kept, and only a sample of the rest. | code |
| client-errors | Client error reporting | 4 | Errors in the browser and the apps reach you with their context. | code |
| error-tracking | Error tracking | 4 | Exceptions are grouped, counted and alerted on, not just logged. | code |
| real-user-performance | Real user performance | 2 | Load and response times are measured on real users' devices. | code |
| request-correlation | Client and server correlated | 2 | An error a user hits links to the server's logs for the same request. | code |
| health-checks | Health checks | 4 | An endpoint says whether the app and what it depends on are healthy. | code |
| uptime-monitoring | Uptime monitoring | 4 | An outside service checks the app every minute and tells you when it's down. | you |
| dependency-health | Health of every dependency | 2 | The database, email, SMS, push, AI and the rest each report their own health. | code |
| incidents | Incidents | 2 | An outage is opened, updated and closed with a timeline. | you |
| status-page | Public status page | 3 | Customers see whether the app is up and what's being fixed. | you |
| maintenance-notices | Scheduled maintenance notices | 2 | Planned work is announced ahead of time on the status page. | you |
| status-followers | Status page followers | 1 | Visitors follow the status page by push or RSS. | you |
| outage-notice | Outage notice in the app | 2 | Users see a notice inside the app during an incident or maintenance. | code |
| sla-reports | SLA reports | 2 | Monthly uptime reports to show business customers. | you |
| deployment-history | Deployment history | 2 | Each release is recorded, so an incident can be tied to what changed. | you |
| cert-expiry | Certificate and domain expiry alerts | 3 | You're warned before the TLS certificate or the domain runs out. | you |
| readable-stack-traces | Readable release stack traces | 1 | Stack traces from release builds are turned back into readable ones. | code |
| ops-dashboard | Operations dashboard | 2 | Traffic, errors and response times on one screen. | code |
| user-diagnostics | Diagnostics from users | 2 | A user sends a diagnostic report to support in one tap. | code |
| log-retention | Log retention limits | 2 | Logs are kept only as long as needed, for cost and privacy. | you |
| journey-checks | Scheduled journey checks | 1 | A robot signs in and walks the main flows on a schedule. | you |

## Releases & updates (`releases`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| force-update | Force update | 4 | App versions too old to work are told to update before they go on. | code |
| update-prompt | Update prompt | 3 | Users are told a new version is available. | code |
| web-update | Web update without a broken page | 3 | Open browser tabs move to a new release cleanly. | code |
| windows-auto-update | Windows auto-update | 2 | The Windows app updates itself. | code |
| macos-auto-update | macOS auto-update | 1 | The Mac app updates itself. | code |
| play-in-app-update | Google Play in-app update | 2 | Android users update without leaving the app. | code |
| client-version | Client version known | 2 | The server knows which app version each request comes from. | code |
| rating-prompt | Store rating prompt | 2 | Happy users are asked to rate the app at the right moment. | code |
| whats-new | What's new | 1 | Users see what changed after an update. | code |
| feature-flags | Feature flags | 3 | Features turn on or off for some users without a release. | code |
| gradual-rollout | Gradual rollout | 2 | A release reaches a few users before everyone. | code |
| remote-config | Remote configuration | 2 | The app's behavior changes from the server without a store release. | code |
| kill-switch | Kill switch | 2 | A broken feature is turned off at once. | code |
| ab-testing | A/B testing | 1 | Two versions of a screen are compared on real users. | code |
| versioning | Versioned releases | 3 | Every release has a version number tied to its code. | code |
| release-notes | Release notes | 2 | Each release lists what changed. | code |

## Performance & scale (`performance`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| prerendering | Fast first screen | 4 | The first screen arrives as ready HTML, before the app finishes loading. | code |
| cdn | CDN | 3 | Images, scripts and styles come from servers near the user. | you |
| compression | Compression | 3 | Responses are compressed with Brotli or gzip. | code |
| asset-caching | Long-lived asset caching | 3 | Files carry a version in their name, so browsers cache them safely. | code |
| lazy-loading | Lazy loading | 3 | Code for rarely used screens downloads only when it's needed. | code |
| small-download | Small download size | 3 | Unused code is trimmed so the first download stays small. | code |
| image-optimization | Optimized images | 2 | Images are sized for the screen and served in modern formats. | code |
| shared-cache | Shared cache | 3 | Expensive results are cached once and shared across servers. | code |
| response-caching | Response caching | 3 | Whole responses are cached on the server and at the edge. | code |
| cache-purge | Cache refreshed on change | 2 | Cached pages refresh when their data changes. | code |
| stateless-servers | Runs on several servers | 3 | Servers keep no state of their own, so you add more when needed. | code |
| autoscaling | Autoscaling | 1 | Servers are added and removed with the load. | you |
| query-indexes | Indexed queries | 3 | Frequent queries have the indexes they need. | code |
| slow-query-tracking | Slow query tracking | 2 | Slow database queries are spotted automatically. | code |
| web-vitals-score | Good web performance score | 2 | Key pages score well on Lighthouse and Core Web Vitals. | you |
| client-response-cache | Client-side response cache | 2 | The app reuses recent answers instead of asking the server again. | code |
| static-web-hosting | Web client on static hosting | 1 | The web app can be served from a static host such as Cloudflare Pages. | code |
| read-replicas | Read replicas | 1 | Reads go to copies of the database, so the main one stays fast. | code |

## SEO & growth (`growth`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| landing-page | Landing page | 4 | A public page explains the product and turns visitors into users. | code |
| crawlable-pages | Pages search engines can read | 4 | Public pages are rendered on the server, so search engines see their content. | code |
| page-meta | Title and description per page | 3 | Each page has its own title and description for search results. | code |
| share-previews | Link previews | 3 | Shared links show a title, a description and an image in social apps and chats. | code |
| sitemap | Sitemap | 3 | Search engines get the list of your pages. | code |
| robots-txt | robots.txt | 2 | Tells crawlers what to read and what to skip. | code |
| seo-checks | SEO checks of the live site | 2 | The deployed site is checked for titles, descriptions, canonical links and the like. | you |
| structured-data | Structured data | 2 | Pages describe themselves to search engines with schema.org. | code |
| ai-readable-site | Readable by AI search | 2 | AI assistants get a clean, complete text of your site, such as through llms.txt. | code |
| language-versions | Language versions linked | 2 | Search engines know each page's translations (hreflang). | code |
| waitlist | Waitlist | 2 | Collects emails before launch. | code |
| launch-email | Launch email to the waitlist | 1 | Everyone on the waitlist hears the day you launch. | code |
| store-rating-on-site | Store rating on the site | 1 | The site shows the app's live rating from the stores. | code |
| landing-chat | AI chat on the landing page | 1 | Visitors ask an assistant about the product before signing up. | code |
| product-analytics | Product analytics | 3 | Shows which features people use and where they drop off. | code |
| cookieless-analytics | Cookieless analytics | 2 | Visits are counted without tracking people. | code |
| store-listing-assets | Store listing assets | 3 | Screenshots, descriptions and preview videos for each app store. | you |
| get-the-app-banner | Get-the-app banner | 1 | The website points phone visitors to the app in their store. | code |
| user-docs | Documentation for users | 2 | A guide to using the product. | you |
| blog | Blog | 1 | Articles that bring visitors from search. | you |
| referrals | Referral program | 1 | Users are rewarded for bringing others. | code |
| campaign-tracking | Campaign tracking | 1 | You see which campaign brought each sign-up. | code |

## Testing & quality (`quality`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| unit-tests | Unit tests | 4 | Small tests of logic run in seconds. | code |
| integration-tests | Integration tests | 4 | Tests call the real API on a real database. | code |
| ui-tests | UI tests in a real browser | 3 | Tests click through the screens like a user. | code |
| component-tests | Component tests | 2 | Single UI components are tested in memory. | code |
| test-data | Test data and test server | 3 | Tests start from known data on a server built for tests. | code |
| deployed-tests | Tests against a deployed environment | 2 | The suite also runs against a real deployment. | code |
| mobile-desktop-tests | Tests on mobile and desktop apps | 2 | The native apps are tested, not only the web. | code |
| load-tests | Load tests | 2 | You know how many users the app handles before it slows. | code |
| accessibility-tests | Accessibility tests | 2 | Accessibility is checked automatically. | code |
| visual-tests | Visual regression tests | 1 | Screenshots are compared to catch unintended changes. | code |
| regression-tests | A test for every bug fixed | 2 | A fixed bug gets a test, so it can't come back unnoticed. | code |
| seo-tests | SEO tests | 1 | Tests check that pages stay readable for search engines. | code |
| translation-check | Translations checked in CI | 1 | A missing translation fails the build. | code |
| code-coverage | Code coverage | 1 | You see which code no test runs. | code |
| formatting | Enforced formatting | 2 | One code style, checked automatically. | code |
| static-analysis | Static analysis | 3 | The compiler or a linter stops common mistakes, with warnings treated as errors. | code |
| type-safety | Type-checked code | 3 | Types and null checks catch mistakes before the code runs. | code |
| merge-checks | Checks before merging | 3 | A change can't merge while its build or tests fail. | you |
| reviewed-changes | Every change reviewed | 3 | Each change is reviewed before it's merged. | you |
| developer-docs | Developer documentation | 3 | How the project is built, and why, is written down in the repository. | code |

## DevOps & delivery (`delivery`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| ci | CI pipeline | 4 | Every change is built and tested automatically. | code |
| cd | CD pipeline | 4 | Releases deploy automatically, with nothing copied by hand. | code |
| test-environment | Separate test environment | 4 | Changes are seen in a test environment before users get them. | code |
| pr-previews | Preview per pull request | 1 | Each pull request gets its own temporary deployment. | code |
| infrastructure-as-code | Infrastructure as code | 3 | Servers and services are described in files, so they can be rebuilt. | code |
| containers | Containers | 3 | The app ships as container images that run the same everywhere. | code |
| own-server | Runs on your own server | 3 | Deploys to any Linux machine, not to one vendor's platform. | code |
| no-cloud-lock-in | No cloud lock-in | 3 | Moving to another provider needs no rewrite. | code |
| custom-domain-tls | Your domain with automatic TLS | 4 | The app runs on your domain with certificates renewed by themselves. | you |
| zero-downtime-deploys | Zero-downtime deploys | 2 | Users aren't cut off while a release goes out. | code |
| rollback | Rollback | 3 | A bad release is undone in minutes. | code |
| deploy-health-wait | Deploy waits for health | 2 | A release finishes only once the new version reports healthy. | code |
| cdn-purge-on-deploy | CDN purged on deploy | 1 | Cached pages are refreshed when a release goes out. | code |
| pipeline-secrets | Secrets in the pipeline | 3 | Deployments read keys from encrypted secrets, never from files. | code |
| native-builds | Mobile and desktop builds in CI | 3 | Android, iOS and desktop apps are built and signed by the pipeline. | code |
| store-uploads | Store uploads from CI | 2 | Builds reach Google Play, the App Store or the Microsoft Store without manual steps. | code |
| keys-and-certificates | Keys and certificates made for you | 2 | Signing keys and certificates are generated and stored safely. | code |
| one-command-setup | One-command setup | 3 | A new machine runs the project after one command. | code |
| local-orchestration | Whole app runs locally | 3 | The database, cache and services start together for development, with a dashboard. | code |
| local-email-inbox | Emails caught in development | 2 | Development emails land in a local inbox, never with real people. | code |
| dev-container | Dev container | 2 | The development environment is defined in files and opens ready to code. | code |
| cloud-dev | Develop in the cloud | 2 | The project runs in a browser-based environment such as GitHub Codespaces. | code |
| share-local-build | Share a local build | 1 | A temporary link shows the app on your machine to a phone or a colleague. | code |
| dev-db-browser | Database browser for development | 1 | A tool to look into the development database. | code |
| machine-check | Development machine check | 1 | One command finds and fixes what's missing on a developer's machine. | code |
| pinned-tools | Pinned tool versions | 1 | Everyone on the team runs the same versions of the project's tools. | code |
| dependency-updates | Dependency updates | 3 | Packages and tools are updated regularly, with their changes read. | code |
| disaster-recovery | Disaster recovery plan | 2 | You know how to bring the app back on a new server, and how long it takes. | you |
| multi-region | Several regions | 1 | The app runs in more than one region and survives losing one. | you |

## AI-ready development (`ai-dev`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| agent-instructions | Instructions for AI agents | 4 | The repository tells any AI agent how the project is built and the rules it follows (AGENTS.md). | code |
| any-ai-agent | Not tied to one AI company | 3 | Claude Code, Codex, Copilot, Cursor and others read the same instructions and skills. | code |
| ai-dlc-skill | Development lifecycle skill | 4 | A skill takes each task from the requirement through plan, design, code, tests and review. | code |
| review-skill | Code review skill | 3 | A skill reviews each change against the project's own rules. | code |
| tests-skill | Test-writing skill | 3 | A skill writes and runs the right kind of test for each change. | code |
| dependency-skill | Dependency update skill | 2 | A skill updates packages and reports what changed and what broke. | code |
| troubleshoot-skill | Troubleshooting skill | 3 | A skill finds the cause of a problem in Test or Production from logs and data. | code |
| deploy-skill | Deployment skill | 3 | A skill sets up the server, the secrets and the domain, and deploys. | code |
| scaffold-skill | Scaffolding skill | 2 | A skill adds a whole data feature, from the database to its screens and tests. | code |
| run-app-skill | Run-the-app skill | 2 | A skill starts the app and checks a change in a real browser and on devices. | code |
| rebrand-skill | Rebrand skill | 2 | A skill restyles the app from a website, a Figma file or a brand guide. | code |
| port-skill | Port skill | 2 | A skill rebuilds an existing app's features in the project. | code |
| upgrade-skill | Upgrade skill | 2 | A skill brings in new versions of the base the project started from. | code |
| localize-skill | Localization skill | 2 | A skill moves texts into translation files and translates them. | code |
| parallel-tasks | Parallel tasks in worktrees | 2 | Several AI tasks run side by side, each on a branch and folder of its own. | code |
| fix-prompts | Ready prompts to fix problems | 2 | Monitoring and scan findings hand your AI a prompt that fixes them. | you |
| docs-for-ai | Current docs for the AI | 3 | The AI reads up-to-date docs of the libraries the project uses (MCP). | code |
| environments-for-ai | Your environments readable by the AI | 3 | The AI reads the logs, traces, jobs and data of Test and Production, without changing them. | code |
| design-sandbox | Design before building | 3 | Pages are designed on sample data in every device, theme and language before they're built. | code |
| design-comments | Comments on designs | 2 | You pin comments on a design, and the AI reads and answers them. | code |
| boards | Boards in your project | 2 | Diagrams, comparisons and reports the AI makes stay in your project, not in an AI vendor's chat. | code |
| progress-page | Task progress page | 2 | Long AI tasks show their steps and ask their questions on a page you keep. | code |
| secrets-off-chat | Secrets never pass through the chat | 2 | Keys the AI needs are typed into a form that stores them where they go. | code |
| design-checks | Design checks | 2 | Each design is checked for accessibility and colors outside the theme. | code |
| edit-on-page | Edit texts and components on the page | 1 | Change a text or a component's setting on the design, and it's written into the code. | code |
| voice-to-ai | Voice answers to the AI | 1 | Answer the AI's questions by talking. | code |
| share-designs | Designs shared by link | 1 | A colleague or client opens a design from a link, read-only. | code |
| store-screenshots | Store screenshots made for you | 2 | App Store and Google Play screenshots are made from the real pages. | code |
| decisions-in-repo | Decisions kept in the repository | 3 | Product decisions live as files next to the code, for every person and AI to read. | code |

## Integrations & collaboration (`integrations`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| slack-teams | Slack and Teams notifications | 2 | The app posts to your customers' Slack or Microsoft Teams. | code |
| automation-platforms | Zapier, Make and n8n | 2 | Customers connect the app to other tools without code. | code |
| connected-accounts | Connected accounts | 2 | Users link their Google, Microsoft or other accounts so the app acts there for them. | code |
| calendar-sync | Calendar sync | 1 | Events go to and come from Google or Outlook calendars. | code |
| maps | Maps and addresses | 1 | Addresses are completed as users type and shown on a map. | code |
| cloud-drives | Files from cloud drives | 1 | Users pick files from Google Drive, OneDrive or Dropbox. | code |
| crm-sync | CRM sync | 1 | Customers and leads flow to HubSpot, Salesforce or similar. | code |
| accounting-sync | Accounting sync | 1 | Invoices flow to the accounting software. | code |
| e-signatures | E-signatures | 1 | Users sign documents inside the app. | code |
| drawing | Drawing and sketches | 1 | Users draw, sketch and annotate inside the app. | code |
| activity-feed | Activity feed | 2 | Users see what changed recently, and who changed it. | code |
| comments-mentions | Comments and mentions | 1 | Users discuss a record and mention each other. | code |
| user-messaging | Messages between users | 1 | Users chat with each other inside the app. | code |
| co-editing | Real-time co-editing | 1 | Several people edit the same thing at once. | code |
| presence | Who's online | 1 | Users see who else is online or on the same page. | code |
| video-calls | Video calls | 1 | Users meet by video inside the app. | code |

## Architecture (`architecture`)

| Id | Feature | Weight | What it is | Checked |
| --- | --- | --- | --- | --- |
| one-codebase | One codebase for every platform | 4 | Web, mobile and desktop share one codebase, so each feature is built once and tested once, with less effort and fewer AI tokens. | code |
| design-system | One component library | 4 | Every screen is built from one set of components: the app feels like one product, themes from one place, stays accessible, and the AI spends fewer tokens building it. | code |
| use-javascript | JavaScript libraries | 4 | The app uses JavaScript packages and browser APIs directly. | code |
| use-csharp | C# libraries | 3 | The app uses C# packages from NuGet directly. | code |
| use-java | Java libraries | 3 | The Android app calls Java libraries straight from Maven. | code |
| use-kotlin | Kotlin libraries | 3 | The Android app calls Kotlin libraries. | code |
| use-swift | Swift libraries | 3 | The iOS and macOS apps call Swift libraries. | code |
| use-objc | Objective-C libraries | 2 | The iOS and macOS apps call Objective-C libraries. | code |
| use-native | C and C++ libraries | 1 | The app calls native C or C++ libraries where a platform needs one. | code |
| use-python | Python libraries | 3 | The app calls Python libraries. | code |
| use-os-apis | Operating system APIs | 3 | The apps call Windows', Android's and Apple's own APIs directly, with no plugin in between. | code |
