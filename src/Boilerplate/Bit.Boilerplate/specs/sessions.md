# Sessions

## Purpose

Where a user is signed in, and how much each of those places may do. Every sign-in (`sign-in.md`) is a session on one device, which the user sees and ends in the Sessions section of Settings. Privileged sessions cap how many devices reach the app's high-value pages at once, and elevated access asks the user to prove it's them again right before an action that decides who can get back into an account. A new high-value page takes `PRIVILEGED_ACCESS` and a new dangerous action takes `ELEVATED_ACCESS` (`AuthPolicies`); neither gets a mechanism of its own.

## Requirements

- **Every sign-in is a session**, kept with its device and platform, IP, app version, language, how it signed in, and when it started and was last used. The access token lives 5 minutes (`Identity:BearerTokenExpiration`) and is refreshed in the background, and a device stays signed in while it is used within `Identity:RefreshTokenExpiration` (14 days). The app learns the server's time from each new token, so a device whose clock is wrong signs in and renews like any other. With Remember me unchecked at sign-in, the tokens last only until the tab or the app closes, so nothing stays on a shared computer.
<!--#if (cloudflare == true)-->
  - It also keeps the city and country Cloudflare reports for it.
<!--#endif-->
  - Acceptance: a refresh replaces the refresh token and records when the session was last used, and Remember me holds after it. A replaced refresh token used again is refused and ends the session, unless it is the one just replaced, retried within seconds after its answer was lost. Signing out ends the session on the server. A refresh token can't call the api, and an access token can't refresh.
- **The Sessions section of Settings** shows the current session, then the others by last use: where it is, when it was last seen (Online within 5 minutes, Recently within 15), the device, and, when their devices are capped, whether it is privileged. Apps signed in over OAuth are listed apart (`connected-apps.md`). Each button names the device or app it ends. Revoking one asks first and takes elevated access, and one that has ended already counts as revoked; the current one ends by signing out instead. A revoked device is out at its next refresh, within 5 minutes, and says "This session is no longer valid. Please sign in again."
<!--#if (signalR == true || notification == true)-->
  - Each session also shows whether its device lets the app notify it.
<!--#endif-->
<!--#if (signalR == true)-->
  - A revoked device that is online signs out at once, in every open tab and window, saying the same, and its realtime connection is dropped.
<!--#endif-->
  - **Sign out of all other devices**, above the other sessions, asks first and ends them all at once. It takes elevated access too, and keeps this device and the authorized apps.
  - Acceptance: `/pages/settings?sw-section=sessions` shows the list, and `&sw-confirm=ask` the prompt that revoking opens after its question.
- **When the active account's session ends and another account of the device takes its place** (`sign-in.md`), the app says so and names both, after the server's reason when that is another one, such as a disabled account.
  - Acceptance: with two accounts on a device, the active one's session is ended elsewhere: the app opens as the other one and says "Your session as ... ended. You're now using the app as ...".
- **A new password, a reset, turning two-factor on or off, a new authenticator key or a new email or phone number signs out every device.** Every other session ends at once, as if it were revoked; this one ends at its next refresh, and so do the connected apps' (`connected-apps.md`).
- **Disabling a user ends every session of theirs** (`users-and-groups.md`), their connected apps' included. Their devices say that the account is disabled as they sign out.
<!--#if (multitenant == true)-->
  - Disabled in one tenant, the user loses only the sessions signed into it (`tenants.md`).
<!--#endif-->
- **Privileged sessions.** A user's first sessions up to their cap are privileged; any more stay signed in without the pages and actions behind `PRIVILEGED_ACCESS`:
  - The Management pages: Users, User groups, App settings, Activity log, Background jobs and Applications.
<!--#if (module == "Admin")-->
  - The dashboard, categories and products.
<!--#endif-->
<!--#if (sample == true || offlineDb == true)-->
  - The todo list.
<!--#endif-->
<!--#if (signalR == true)-->
  - The AI chat's system prompts and support requests.
<!--#endif-->
<!--#if (multitenant == true)-->
  - Managing every tenant.
<!--#endif-->
  - The cap is the highest Max privileged sessions among the user's groups (`users-and-groups.md`), else `Identity:MaxPrivilegedSessionsCount` (3); `-1` is no limit, which global admins have. It counts the devices of the whole account. A session that got privileged keeps it until it ends. One past the cap earns it at its next refresh once a privileged one has ended, and a page that refuses it refreshes first. The Sessions section says how many of the allowed devices are in use. Settings is never behind it.
  - Acceptance: at a cap of 3, three devices are privileged and a fourth isn't, and its privileged page shows `/pages/not-authorized?sw-case=privilege`; once one of the three signs out, on its own or from that page, the fourth gets it and the page opens.
<!--#if (multitenant == true)-->
  - The cap is the app's, not a tenant's: the devices count together whatever tenant each is in, a tenant's admin has the same cap as anyone else, and only a global admin sets another number, for a user, for a tenant's user group or for everyone (`users-and-groups.md`). Acceptance: a user at their cap who creates their own tenant is capped there too.
  - Switching tenant clears it, and it is earned again under that tenant's groups (`tenants.md`). Acceptance: a user whose group in one tenant has no cap is still capped in another.
<!--#endif-->
- **Elevated access**, the step-up: before an action that decides who can get back into the account, and before a Management page opens, the app asks the user to prove it's them, unless they did in the last 30 minutes (`Identity:ElevatedAccessExpiration`). It guards revoking a session, changing the user name, email or phone, adding a passkey, any change to two-factor, deleting the account, exporting personal data, setting a device PIN, admins' actions like those in `users-and-groups.md`, and `/dev-mcp`: reading it with the app's own session, and approving another app for it (`connected-apps.md`). The prompt offers a passkey this device has, a code from the authenticator app when two-factor is on, or a 6-digit code sent to every confirmed email and phone, and says where it went; a code lasts 5 minutes, and a new one is sent once it is used or expired. A sign-in with a one-time code, a provider, a passkey or two-factor starts elevated; a password sign-in doesn't.
<!--#if (signalR == true || notification == true)-->
  - The code also goes to the user's other trusted sessions that allow notifications and can be reached, and only then does the prompt name other devices.
<!--#endif-->
<!--#if (multitenant == true)-->
  - Leaving a tenant takes it too (`tenants.md`).
<!--#endif-->
  - Acceptance: after a password sign-in, changing the email, any change to two-factor, adding a passkey and deleting the account are refused until the user steps up, while the two-factor settings still load without the authenticator key. A code from the authenticator app doesn't step up while two-factor is off, and a passkey that matches none of the account's fails the refresh.
  - **The Management pages take it to open and to read**: their endpoints refuse a read without it as they refuse a change. Acceptance: signed in with a password alone, a global admin's every read behind a Management page answers 403, and all of them answer after the step-up.
  - A Management page left open past the 30 minutes stays as it is, what was typed included, and its next read or change asks first. Several at once ask once, and closing the prompt closes nothing else. What a page reads by itself, as Background jobs does every few seconds, stops until then and never asks.
- **The not-authorized page gives what the page asks for right there**, one step at a time (`/pages/not-authorized`), and the page the user asked for opens at the same address once nothing is missing:
<!--#if (multitenant == true)-->
  - A tenant: it lists the user's tenants and invitations to enter (`tenants.md`).
<!--#endif-->
  - A privileged session: it lists the devices that hold the places and says how many have to be signed out.
  - Elevated access: the prompt's own ways to confirm it's them, on the page. A code is sent only when they ask for one.
  - Someone without the page's feature is told so and asked for nothing. Below a line are the other things to do: Home, all their sessions, signing in as someone else.
  - Acceptance: a global admin opens Users from the menu after a password sign-in, asks for the code and types it, and Users opens. A wrong code keeps them there and says so.
- **The menu hides a page only from someone without its feature**, never for what their session lacks.
<!--#if (signalR == true || notification == true)-->
- **Trusted sessions**: a session opened with two-factor, a provider or a passkey is trusted; one opened with a password or a one-time code alone, or with an OAuth grant, isn't. The sign-in, step-up, second-factor and reset codes are pushed only to trusted sessions.
  - Acceptance: a session opened with a password alone isn't trusted, and one that passed the second factor is.
<!--#endif-->
<!--#if (signalR == true)-->
  - Acceptance: online and allowed to notify, a trusted phone gets the code a laptop asks for, and the answer says so; the session kept from before two-factor, opened with a mailed code, never gets it; muted or offline, the phone isn't named.
<!--#endif-->
- **Two-factor sessions** (`TFA_ENABLED`) are the ones that signed in with the second factor, and stay so across refreshes; turning two-factor on doesn't make the current session one. Paired with a feature, it keeps a long-held capability, like an OAuth grant to `/dev-mcp`, from users without two-factor (`connected-apps.md`); giving that grant takes elevated access too.
- **Pages render on the server for the signed-in user** from a cookie that script on the page can't read. Signing out, locking the account with a PIN (`sign-in.md`) and ending the session from another device remove it, so the next person at the computer gets no pages rendered for the previous one. The cookie serves the pages alone: the app's real-time connection is signed in only by the token the app sends with it.
- **Sessions not used** within `Identity:RefreshTokenExpiration` are deleted by a daily job; an app's OAuth grant follows `OAuth:RefreshTokenExpiration` instead (`connected-apps.md`).

## Decisions

- **A session row beside stateless tokens.** A request is authorized from its token alone, with no database read, and the row is what makes revoking a device possible: deleted, its device can no longer refresh.
- **The cap limits full access, not signing in**, and a new session never takes an older one's slot. Settings stays outside it, or a user over the cap could never reach the screen that frees a slot.
<!--#if (multitenant == true)-->
- **Switching tenant clears privilege.** The cap lives on a group and groups belong to a tenant, so a session that kept privilege earned under one tenant's cap would carry it into every tenant, and a higher cap in one tenant would lift it everywhere, once per device.
<!--#endif-->
- **Elevation is a deadline, not a flag.** The token holds when it ends, so carrying it across a refresh, a tenant switch included, can't extend it.
- **A one-time code proves what the step-up asks for; a password doesn't.** So a code sign-in, whether mailed, texted, pushed or made after a provider or a passkey, starts elevated, and a password sign-in doesn't.
<!--#if (signalR == true || notification == true)-->
- **Codes go only to trusted sessions.** Anyone may ask for a reset code and it resets the password outright, so a session opened with a leaked password must not pull one in: sign in with it, allow notifications, ask for a reset, and the account is taken. It doesn't defend a signed-in device somebody else is sitting at.
<!--#endif-->
- **Elevated access for an action or a Management page, a two-factor session for what stays open.** Elevation expires in minutes; a capability held for long would outlive it. So `/dev-mcp` takes elevated access of the app's own session and of whoever approves another app for it, where a person is there to ask, and never of the approved app's token, which works on its own.
- **What the Management pages show is as sensitive as what they change** (2026-12-25, the founder's call, bitfoundation/bitfabric#1147): people's emails, phones and IPs, what the app sends them, and the settings and instructions their admins wrote. A session somebody left open shouldn't show them.
- **The code that needs elevated access asks for it, not the HTTP client** (2026-12-25, the founder's call). Asking from `AuthDelegatingHandler` and sending the request again would count the time a user takes to find a code against the request's timeout, and let a background request open the prompt.
- **A reused refresh token ends the session**, as only a stolen copy is used twice. The seconds of grace cover a device whose answer was lost and which retries with the token it still holds.
- **Old sessions go after the refresh token's lifetime**, when they could no longer produce a working token anyway. Nothing else removes one but the user, so every device simply closed would keep its IP, place and device name forever.
- **The server names a session's device from the request**, as it does for the activity log's rows (`audit-log.md`), rather than taking a name the client sends, so both read alike: "Chrome on Windows", or "App on" and the device an app describes, such as "App on Google Android 16" (2026-12-16, the founder's review).

## Open questions
