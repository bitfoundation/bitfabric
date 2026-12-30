//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Identity;

/// <summary>
/// How the project signs users in and decides what they may do, stop by stop, read from the code each stop points at, in
/// the template's conditions of what each part describes.
/// </summary>
public static class IdentityTourFacts
{
    public static readonly GuideStop WaysIn = new("ways-in", "Two ways in", BitIconName.Signin, "Every sign-in ends at one of two doors",
        "A password or a one-time code. Every other button ends at the code, so 2FA and sessions work the same whatever the user pressed.",
        [
            new GuideText("A user signs in with an identifier, an email, a phone number or a username, and then either their password or a 6-digit one-time code (an OTP). The code is sent:"),
            new GuideList(
                "By email, with a link that signs in on a click: what users call a magic link. It carries a long token instead of the six digits.",
                "By SMS. Its last line is `@<host> #<code>`: browsers read it through the WebOTP API (`BitOtpInput` asks for it) and the Android app through Google's SMS User Consent API (`AndroidAppWebOtpService`), so the code fills itself in once the user allows it.",
                //#if (signalR == true)
                "As a SignalR message, to the user's other signed-in devices that allow notifications.",
                //#endif
                //#if (notification == true)
                "As a push notification, to those devices.",
                //#endif
                "Only to an email or a phone number already confirmed."),
            new GuideVisual(IdentityVisuals.Doors),
            new GuideText("Google, GitHub and the other providers, and a passkey, all finish the same way: the server makes a code and signs in with it behind the scenes. That's on purpose. Everything meets at one last step, so 2FA is asked for whichever way the user came in, sessions and claims behave the same everywhere, and there's one pipeline to reason about instead of one per provider."),
            new GuideCode(IdentityFacts.PasskeyEnd),
            new GuideList(
                "After that first step, two-factor authentication follows when the user turned it on in Settings.",
                "Sign-in offers email and phone. Sign-up's username tab is there but commented out in `SignUpPage.razor`, since most apps want email or phone; bring it back if yours needs usernames.",
                $"Passkeys and passwordless sign-in have a board of their own: `{IdentityFacts.WebAuthnBoard}`."),
            new GuideCallout(false, "Try it", "Sign in with a password, then with a magic link. Turn on 2FA in Settings with an authenticator app, sign in again, and try a recovery code. A [15-minute video](https://youtu.be/-3viBEtJHLo) walks through the whole topic.")
        ],
        new("ways-in", "You add a \"Sign in with LinkedIn\" button. Will users who turned on 2FA be asked for their second factor?",
        [
            new("yes", "Yes: it ends in the same one-time code sign-in, which asks for 2FA", true, "Every path meets at the same last step; that's why 2FA can't be skipped."),
            new("no", "No: the provider already authenticated them", false, "The provider's word only gets them to the code sign-in; 2FA is asked there."),
            new("add", "Only if you add a 2FA check to the new provider's callback", false, "There's nothing to add: the callback makes a code and signs in through the one pipeline.")
        ]));

    public static readonly GuideStop Tokens = new("tokens", "Tokens", BitIconName.Encryption, "The app mints its own JWTs",
        "A 5-minute access token on every call, and a 14-day refresh token that buys a new pair.",
        [
            new GuideText("Authentication is stateless: the client sends `Authorization: Bearer <access token>` on every call. The token carries the user's roles and features, so authorizing a request needs no trip to the database. The server also reads it from the `access_token` cookie, for a browser's own requests."),
            new GuideVisual(IdentityVisuals.Tokens),
            new GuideText("ASP.NET Core Identity's own bearer tokens are opaque, so the project swaps in `AppJwtSecureDataFormat`, which writes and checks ordinary JWTs. That's what lets the client read claims out of the token, and lets you hand the token to another service."),
            new GuideCode(IdentityFacts.BearerConfigurator),
            new GuideList(
                $"Signed with RS256, by the private key of the app's certificate, which `AppCertificateService` loads. There's no signing secret in the settings. Make your own certificate before production (`{IdentityFacts.CertificateDocFile}`): outside Development the app refuses to start on the development certificate the project ships.",
                "Every use of a refresh token replaces it. A refresh token used a second time means it was copied, so `Refresh` deletes the session; a retry within seconds of a lost answer is let through."),
            new GuideText("The two tokens aren't interchangeable. The refresh token is issued for an audience of its own and each validator accepts only its own; otherwise they'd differ only in lifetime, and a stolen refresh token would work as an api credential for two weeks."),
            new GuideCode(IdentityFacts.Audiences),
            new GuideCallout(false, "No Issuer setting, on purpose", "A token's issuer is the address the request that minted it came to. That's why one deployment works on localhost, through a dev tunnel and on its own domain at once, with nothing to set. OAuth clients, other apps acting for the user (OAuth for other apps), rely on it, and it's the one rule they can trip over: a client finds the issuer at one address, so authorize, consent and token have to stay on that address.")
        ],
        new("tokens", "Access and refresh tokens share the key, the issuer and the claims. What stops a refresh token from authorizing an api call?",
        [
            new("audience", "Its audience, Boilerplate:RefreshToken, which the access token validator refuses", true, "Each validator accepts its own audience only."),
            new("lifetime", "Its longer lifetime", false, "The lifetime is what would make it dangerous, not what stops it."),
            new("database", "The api looks it up in the database", false, "Checking a token is stateless; only Refresh reads the session row.")
        ]));

    public static readonly GuideStop Sessions = new("sessions", "Sessions", BitIconName.LaptopSelected, "A session row per signed-in device",
        "JWTs are stateless, but each sign-in also writes a UserSession row, which is what makes revoking a device possible.",
        [
            new GuideText("Each sign-in writes a `UserSession` row: the device and platform, the IP, the app version and the culture, how it signed in, and when it started and was last renewed. Its id travels in both tokens as the `s-id` claim. Delete the row and that device can no longer refresh, so it's out within the access token's 5 minutes. Users see and revoke their own sessions on the Settings page."),
            new GuideList(
                //#if (cloudflare == true)
                "An approximate location, from Cloudflare's country and city headers.",
                //#endif
                //#if (signalR == true)
                "The SignalR connection of the tab that connected last on that session, so a message can reach that device.",
                //#endif
                //#if (notification == true)
                "Its push notification subscription.",
                //#endif
                "Its `Trusted` flag, which decides whether a secret may be pushed to it (Trusted sessions)."),
            //#if (signalR == true)
            new GuideText("The SignalR hub checks the same row (`UserSessionHubFilter`). A revoked session, or one whose password or 2FA settings changed since, can't connect, and its next hub call drops the connection. Revoking a session also tells that device, which signs out."),
            //#endif
            new GuideText("Privileged sessions cap how many devices get full access at once. The first sessions up to the cap are privileged; the ones after it stay signed in, but lose the pages guarded by `PRIVILEGED_ACCESS`. A session that got privileged stays privileged."),
            new GuideVisual(IdentityVisuals.Privileged),
            new GuideList(
                "The cap is `Identity:MaxPrivilegedSessionsCount`, 3 by default. An `mx-p-s` claim (the cap's claim) on the user or one of their roles overrides it, the highest winning, and `-1` means unlimited.",
                $"The project guards these pages with it: {IdentityFacts.PrivilegedPages}.",
                //#if (multitenant == true)
                "Switching tenant clears the flag, so the session earns it again under the new tenant's claims.",
                //#endif
                "The Settings page isn't guarded by it, on purpose: otherwise a user over the cap could never reach the screen that revokes a session and frees a slot."),
            new GuideCallout(false, "Try it", "Sign in from several browsers, list the sessions in Settings, revoke one and watch that device drop out. Sign in from a fourth and watch it lose the privileged pages while staying signed in.")
        ],
        new("sessions", "A user is signed in on 3 devices and signs in on a 4th. What does the 4th get?",
        [
            new("unprivileged", "It's signed in, but the privileged pages refuse it until a privileged session is revoked", true, "Sessions past the cap stay signed in without PRIVILEGED_ACCESS; Settings stays open to free a slot."),
            new("oldest", "It takes the oldest device's privileged slot", false, "A privileged session stays privileged; a new one never takes its slot."),
            new("refused", "The sign-in is refused", false, "The cap limits full access, not sign-in.")
        ]));

    public static readonly GuideStop Accounts = new("accounts", "Several accounts", BitIconName.People, "Several accounts on one device",
        "People stay signed in to several accounts and switch between them, as in Gmail, and can lock one behind a PIN.",
        [
            new GuideText("Each account keeps its own session and tokens on the device (`AuthManager`), so revocation, the privileged cap, 2FA and elevated access work per account as before. The user switches from the account menu."),
            new GuideList(
                "Switching rebuilds the app (the `SOFT_RESTART` message), so nothing the previous account loaded stays on the screen; on the web, every tab follows the active account.",
                "Only the active account signs out, and another account on the device takes its place. The sign-out dialog can also sign out every account at once.",
                //#if (notification == true)
                "Push notifications reach every account on the device.",
                //#endif
                //#if (signalR == true)
                "Realtime messages reach the active account only.",
                //#endif
                "The account menu can also lock the active account, which leaves no account active."),
            new GuideText("The first lock on a device asks for an 8-character PIN, twice, then for elevated access, the user proving it's them again (Elevated access). The locked session stays on the device encrypted with a key only that PIN opens (`AccountPinCipher`)."),
            new GuideList(
                "Switching back asks for the PIN, and 10 wrong PINs in a row remove that session from the device.",
                "A sign-out never makes a locked account the active one on its own.",
                "The PIN never leaves the device. Signing in to that account again always works and removes the PIN; the next lock sets a new one.")
        ],
        new("accounts", "Work is locked behind a PIN, and the user signs out of Personal, the active account. What's active now?",
        [
            new("other", "Another unlocked account on the device, or none", true, "A sign-out never makes a locked account active on its own."),
            new("work", "Work, after it asks for the PIN", false, "Switching to it asks for the PIN, but a sign-out never switches to it."),
            new("unlocked", "Work, unlocked", false, "Only its PIN, or signing in to it again, opens it.")
        ]));

    public static readonly GuideStop Settings = new("settings", "Settings", BitIconName.SettingsSecure, "Every identity setting in one section",
        "Lifetimes, the privileged cap and password rules live under Identity in the server's appsettings.json.",
        [
            new GuideCode(IdentityFacts.IdentitySection),
            new GuideTable(["Setting", "What it decides"],
            [
                ["`Audience`", "The name written into every token this app mints, and required on every token it accepts"],
                ["`BearerTokenExpiration`", "The access token's lifetime, as `D.HH:mm:ss`"],
                ["`RefreshTokenExpiration`", "The refresh token's lifetime"],
                ["`ElevatedAccessExpiration`", "How long the user's proof that it's them lasts (Elevated access)"],
                ["`UnconfirmedUsersRetention`", "How long an unconfirmed account that never signed in is kept before it's deleted"],
                ["`…TokenLifetime`", "How long each one-time code stays valid: email, phone number, reset password, 2FA and sign-in (OTP)"],
                ["`MaxPrivilegedSessionsCount`", "The default privileged-session cap per user"],
                ["`Password`", "ASP.NET Core Identity's complexity rules; the project asks only for 8 characters"],
                ["`SignIn:RequireConfirmedAccount`", "Whether a confirmed email or phone number is needed to sign in"]
            ]),
            new GuideText("The section binds onto ASP.NET Core Identity's own options, which bring their protections along, and the project doesn't weaken them:"),
            new GuideList(
                "Passwords hashed with PBKDF2 and HMAC-SHA512.",
                "Security stamps: changing a password or the 2FA settings invalidates every token issued before.",
                "Concurrency stamps on the user, which reach the client as `UserDto.Version`.",
                "Lockout with Identity's defaults, as nothing sets them: 5 failed attempts lock the password and the typed codes for 5 minutes, while a passkey, the outside providers and the mailed link go on working. `Identity:Lockout` changes the numbers."
                //#if (captcha == "reCaptcha")
                , "reCAPTCHA guards sign-up."
                //#endif
                ),
            new GuideCallout(false, "Try it", "Get a password wrong five times in a row and watch the lockout kick in.")
        ],
        new("settings", "Users say the SMS code has expired by the time it arrives. What do you change?",
        [
            new("lifetime", "OtpTokenLifetime and PhoneNumberTokenLifetime under Identity", true, "Each kind of one-time code has its own lifetime, 2 minutes by default.", IsCode: true),
            new("bearer", "BearerTokenExpiration", false, "That's the access token's lifetime, not a code's.", IsCode: true),
            new("refresh", "RefreshTokenExpiration", false, "That's how long a device stays signed in.", IsCode: true)
        ]));

    public static readonly GuideStop Roles = new("roles", "Roles and features", BitIconName.SecurityGroup, "Roles group people, features are what they may do",
        "Both ride in the access token, so checking them costs nothing; a change shows at the next refresh.",
        [
            new GuideText($"Roles are coarse groups, and a user can hold several: {IdentityFacts.Roles}. Features are fine-grained permissions, kept as `features` claims on a user or a role, and a user gets those of every role they hold. Both are read again each time a token is issued, at sign-in and at every refresh, and written into it. So a check costs nothing per request, and a change shows within the access token's 5 minutes, at the next refresh."),
            new GuideText("`AppFeatures` declares the app's features in groups: `Management`, `System`, `AdminPanel` and `Todo`. The app makes one policy per feature by itself, so declaring a feature is all it takes to `[Authorize]` on it. Their values are short, like `\"1.1\"`, because every one rides in every JWT; each must be unique, or the app refuses to start."),
            new GuideCode(IdentityFacts.Features),
            new GuideText("Grant a feature to a role, or to one user, on the roles and users pages. Apply it like any other policy, and stack them: every attribute has to pass."),
            new GuideCode(IdentityFacts.UsersPage),
            new GuideCallout(false, "Try it", "Give a user different roles and features, and see which pages appear and which answer 403.")
        ],
        new("roles", "You granted a role a new feature, but a signed-in user of that role still gets 403. Why?",
        [
            new("refresh", "Their access token predates the change; the next refresh, within 5 minutes, carries it", true, "Features are written into each token as it's issued."),
            new("register", "The feature's policy has to be registered first", false, "One policy per feature is made by itself."),
            new("restart", "The server has to restart to read the role's claims", false, "They're read again at every refresh.")
        ]));

    public static readonly GuideStop Claims = new("claims", "Server's claims", BitIconName.Tag, "Claims only the server writes",
        "Some claims are worked out for each session; storing one, or taking it from a provider, would be believed.",
        [
            new GuideText("`AppClaimTypes` lists the claims the server computes itself:"),
            new GuideCode(IdentityFacts.ClaimTypes),
            new GuideList(
                //#if (multitenant == true)
                "With multi-tenancy, `t-id` carries the current tenant.",
                //#endif
                "The session id, the privileged flag, the elevation deadline and the tenant are per-session state, worked out at each sign-in. Never store them in `UserClaims` or `RoleClaims`, and never accept them from an external provider: a stored copy would be ignored, or worse, believed."),
            new GuideText("The privileged cap is the exception, on purpose: it's a quota, which the User groups and Users pages store as a role or user claim, read back when the token is built. The admin groups store none: each holds every quota at its highest by its name, so the cap of `g-admin`"
                //#if (multitenant == true)
                + " and of every tenant's `t-admin`"
                //#endif
                + " is `-1`, unlimited."),
            new GuideText($"Admins' features aren't stored at all: they're added while the token is read. {IdentityFacts.ImpliedFeatures} So what an admin can do changes in code, not with a data migration."),
            new GuideText("Everyone who signs up, or arrives from a provider other than Keycloak, gets the `members` role, which holds the non-admin features as stored role claims.")
        ],
        new("claims", "Users of your Support role should keep full access on any number of devices. What do you do?",
        [
            new("cap", "Give the role an mx-p-s claim of -1 on the roles page", true, "The cap is a role's default, stored as a role claim."),
            new("flag", "Store p-s = true in their user claims", false, "The privileged flag is per-session state, worked out at each sign-in; never store it."),
            new("setting", "Set MaxPrivilegedSessionsCount to -1", false, "That lifts the cap for every user, not only Support.")
        ]));

    public static readonly GuideStop Policies = new("policies", "Policies", BitIconName.Shield, "Policies for how the session was opened",
        "Beyond features, a few policies say how many devices, how recently, and with how many factors.",
        [
            new GuideText("`AuthPolicies` declares them, and `ISharedServiceCollectionExtensions` registers them, next to the policy it makes for each feature:"),
            new GuideCode(IdentityFacts.Policies),
            new GuideList(
                $"`PRIVILEGED_ACCESS`: this session is within the user's privileged-session cap. For pages of high value: {IdentityFacts.PrivilegedPages}.",
                "`ELEVATED_ACCESS`: the user proved it's them lately. For the Management pages, their reads included, and for dangerous actions: deleting the account or a user, managing roles, revoking a session, changing the user name, email or phone, exporting personal data, adding a passkey.",
                "`TFA_ENABLED`: this session completed a two-factor sign-in, which its `amr=mfa` claim says, and it never expires. Combined with a feature, it keeps a long-lived capability, like `/dev-mcp`, away from users without 2FA.",
                //#if (multitenant == true)
                "`TENANT_SELECTED`: the token carries a tenant claim. For every endpoint that reads or writes a tenant's data.",
                //#endif
                "Policies named together on one page or endpoint must all pass."),
            new GuideText("`ELEVATED_ACCESS` is time-boxed: the `e-s` claim holds the moment elevation ends, `Identity:ElevatedAccessExpiration` (30 minutes) after it began, and the policy compares it with now. Since it's a deadline, carrying it across a refresh can't extend it, so it is carried, a tenant switch included. A 2FA sign-in starts elevated.")
        ],
        new("policies", "An endpoint hands out a long-lived API key, and only users with 2FA should ever get one. Which policy goes with its feature?",
        [
            new("tfa", "TFA_ENABLED", true, "It says this session did 2FA, and it doesn't expire.", IsCode: true),
            new("elevated", "ELEVATED_ACCESS", false, "It expires in half an hour: right for an action or a page, wrong for a capability held open.", IsCode: true),
            new("privileged", "PRIVILEGED_ACCESS", false, "That counts devices; it says nothing about 2FA.", IsCode: true)
        ]));

    public static readonly GuideStop Elevated = new("elevated", "Elevated access", BitIconName.Permissions, "Asking the user to prove it's them",
        "One call before the request that needs it; the modal finds the quickest proof the account has.",
        [
            new GuideText("A page with the policy opens only for an elevated session: until then the not-authorized page asks for the proof right there. It stays open when the elevation ends, so call `AuthManager.TryEnterElevatedAccessMode` before every request that needs the policy, a read included, and stop when it answers false. An elevated session passes silently; otherwise `ElevatedAccessModal` opens and offers what the account can produce:"),
            new GuideCode(IdentityFacts.DeleteAccount),
            new GuideList(
                "A passkey, when this device has one enrolled: fingerprint, Face ID or Windows Hello. Nothing is sent unasked, since the passkey is quicker; the send button is still there.",
                "A code from the authenticator app, when this session signed in with 2FA. Nothing is sent unasked here either.",
                "Otherwise a 6-digit code, sent as the modal opens to every confirmed email and phone number"
                //#if (signalR == true || notification == true)
                + ", and to the user's other trusted sessions (Trusted sessions)"
                //#endif
                + ". The server answers with the channels it used, so the modal says where to look; which addresses those are isn't in the answer, since the caller already has them.",
                "All of them land in `IdentityController.Refresh`, the one place elevation is granted.")
        ],
        new("elevated", "A new \"Export every order\" endpoint should demand that the user proves it's them right now. What do you add?",
        [
            new("elevated", "ELEVATED_ACCESS on it, and TryEnterElevatedAccessMode before the client calls it", true, "Elevation ends by itself, and the modal gets the proof."),
            new("privileged", "PRIVILEGED_ACCESS", false, "That counts devices; it says nothing about a recent proof.", IsCode: true),
            new("tfa", "TFA_ENABLED", false, "That says the session once did 2FA, and it never expires.", IsCode: true)
        ]));

    public static readonly GuideStop Trusted = new("trusted", "Trusted sessions", BitIconName.Fingerprint, "Secrets go only to sessions hard to get into",
        "A code pushed to a device is only as safe as that device, so UserSession.Trusted decides who gets one.",
        [
            new GuideText("`UserSession.Trusted` records whether the session was opened in a way that's hard to fake: by a user with 2FA on, through a social provider, or with a passkey. A password or a one-time code doesn't count, and neither does an OAuth grant, since somebody else's app isn't the user's device. It's written once at sign-in, beside `UserSession.AuthenticationMethod`, which keeps the raw fact so the rule can change later without a guess."),
            new GuideText("Four places push a secret, and all four filter on it: the sign-in code, the elevated-access code, the two-factor code and the password-reset code. The last matters most. `SendResetPasswordToken` is anonymous and its code resets the password outright, so a session opened with nothing but a password must not pull one into itself. Otherwise a leaked password alone is a takeover: sign in with it, allow notifications, ask for a reset, and the proof meant for the owner's inbox lands on the attacker's device."),
            new GuideCallout(true, "What it doesn't defend", "A signed-in device somebody else is sitting at: that session is trusted, and rightly so.")
        ],
        new("trusted", "An attacker has a user's password, signs in with it and allows notifications. They ask for a password reset. Where does the code go?",
        [
            new("owner", "Only to the owner's confirmed email and phone, and their trusted devices", true, "A password-only session isn't trusted, so nothing is pushed to it."),
            new("attacker", "To the attacker's session too, as a push", false, "That's exactly the takeover Trusted prevents."),
            new("nowhere", "Nowhere: resets are refused while another session is open", false, "Resets still work; the code just never reaches an untrusted session.")
        ]));

    public static readonly GuideStop OneTime = new("one-time", "One-time codes", BitIconName.Stopwatch, "One trick behind every one-time code",
        "Confirmation codes, magic links, resets, 2FA and elevation codes all hang on a RequestedOn timestamp.",
        [
            new GuideText("The `User` entity keeps a timestamp per kind of code: `EmailTokenRequestedOn`, `PhoneNumberTokenRequestedOn`, `ResetPasswordTokenRequestedOn`, `TwoFactorTokenRequestedOn`, `OtpRequestedOn` and `ElevatedAccessTokenRequestedOn`. Making a code sets it to now and writes it into the code's purpose; checking a code builds the purpose again from the current timestamp, and compares."),
            new GuideCode(IdentityFacts.Purpose),
            new GuideVisual(IdentityVisuals.Moments),
            new GuideList(
                "A new code replaces the old one, whose purpose no longer matches. The resend limit below means that's usually after the old one expired, but the codes the server makes itself, after a provider or a passkey, replace one at once.",
                "Using a code sets the timestamp to null, so it can't be replayed.",
                "A code expires once its lifetime has passed since `RequestedOn`; an elevation code lasts as long as an access token.",
                "The same timestamp limits requests: a new code only once the last has expired, so nobody can flood a user with codes.",
                "Changing the phone number uses Identity's own phone token, whose purpose has no timestamp; the timestamp still sets its expiry and resend limit."),
            new GuideText("The codes come from the user's security stamp, which also rides inside every access and refresh token. So `AppUserManager` mixes the stamp with a secret derived from the app's certificate first: reading a token isn't enough to work out a code."),
            new GuideCode(IdentityFacts.SecurityToken)
        ],
        new("one-time", "A user clicks the reset link from an email that arrived an hour ago. What happens, and why?",
        [
            new("expired", "It fails: now minus ResetPasswordTokenRequestedOn passed the 2-minute lifetime", true, "Expiry comes from the timestamp, not from the code itself."),
            new("works", "It works: the code itself has no expiry in it", false, "The timestamp it was made for has; the lifetime is checked against it."),
            new("locked", "The account is locked out", false, "An expired code is refused; only a wrong one counts toward lockout.")
        ]));

    public static readonly GuideStop CodeRules = new("code-rules", "Rules on codes", BitIconName.CheckList, "The rules on top of the codes",
        "What a code can't do alone, what asking for one reveals, and where its link points.",
        [
            new GuideList(
                "Resetting the password of an account with 2FA on also takes a code from the authenticator app or a recovery code. A code by email or SMS alone would hand the account to whoever controls that inbox or number.",
                "Asking for a reset or a confirmation code answers an unknown email or phone number the way it answers a known one. Signing up with one that already has an account looks like any other sign-up, and the owner gets an email or SMS saying someone tried. Asking for a sign-in code with an unknown one starts a new account, which the code confirms.",
                "A wrong code counts as a failed attempt toward lockout, the codes that change the email and phone number included.",
                "Signing up again can't leave a password on an unconfirmed account: a later sign-up with another password removes the one there."),
            new GuideText("Reset, confirmation and magic links use `WebAppUrl` when it's set, and otherwise the request's host, but only when `TrustedOrigins` lists it, since any client can write the `Host` header. Any other host gets a 400 instead of a link to it. A client can also name the web app's address in an `origin` query or an `X-Origin` header, which counts only when trusted too. Localhost needs no entry, and the project's CD adds `SERVER_ADDRESS` on its own."),
            new GuideCallout(false, "Try it", "Reset a password, then use the same link twice, and an expired one. Sign up, confirm, then sign up again with the same email: the page moves on as usual, and the inbox gets a \"you already have an account\" email instead of a code.")
        ],
        new("code-rules", "WebAppUrl is empty and TrustedOrigins lists only https://contoso.com. Someone asks to reset a real account with Host: evil.com. Where does the link point?",
        [
            new("refused", "Nowhere: the request gets a 400 and no link is made", true, "Without WebAppUrl, only a trusted host makes a link."),
            new("evil", "To evil.com", false, "That's the phishing link TrustedOrigins stops."),
            new("contoso", "To contoso.com", false, "Without WebAppUrl the link uses the request's host, so an untrusted one gets no link at all.")
        ]));

    //#if (multitenant == true)
    public static readonly GuideStop Tenants = new("tenants", "Multi-tenancy", BitIconName.Org, "Tenants share one database, row by row",
        "One database and one set of accounts; a TenantId column scopes the rows that belong to a tenant.",
        [
            new GuideText("A user can belong to several tenants and switch between them; switching issues a new token with another tenant claim."),
            new GuideList(
                "`Tenant`: its `Name` must be a valid sub-domain label, since that's how anonymous requests find it, `IsActive` decides whether it can be used at all, and an optional `Domain` is its own host.",
                "`TenantMembership`: `AcceptedOn` is null while the user is only invited, or once they left. `DisabledOn` is set while an admin of the tenant keeps them out of it.",
                "A seeded default tenant, `store`, owns the sample data and is the fallback."),
            new GuideText("An entity opts in by implementing `ITenantAware`, a `TenantId` and a `Tenant` navigation. `AppDbContext` then gives every such entity the same query filter and the same `OnDelete(NoAction)` relationship, by reflection, so you never write the filter. The filter is named, `Tenant`, so an entity can have a named one of its own beside it, such as one that hides removed rows. A foreign key between two such entities also gets `TenantId` on both sides, so the database refuses a row pointing at another tenant's."),
            new GuideCode(IdentityFacts.TenantFilter),
            new GuideText("On insert, `AppDbContext` stamps the current tenant on a `TenantId` still left default:"),
            new GuideCode(IdentityFacts.TenantStamp),
            new GuideCallout(true, "The filter guards reads only", "An update or delete of a hand-built entity that was never loaded skips it entirely. Load the row first: a filtered read returns null for another tenant's row, which becomes a 404. Carry the `Version` through."),
            new GuideCallout(true, "Identity tables are scoped by hand", "`Role`, `UserRole`, `UserClaim` and `UserSession` carry a nullable `TenantId` (null means global, like the `g-admin` role) and don't implement `ITenantAware`. `UserClaimsService` scopes them when it builds a token, and the management controllers when they list or change them. Any new query against them needs its own predicate."),
            new GuideText("Rules for tenant-scoped code:"),
            new GuideList(
                "Implement `ITenantAware`. If a value must be unique per tenant, put `TenantId` first in the index, and add a migration.",
                "Leave `TenantId` to `AppDbContext` on create. Set it yourself only for a row of another tenant, or when a write without a known tenant should fail instead of landing in the default one, as `TenantController.Create` does. The shared DTOs carry no `TenantId`, so a mapper can't smuggle one in; keep it that way.",
                "Load before you update or delete.",
                "Guard the endpoint with `TENANT_SELECTED`, so the tenant always comes from the signed claim and a signed-in user without one never falls through to the host.",
                "Scope roles, claims and sessions by hand.",
                "Put the tenant in cache keys, and don't mark a response that differs per tenant as the same for every user.")
        ],
        new("tenants", "An admin's \"delete product\" builds new Product { Id = id } and removes it, without loading it. What's wrong?",
        [
            new("filter", "It skips the tenant filter, so it can delete another tenant's product", true, "The filter only guards reads; load it first, and another tenant's row is a 404."),
            new("stamp", "Nothing: AppDbContext stamps the tenant on every change", false, "It stamps TenantId on inserts only."),
            new("version", "Only that the Version is missing", false, "That's a second problem; the first is that no tenant check happens.")
        ]));

    public static readonly GuideStop TenantLookup = new("tenant-lookup", "Finding the tenant", BitIconName.Globe, "How a request finds its tenant",
        "TenantProvider answers it, in a fixed order, and a few caveats matter before you ship.",
        [
            new GuideVisual(IdentityVisuals.TenantLookup),
            new GuideList(
                "Steps 3 and 4 read a cached lookup of active tenants, dropped whenever a tenant is created or updated, so deactivating a tenant stops it serving anonymous traffic.",
                "`TenantProvider` must stay a singleton: `AppDbContext` is pooled and resolves it from the root provider, so a scoped one compiles but fails at the first query."),
            new GuideText("Caveats worth knowing before you ship:"),
            new GuideList(
                "`IgnoreQueryFilters()` removes isolation. Where the project looks up a product's real tenant to refuse cross-tenant access, it applies the check by hand right after; follow that shape.",
                "Background jobs have no tenant: they ignore the filter and apply their own predicate per tenant.",
                "The fallback tenant is fail-open: anonymous traffic on an unknown host lands there, so keep sensitive data out of it. For the same reason it can't be deactivated.",
                "`TrustedOrigins`, not `AllowedHosts`, decides which host can select a tenant: the host is read from the web app address, and a client may name that address itself (an `origin` query or `X-Origin` header) when it's trusted. So a wildcard entry, which a per-tenant client app needs, lets any caller pick any tenant; list origins one by one if you don't want that.",
                "A tenant's own `Domain` outranks its sub-domain, and tenants set it themselves. Reserved names stop one claiming a host the deployment answers on, but nothing can tell whether a third-party domain really is theirs: verify ownership (a DNS or ACME challenge, or an admin's approval) before saving one.",
                "Removing a user from a tenant revokes their sessions in it, but an access token already issued stays valid until it expires. That window comes with short-lived JWTs.")
        ],
        new("tenant-lookup", "A signed-in user of tenant acme opens globex.example.com. Whose data do they see?",
        [
            new("claim", "acme's: the signed claim comes before the host", true, "The host is only read for anonymous requests."),
            new("host", "globex's: the sub-domain picks the tenant", false, "Only when there's no tenant claim."),
            new("fallback", "The default tenant's", false, "The fallback is the last step, after the claim and the host.")
        ]));
    //#endif

    public static readonly GuideStop External = new("external", "External sign-in", BitIconName.Link, "Google, GitHub and the other providers",
        "Each is on once its settings are filled in, and every one ends in the usual one-time code sign-in.",
        [
            new GuideText("Google, Microsoft Entra (`AzureAD`), Apple, Facebook, GitHub, X (`Twitter`) and Keycloak are wired in. Each is on once its settings under `Authentication` in the server's `appsettings.json` are filled in: a client id and secret for most, an app id for Facebook, a consumer key for X, and a key rather than a secret for Apple (Sign in with Apple). A provider without them isn't registered, and its button doesn't appear."),
            new GuideText("The flow is ordinary OAuth and OpenID Connect, with the project's own ending:"),
            new GuideList(
                "The user goes to the provider and comes back to the callback.",
                "The app looks for an account already linked to that login; failing that, for one with the same email or phone number.",
                "If nothing matches, a new user is made. Keycloak users get no role here, since Keycloak manages theirs; everyone else gets the `members` role.",
                "The email or phone number the provider gave is marked confirmed, and the server makes a magic link and signs in through the one-time code, so 2FA still applies."),
            new GuideCode(IdentityFacts.ExternalMatch),
            new GuideCallout(true, "Before adding a provider, check that it verifies email addresses", "Step 2 attaches an incoming identity to an existing account on the identifier the provider asserts alone. That's what makes \"Sign in with Google\" reach an account made with a password, and it's safe for the providers shipped here, which only hand out addresses their owner proved. It isn't safe for a provider whose users choose an unverified address: a self-hosted Keycloak realm with self-registration, Entra with personal accounts, or any OpenID Connect provider you add. There, anyone could claim someone else's address and take the account. Require the provider's `email_verified` claim before that step, or replace it with an explicit link-your-account flow."),
            new GuideCallout(false, "Try it", "Sign in with an external provider and see how the account gets linked and confirmed.")
        ],
        new("external", "You add a company OpenID Connect provider whose users pick their own email, unverified. What's the risk?",
        [
            new("takeover", "Anyone could claim an existing user's email and sign in to that account", true, "The fallback matches on the asserted identifier; require email_verified or an explicit link."),
            new("duplicate", "Users end up with two accounts", false, "The opposite: the fallback attaches them to the existing one."),
            new("none", "None: 2FA stops it", false, "Only for accounts with 2FA on; everyone else is taken over.")
        ]));

    public static readonly GuideStop Apple = new("apple", "Sign in with Apple", BitIconName.MobileSelected, "Sign in with Apple, step by step",
        "Every platform of the app uses Apple's web flow, which takes four settings and a few steps only you can take at Apple.",
        [
            new GuideText("It takes four settings under `Authentication:Apple`: `ClientId` (a Services ID), `KeyId`, `TeamId` and `PrivateKey`, the key's `AuthKey_<KeyId>.p8`, whole or its body on one line. Without `PrivateKey`, the server reads `AppleAuthKey.p8` from its content root. bit CLI turns the capability on for the app's App ID, but Apple has no API for the Services ID or the key, so those steps are yours, at [Certificates, Identifiers & Profiles](https://developer.apple.com/account/resources/identifiers/list):"),
            new GuideList(
                "Make the app's bundle id a primary App ID with Sign in with Apple. `bit keys apple --sign-in-with-apple` turns it on and makes the App Store profile again, since a profile made before doesn't carry a capability turned on after it.",
                "Add a Services ID, such as `com.contoso.shop.signin`, turn Sign in with Apple on for it and configure it: the bundle id as its primary App ID, each environment's api host (`api.contoso.com`) as a domain, and its address followed by `/signin-apple` (`https://api.contoso.com/signin-apple`) as a return URL. One Services ID serves every environment, and `bit keys apple --sign-in-with-apple` and `bit pipeline` print these values for each. Apple takes only https addresses on a public domain, so in development sign in through a tunnel to the app, not localhost.",
                "Add a key with Sign in with Apple, for the same primary App ID, and download its `AuthKey_<key id>.p8`. Apple lets you download it once.",
                "Run `bit pipeline`. It asks for the `.p8` and the Services ID (or takes `--sign-in-with-apple-key <file> --apple-services-id <id>`), reads the key id from the file's name, asks for the team id (or takes `--apple-team-id`) unless it made the App Store signing in the same run, and stores `SERVERAPI__AUTHENTICATION__APPLE__CLIENTID`, `__KEYID`, `__TEAMID` and `__PRIVATEKEY` in each environment. In development, set the same settings with `dotnet user-secrets set` in the server project.",
                "Users can hide their email behind Apple's Private Email Relay. Mail reaches such an address only from a domain or address registered under Services, Sign in with Apple for Email Communication, and only when it passes SPF or DKIM ([Configure Private Email Relay Service](https://developer.apple.com/help/account/configure-app-capabilities/configure-private-email-relay-service)). The `emailDelivery` health check reminds you of it."),
            new GuideText("Apple's own guide: [Configuring your environment for Sign in with Apple](https://developer.apple.com/documentation/signinwithapple/configuring-your-environment-for-sign-in-with-apple).")
        ],
        new("apple", "Sign in with Apple works on Test, but on your machine Apple refuses the return URL https://localhost:5031/signin-apple. Why?",
        [
            new("public", "Apple takes only https addresses on a public domain: sign in through a tunnel to the app", true, "In development, reach the app through a tunnel, and add its host to the Services ID."),
            new("secret", "The .p8 key isn't set in your user secrets", false, "A missing key fails after Apple, at the token exchange; this refusal comes before."),
            new("profile", "The App Store profile has to be made again", false, "That matters to the bundle id's capability, not to the Services ID's return URLs.")
        ]));

    public static readonly GuideStop Keycloak = new("keycloak", "Keycloak", BitIconName.UserWindow, "Keycloak: a full identity server for development",
        "It authenticates; the app still decides what the token says.",
        [
            //#if (aspire == true)
            new GuideText("With .NET Aspire, Keycloak starts by itself as a container, loaded from `dev-realm.json` with demo accounts. The realm is imported on the first run only, as the container's data volume keeps it from then on, so an edit to `dev-realm.json` needs that volume removed first. The import only happens in run mode, so the realm, with its well-known passwords, never reaches `aspire publish`."),
            new GuideTable(["User name", "Password", "Group"],
            [
                ["`test`", "`12345678`", "`g-admin`"],
                //#if (multitenant == true)
                ["`willow-admin`", "`12345678`", "None: the app itself makes it an admin of `willow`"],
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                ["`willow-admin`", "`12345678`", "None"],
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                ["`bob`", "`bob`", "`members`"],
                ["`alice`", "`alice`", "`members`"]
            ]),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("Point the server at a Keycloak of your own with `Authentication:Keycloak`: `KeycloakUrl`, `Realm`, `ClientId` and `ClientSecret`. Without them, Keycloak sign-in isn't registered."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideList(
                "Keycloak groups become ASP.NET Core roles, and Keycloak user attributes become claims. Keycloak's own roles, a different idea, aren't mapped.",
                //#if (multitenant == true)
                "A group named `t-admin` counts for nothing: Keycloak's groups name no tenant, so a tenant's admin is made in the app.",
                //#endif
                "Tokens are still issued by the app, not by Keycloak.",
                "A user counts as Keycloak-backed when the deployment has Keycloak configured and a Keycloak refresh token is stored for them, not by how they signed in this time."),
            new GuideCode(IdentityFacts.KeycloakRevalidation),
            new GuideText("Whenever the app issues that user a token, it reads their claims from Keycloak again. Once the Keycloak access token it holds has expired, it exchanges the refresh token for a new one; if Keycloak refuses because the account was disabled or deleted, the sign-in or refresh fails. So it's near real time, not instant."),
            new GuideCallout(true, "Keycloak is a trusted claims authority, by design", "Its groups become roles and its `features` attribute becomes app features directly, so whoever administers the realm can grant global admin. That's the trade-off of federating identity. The per-session claims the server owns are dropped from its copy, so a realm attribute can't forge a privileged or elevated session, raise its own device cap or pick a tenant."),
            new GuideText("Sharing tokens with other services: signing is already asymmetric, so hand another service the public key and let it validate tokens the usual way. The private key never leaves the api.")
        ],
        new("keycloak", "An admin disables a user in Keycloak. When does that user lose the app?",
        [
            new("refresh", "At their next token refresh, once the app's cached Keycloak token has expired", true, "Keycloak is asked again then, and refuses."),
            new("instant", "Instantly: Keycloak pushes the change to the app", false, "Nothing is pushed; the app asks Keycloak when it issues a token."),
            new("never", "Never: the app issues its own tokens", false, "It issues them, but only after Keycloak still accepts the user.")
        ]));

    public static readonly GuideStop OAuth = new("oauth", "OAuth for other apps", BitIconName.PlugConnected, "Other apps act on the user's behalf",
        "The app is an OAuth 2.1 authorization server, for delegating access, not a full identity server.",
        [
            new GuideText("Other apps can act on a user's behalf through OAuth 2.1. What they may reach is `OAuthResources`: one row per resource with its path, the scopes worth asking for, the policies its endpoint requires of any caller, and the ones asked only of the session granting a token. You add your own rows there."),
            new GuideCode(IdentityFacts.OAuthRows),
            new GuideList(
                //#if (signalR == true)
                "`/mcp` serves the chatbot's server-side tools to any signed-in user's app.",
                //#endif
                "`/dev-mcp` needs the `DevMcp` feature and a 2FA session, and `ELEVATED_ACCESS` of the app's own session and of whoever approves an app for it; reading the operations health report needs `Operations_View`, and granting a token for it a 2FA session.",
                "It delegates access to other apps. There's no OpenID Connect and no `id_token`: it doesn't sign people in to third-party apps."),
            new GuideText("A client app needs no registration: its `client_id` is the https address of a metadata document it hosts itself. The clients listed under `OAuth:Clients` in the server's `appsettings.json` show on the consent page as vouched for, and the OAuth clients page lists the apps users authorized, and cuts one off."),
            //#if (signalR == true)
            new GuideCallout(false, "Try it", "See it on the template's Sales demo: on grok.com add `https://sales.bitfabric.co/mcp` as an MCP server, then ask what pages the Sales app has."),
            //#endif
            new GuideText("Questions this board doesn't answer: ask your own at [bitplatform.dev/ask](https://bitplatform.dev/ask).")
        ],
        new("oauth", "You want an AI assistant to read your app's orders on a user's behalf. Where do you start?",
        [
            new("row", "A row in OAuthResources for the orders endpoint, with its scope and policies", true, "Consent, the metadata and the endpoint all read that row."),
            new("oidc", "Turn on OpenID Connect", false, "There's none: it delegates access, and doesn't sign users in elsewhere."),
            new("token", "Hand the assistant the user's access token", false, "That's the user's whole account, for anything; OAuth grants one resource.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        WaysIn,
        Tokens,
        Sessions,
        Accounts,
        Settings,
        Roles,
        Claims,
        Policies,
        Elevated,
        Trusted,
        OneTime,
        CodeRules,
        //#if (multitenant == true)
        Tenants,
        TenantLookup,
        //#endif
        External,
        Apple,
        Keycloak,
        OAuth,
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Signin, "A password or a one-time code; every other button ends in the code, so 2FA always applies."),
        new(BitIconName.Encryption, "The app mints RS256 JWTs: a 5-minute access token, and a 14-day refresh token with its own audience, replaced at each use."),
        new(BitIconName.LaptopSelected, "A UserSession row per device: delete it to revoke; the first 3 are privileged."),
        new(BitIconName.SecurityGroup, "Roles and features ride in the token; a change shows at the next refresh."),
        new(BitIconName.Tag, "Per-session claims are the server's alone; the privileged cap is a role's default, admins' features and quotas come from code."),
        new(BitIconName.Shield, "PRIVILEGED_ACCESS counts devices, ELEVATED_ACCESS asks for a fresh proof, TFA_ENABLED for a 2FA session."),
        new(BitIconName.Fingerprint, "Secrets are pushed only to trusted sessions."),
        new(BitIconName.Stopwatch, "A RequestedOn timestamp makes each code single-use, short-lived and rate-limited."),
        new(BitIconName.CheckList, "Links go only to WebAppUrl or a trusted host; asking for a reset or confirmation code reveals no account."),
        //#if (multitenant == true)
        new(BitIconName.Org, "ITenantAware filters reads and stamps inserts; load before you update, scope identity tables by hand."),
        //#endif
        new(BitIconName.Link, "External providers end in the code sign-in; add only providers that verify emails."),
        new(BitIconName.UserWindow, "Keycloak authenticates; the app still writes the token."),
        new(BitIconName.PlugConnected, "OAuthResources lists what other apps may reach.")
    ];
}
