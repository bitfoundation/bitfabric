# Sign-in

## Purpose

How people get an account and into it on every platform the app runs on: a password, a one-time code by email or SMS, an outside identity provider or a passkey, then a second factor when they turned it on. Every way in but a password ends at the same last step, a one-time code the server checks, so two-factor, lockout and sessions (`sessions.md`) behave alike whichever button was pressed. A new way to sign in reaches that step too; it is never a pipeline of its own.

## Requirements

- **Sign-up** takes an email address or a phone number, never both, and a password of at least 8 characters (`Identity:Password`), and offers the outside providers too. A 6-digit code sent there, with a link in the email, confirms the account, signs the user in and takes them back to the page they started from. An account signs in only once its email or phone is confirmed or it has a provider's login (`Identity:SignIn:RequireConfirmedAccount`). Everyone who signs up joins `members` (`users-and-groups.md`) and agrees to the terms (`profile-and-privacy.md`).
<!--#if (captcha == "reCaptcha")-->
  - Google reCAPTCHA guards the sign-up form.
<!--#endif-->
  - Acceptance: a sign-up with both an email and a phone number is refused. The mailed link confirms, signs in and lands on its `return-url`; opened again it is refused without counting as a failed attempt.
- **Whoever owns the address owns the account.** Signing up with an address that has an account answers like any sign-up, and its owner gets an email with links to sign in or reset the password, or a text, at most once an hour. An unconfirmed account keeps a password only while every sign-up brings that same one; another password, or a one-time code, removes it.
  - Acceptance: the owner's own sign-up, sent once or twice, keeps their password once they confirm. When a stranger signed up with their address before or after them, neither password signs in after they confirm.
- **Nobody learns whether an address has an account.** Asking for a reset or a confirmation code answers an unknown address like a known one, asking again too soon is refused for both, and a wrong password or reset code gets the same answer for both.
- **Password sign-in**, on an Email and a Phone tab. Signing in to an unconfirmed account sends a new confirmation code and asks for it in place. Five failed passwords or codes in a row lock the account for five minutes, and the refusal says how long is left (ASP.NET Core Identity's defaults, `Identity:Lockout`).
- **One-time codes**: Send Magic link and OTP (email) or Send OTP (phone) sends a 6-digit code to the confirmed email, with a link that signs in on a click, and to the confirmed phone. A code works once, for 2 minutes (`Identity:OtpTokenLifetime`); a new one is sent once the last is used or expired, and a refusal says how long to wait. A text ends with `@<host> #<code>`, so browsers and the Android app fill the code in. A code asked for an unknown address creates the account and sends a confirmation code, which confirms it and signs in.
<!--#if (signalR == true || notification == true)-->
  - The code also reaches the user's other trusted devices (`sessions.md`) as a notification.
<!--#endif-->
  - Acceptance: a used code is refused, counts as no failed attempt and opens no session. A phone number typed with spaces, dots or brackets gets its text.
- **Outside providers**: Google, Microsoft Entra ID (`AzureAD`), Apple, Facebook, GitHub, X (`Twitter`) and Keycloak, each offered once its settings under `Authentication` in the server's `appsettings.json` are filled in. The app finds the account linked to that login, else the one with the same email or phone, else creates one in `members`, and marks the email or phone the provider gives as confirmed. A Keycloak user joins no group here: their Keycloak groups and attributes become their groups and features, read again whenever a token is issued, so a user disabled in Keycloak loses the app at a later refresh.
<!--#if (aspire == true)-->
  - In development, a Keycloak with demo accounts starts with the app.
<!--#endif-->
  - Acceptance: the sign-in page offers no provider that can't sign in, the app's own OAuth server included (`connected-apps.md`). A failed sign-in says why on the sign-in panel or sign-up page that started it, and a crafted link carrying its own error text shows only the generic one.
- **Passkeys** (Face ID, fingerprint, Windows Hello): the Passwordless tab of the Account section turns one on for this device, after elevated access (`sessions.md`). It is the device's own authenticator, asking for the face, finger or PIN every time. Once the device has one, the sign-in page shows a fingerprint button. Turning it off takes the passkey itself, and only its owner can remove it.
  - Acceptance: the user turns it on, signs in with it, and starts an email change without a code; after a password sign-in the passkey confirms that change instead of a code. Once they remove it the sign-in page stops offering it, and another account naming its id can't remove it. `/pages/settings?sw-section=account&sw-passkey=on` shows it on.
- **Two-factor authentication** with an authenticator app, in the Tfa section of Settings. Its key and QR code show only after elevated access; a code from the app turns it on and gives 10 recovery codes, shown once. Turning it off, resetting the key (which turns it off until the app is set up again) and new recovery codes take elevated access too; turning it on or off and resetting the key sign every device out at its next refresh. With it on, every way in asks for a code from the app, an unused recovery code, or a code sent on request to the email or phone, never through the channel the first step used.
<!--#if (signalR == true || notification == true)-->
  - The code sent on request also reaches the user's trusted devices (`sessions.md`).
<!--#endif-->
  - Acceptance: with two-factor on, neither the password, a one-time code, a mailed second-factor code used twice nor a password reset signs in without the second factor, and a recovery code works once. `/pages/settings?sw-section=tfa` shows the setup with its key, `&sw-confirm=ask` hides the key behind Show QR code and key, and `&sw-two-factor=on` shows the Recovery, Authenticator and Disable tabs.
  - A page that needs a two-factor session, like an OAuth consent (`connected-apps.md`), sends the user here with `return-url`; once it is on, signing in again takes them back.
- **Forgot password** sends a 6-digit code for 2 minutes (`Identity:ResetPasswordTokenLifetime`) to the confirmed email with a link and the confirmed phone, and the Reset password page sets the new one. With two-factor on, the reset also takes a code from the app or a recovery code. An unconfirmed account gets a confirmation code instead. It is how an account made with a code sets its first password.
<!--#if (signalR == true || notification == true)-->
  - The code also reaches the user's trusted devices.
<!--#endif-->
  - Acceptance: a reset asked for from another site's origin is refused and mails nothing.
- **The sign-in page and the sign-in dialog.** The page (`SignInPanelType.Full`) has the password, the code, the providers, Forgot password and Sign up. The dialog (`SignInModalService`) signs in without leaving the page: it leads with a one-time code, switches to a password, and creates the account for a new address. The header's menu (Sign in (Popup), Add account) and the not-authorized page open it.
<!--#if (module == "Sales")-->
  - So does Buy on a product page. Acceptance: a shopper signs in from a product page by the mailed link or by the code in Buy's dialog, is back on it, and the purchase goes through.
<!--#endif-->
<!--#if (signalR == true)-->
  - So does the AI chat when it needs the user signed in (`ai-chat.md`).
<!--#endif-->
  - Every way in returns to the page it started from (`return-url`) when that is one of the app's own addresses, and to the home page otherwise. Acceptance: a `return-url` of `//host`, `/\host`, another site or `javascript:` lands on the home page.
- **Several accounts on one device**, from the header's menu: adding one keeps the others signed in, each on its own session; switching changes every tab; signing out ends only the active account, the next one taking its place, and Sign out of all ends every one. An account can be locked behind an 8-character PIN, set after elevated access, which never leaves the device; 10 wrong PINs in a row remove that account from the device, and signing in to it again removes the PIN. A link the app sends for one of the device's accounts (`?account=<user id>`) switches to it.
  - Acceptance: a wrong password typed while signed in keeps the session; signing in again replaces that account's session instead of adding one; a sign-out never makes a locked account active.
- **Unconfirmed accounts** that have no provider login and never signed in are deleted by a daily job once `Identity:UnconfirmedUsersRetention` (2 days) has passed.
- **Emails and texts.** The app sends the confirmation, sign-in, two-factor, reset and step-up codes and the account-exists notice by email and SMS, each code valid for 2 minutes (`Identity:*TokenLifetime`) and the step-up code for 5 (`sessions.md`). Every email carries the app's logo and name, in the reader's language and direction. Links point only at `WebAppUrl` or a host `TrustedOrigins` lists; a request naming any other origin gets a 400 and nothing is sent, since the `Host` header is the client's to write. The anonymous sign-in endpoints take 30 requests a minute from one address.
  - Acceptance: every email renders in English and in Persian, right to left, with its code and link.

## Decisions

- **Every way in but a password ends in the one-time-code sign-in.** A provider or a passkey only gets the user to a code the server makes and signs in with, so two-factor is asked whichever way they came, sessions, lockout and claims behave the same, and there is one pipeline to reason about instead of one per provider.
- **One identifier at sign-up.** An unconfirmed second identifier would let its owner take over the account once the first is confirmed; the second one is added later in Settings. Sign-up has no user name tab, since most apps want an email or phone.
- **A sign-up leaves no password for the owner to confirm**, so a stranger who signs up with someone's address can't sign in once its owner signs up too or asks for a code.
- **A stranger's sign-up that the owner only confirms from the email keeps the stranger's password, by choice.** It takes an owner who clicks, within the link's 2 minutes, an email from an app they never signed up to, then uses the account it signs them into: unlikely, and otherwise the stranger holds an empty account. A password sign-in isn't elevated either (`sessions.md`), so the stranger can't revoke the owner's sessions, change the email or phone, add a passkey, turn on two-factor or delete the account: the step-up code goes to the owner. Clearing the password on confirmation would close it, but would also take the password from everyone who signs up and confirms by the email's link.
- **The account-exists notice goes once an hour**, so trying again doesn't turn sign-up into a way to flood someone's inbox. Codes are resent only once the last expired for the same reason.
- **The second step never goes through the first step's channel**: a two-step sign-in takes two different methods.
- **A reset with two-factor on takes the app's code or a recovery code.** A code by email or SMS alone would hand the account to whoever controls that inbox or number.
- **A provider's email joins the account that has it**, so "Sign in with Google" reaches an account made with a password. It is safe for the shipped providers, which hand out only addresses their owner proved. A provider whose users pick their own unverified address (a self-registering Keycloak realm, Entra with personal accounts, any OpenID Connect provider added later) must check `email_verified` or ask the user to link the account first, or anyone could take an account by claiming its address.
- **Keycloak is trusted with groups and features**: whoever administers the realm can make someone a global admin, the price of federating identity. The claims the server owns per session (privileged, elevated, the device cap, the tenant) are never taken from it.
- **Adding a passkey takes elevated access.** A passkey survives a password change and revoking every session, so an access token stolen for a few minutes must not be able to add one.
- **The sign-in dialog creates accounts too**, so signing in by email or phone is as quick as an outside provider, which signs new and returning users in alike, without leaving the page.

## Open questions

- The Android, iOS, macOS and Windows apps make their passkeys on `localhost`, so any local page whose prompt the user approves can use them. Binding them to the app's own domain is not built.
- On Android, turning a passkey on for a second account on the phone replaces the first account's there, while its row stays on the server; `PasswordlessTab` has a commented-out place to warn first.
