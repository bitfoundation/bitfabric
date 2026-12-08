//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.WebAuthn;

/// <summary>
/// How the project signs users in with a passkey (WebAuthn), stop by stop, read from the code each stop points at, in the
/// template's conditions of what each part describes.
/// </summary>
public static class WebAuthnTourFacts
{
    public static readonly GuideStop Map = new("map", "The map", BitIconName.Fingerprint, "A passkey: a key that never leaves the device",
        "The device keeps a private key and signs a challenge; the server keeps only the public key and checks the signature.",
        [
            new GuideText("WebAuthn is the web standard behind passkeys. When a user turns it on, their device makes a key pair for this app: the private key stays in the device's secure hardware, unlocked by a fingerprint, a face or a PIN, and the server stores only the public key. To sign in, the server sends a random challenge, the device signs it, and the server checks the signature. No password crosses the wire, and a stolen database holds nothing that signs anyone in."),
            new GuideTable(["Where", "Unlocked with"],
            [
                ["Web browsers", "Chrome, Edge, Firefox and Safari, with whatever the device offers"],
                ["Android", "fingerprint, face unlock, PIN"],
                ["iOS", "Touch ID, Face ID, passcode"],
                ["Windows", "Windows Hello: fingerprint, face recognition, PIN"],
                ["macOS", "Touch ID, password"],
                ["Linux", "what the browser offers: a phone nearby, a security key"]
            ]),
            new GuideText("Face ID is Apple's: it isn't there on Android."),
            new GuideVisual(WebAuthnVisuals.Map),
            new GuideText("The pages never call WebAuthn themselves: they ask `IWebAuthnService`, which each app implements its own way. In the browser that's one call. In the Android, iOS, macOS, Windows and Linux apps (Blazor Hybrid), WebAuthn won't run inside the WebView, so the ceremony is handed to a small page in a real browser (stops 4 and 5). Either way the server's side is the same two controllers, Fido2NetLib and one table."),
            new GuideList(
                "To make a passkey is a registration, or attestation: the device answers with its new public key.",
                "To use one is an assertion: the device answers with a signature over the server's challenge.")
        ],
        new("dump", "Your database leaks, WebAuthnCredential table included. What can the attacker do with the passkeys in it?",
        [
            new("nothing", "Nothing: it holds only public keys", true, "A public key only checks signatures; signing needs the private key, which never left the users' devices."),
            new("signin", "Sign in as any user who has a passkey", false, "That needs a signature over a fresh challenge, made with a private key the table doesn't have."),
            new("crack", "Crack them offline, like password hashes", false, "There is no secret in the row to guess: a public key is meant to be public.")
        ]));

    public static readonly GuideStop Data = new("data", "Stored", BitIconName.Database, "What the server and the device keep",
        "A row per passkey on the server; in the app's storage on the device, only which users have one.",
        [
            new GuideText("`WebAuthnCredential` is a row per passkey: a user with a phone and a laptop has two. Fido2NetLib fills it from the device's answer when the passkey is made."),
            new GuideCode(WebAuthnFacts.Credential),
            new GuideTable(["Member", "What it's for"], WebAuthnFacts.CredentialColumns),
            new GuideList(
            [
                "`WebAuthnCredentialConfiguration` ties it to its `User` with a cascade: deleting a user deletes their passkeys.",
                //#if (database == "MySql")
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "On MySQL, `Transports` is stored as JSON, by a conversion in the same configuration.",
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                "A user's personal data export lists their passkeys: when each was made, its attestation format and whether it is backed up.",
                "The dev MCP server never reads this table (`DevMcpForbiddenColumns`)."
            ]),
            new GuideText("The device keeps one thing of its own: the ids of the users who turned a passkey on here, as JSON under the `bit-webauthn` key of the app's storage. The sign-in page reads it to decide whether to show the passkey button, and sends those ids to the server to ask which passkeys may answer (stop 7)."),
            new GuideCode(WebAuthnFacts.LocalUserIds)
        ],
        new("delete", "A user deletes their account. What happens to their passkeys' rows?",
        [
            new("cascade", "They go with the user, by the cascade", true, "WebAuthnCredentialConfiguration deletes a user's passkeys with the user."),
            new("orphan", "They stay until a cleanup job removes them", false, "No job is needed: the foreign key's cascade deletes them in the same statement."),
            new("block", "The delete fails until the user turns passkeys off", false, "The cascade lets the delete go through; nothing asks the user to turn them off first.")
        ]));

    public static readonly GuideStop Device = new("device", "One service", BitIconName.Devices3, "One service, one implementation per app",
        "IWebAuthnService hides how each app reaches the device's authenticator.",
        [
            new GuideText("Windows has two apps: `Client.Maui` builds for Windows too, and `Client.Windows` is a Windows Forms app; each user runs whichever one you ship. `WebAuthnServiceBase`, in `Client.Core`, holds what every app shares: the `bit-webauthn` list. Each app adds three methods of its own: whether WebAuthn is there, make a passkey, use one. Options and answers pass through as `JsonElement`, untouched, from the server to the authenticator and back."),
            new GuideTable(["App", "Implementation", "Reaches WebAuthn through", "Available when"], WebAuthnFacts.Implementations),
            new GuideText("The web app's is three one-line calls to bit Butil, which wraps `navigator.credentials.create()` and `get()`:"),
            new GuideCode(WebAuthnFacts.WebService),
            new GuideText("Each app registers its own in its `Program.Services.cs` (`MauiProgram.Services.cs` on MAUI, which the Linux app runs too), as `IWebAuthnService`, so the pages and `AuthManager` never know which one they got. `MauiWebAuthnService` and `WindowsWebAuthnService` carry a `[mirror]` comment: a change to one goes to the other.")
        ],
        new("cleared", "A user cleared the browser's site data. The sign-in page no longer shows the passkey button, though their passkey is still on the server and the device. Why?",
        [
            new("local", "The button shows only when bit-webauthn lists a user, and clearing the data emptied it", true, "The page asks the device's storage, not the server; turning passwordless on again fills it."),
            new("deleted", "Clearing site data deleted the passkey from the device", false, "A platform passkey lives in the device's authenticator, not in the site's storage."),
            new("server", "The server hides the button for a browser it doesn't recognize", false, "The server isn't asked: SignInPanel decides from IsWebAuthnAvailable and the bit-webauthn list.")
        ]));

    public static readonly GuideStop Hybrid = new("hybrid", "Blazor Hybrid", BitIconName.Phone, "Blazor Hybrid borrows a real origin",
        "WebAuthn needs a domain-like origin; the WebView has an IP, so the ceremony runs on localhost in a browser.",
        [
            new GuideText("WebAuthn ties every passkey to the origin's host, its relying party id, and browsers refuse an IP address as one. Blazor Hybrid's WebView serves the app from an IP-based origin (`0.0.0.1`), so `navigator.credentials` fails there. External sign-in has the same problem."),
            new GuideText("So the Android, iOS, macOS, Windows and Linux apps start a small HTTP server inside the app, on `http://localhost:<a free port>`, and open a lightweight page from it in a browser outside the WebView. That page has a proper origin, runs the ceremony and posts the answer back to the app, which has been awaiting a `TaskCompletionSource` all along."),
            new GuideVisual(WebAuthnVisuals.Hybrid),
            new GuideCode(WebAuthnFacts.MauiCreate),
            new GuideText("The server works out the relying party from the caller's origin (stop 9), and on Blazor Hybrid that has to be the local server's, not the WebView's. So every WebAuthn call there carries `?origin=http://localhost:<port>`: getting the options, sending the answer, signing in, elevating."),
            new GuideCode(WebAuthnFacts.OriginQuery),
            new GuideCallout(true, "Leave out the origin and the server refuses the answer", "Without `?origin=`, the options name the web app's host as the relying party, and the browser page on `localhost` refuses to make or use a passkey for another host. A new call on Blazor Hybrid copies the `WithQueryIf(AppPlatform.IsBlazorHybrid, \"origin\", localHttpServer.Origin)` line.")
        ],
        new("webview", "Why can't the MAUI app just call navigator.credentials inside its WebView, like the web app does?",
        [
            new("origin", "The WebView's origin is an IP address, which WebAuthn refuses as a relying party", true, "So the ceremony moves to a page served from http://localhost, which is a valid origin."),
            new("js", "The WebView has no JavaScript access to the device", false, "The WebView runs the whole app's JavaScript; it's the origin WebAuthn rejects, not the script."),
            new("native", "MAUI apps must use a native passkey api instead", false, "They can, but the project chose one ceremony for every app: the same web page, on localhost.")
        ]));

    public static readonly GuideStop LocalServer = new("local-server", "Local server", BitIconName.Server, "The local server and web-interop-app.html",
        "A loopback server, a one-time token, a page with only app.js, and a browser that comes and goes.",
        [
            new GuideText("`ILocalHttpServer` is the loopback server: `EnsureStarted()` picks a free port with a `TcpListener` and starts EmbedIO, a small HTTP server embedded in the app, and gives back the port. `MauiLocalHttpServer`, which the Linux app builds too, and `WindowsLocalHttpServer` implement it (another `[mirror]` pair); the web app's `NoOpLocalHttpServer` does nothing."),
            new GuideTable(["Endpoint", "Carries", "Guarded by"], WebAuthnFacts.LocalEndpoints),
            new GuideCallout(true, "Why the token", "A POST with no custom headers needs no CORS preflight, so any page the user has open could call these endpoints once it guessed the port. The local server's `WithCors` only limits which pages may read its answers. So each process makes a random `SessionToken`, the app puts it in the page's address, and the WebAuthn endpoints answer 403 without it."),
            new GuideText("`web-interop-app.html` lives in `Client.Web/wwwroot`, and `Client.Maui`, `Client.Windows` and `Client.Linux` link that same file. It loads only `bit-butil.js` and `app.js`, not Blazor, and runs `WebInteropApp` (`Scripts/WebInteropApp.ts`), which reads `actionName` from its address:"),
            new GuideCode(WebAuthnFacts.InteropScript),
            new GuideList(
                "`GetWebAuthnCredential` does the same with `GetWebAuthnCredentialOptions` and `WebAuthnCredential`.",
                "Whatever happens, the page closes itself. An error, a cancelled prompt included, goes to `api/LogError`, which fails the task the app awaits, so the sign-in never spins forever.",
                "In the web app the same page finishes external sign-in in a popup, and tells the main window through `window.opener.postMessage`."),
            new GuideText("`IExternalNavigationService` opens the page, and the local server brings the app back once the answer arrives:"),
            new GuideTable(["App", "Opens the page in", "Back to the app"], WebAuthnFacts.Browsers)
        ],
        new("token", "You add a /api/Wipe endpoint to the local server to clear the app's data. What must it check?",
        [
            new("token", "The session token, like the WebAuthn endpoints do", true, "Any page in the user's browser can POST to localhost; only the app knows the token it put in the page's address."),
            new("cors", "Nothing: WithCors already limits it to the web app's origin", false, "A simple POST skips the preflight, so CORS never stops the request from arriving."),
            new("loopback", "Nothing: it only listens on localhost", false, "Every web page the user opens runs on that same machine and can reach localhost.")
        ]));

    public static readonly GuideStop Register = new("register", "Turn it on", BitIconName.Add, "Turning passwordless on, and off",
        "Elevate, get options, make the key on the device, store the public key, remember the user on this device.",
        [
            new GuideText("Settings, Account, Passwordless has the button. Enabling it is a worked example of the whole ceremony:"),
            new GuideVisual(WebAuthnVisuals.Register),
            new GuideCode(WebAuthnFacts.Enable),
            new GuideText("Enrolling comes behind elevated access (`ELEVATED_ACCESS` on `CreateWebAuthnCredential`): a passkey is a new way in that survives a password change and revoking every session, so an access token stolen for a few minutes mustn't be able to add one. The page elevates first, so the fresh token is the one the passkey is saved with."),
            new GuideText("The server asks for options that say what kind of passkey it wants:"),
            new GuideCode(WebAuthnFacts.CreateOptions),
            new GuideList(
            [
                "`Fido2User.Id` is the user's id as bytes: the passkey carries it back as its user handle at every sign-in.",
                "`AuthenticatorAttachment.Platform`: the device's own authenticator, not a USB key or another phone; this is the line to change to allow those. `UserVerificationRequirement.Required`: a fingerprint, face or PIN every time, not just a tap.",
                "`ResidentKeyRequirement.Discouraged`: the passkey isn't discoverable by itself, so the server has to name which credentials may answer, which is why the device keeps `bit-webauthn`.",
                "`ExcludeCredentials` is left empty on purpose. A user enrols on several devices, and listing their passkeys would make a device that already holds one answer `InvalidStateError`, blocking anyone whose app forgot its flag (a reinstall, cleared storage) from enrolling again.",
                "`AttestationConveyancePreference.None`: the project doesn't check which make of authenticator it is.",
                //#if (redis != true)
                "The options wait 3 minutes in FusionCache under `WebAuthn_Options_{userId}`. With no Redis that's each server's own memory, so behind several instances the answer has to reach the instance that made the options.",
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "The options wait 3 minutes in FusionCache under `WebAuthn_Options_{userId}`, in memory and in Redis, so any server instance can finish the ceremony.",
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            ]),
            new GuideCode(WebAuthnFacts.CreateCredential),
            new GuideText("`MakeNewCredentialAsync` checks the answer against the kept options: the challenge, the origin, the relying party, user verification. `IsCredentialIdUniqueToUser` refuses an id already in the table. Then the row is saved and the options are dropped, so the answer can't be sent twice."),
            new GuideCallout(false, "On Android, a new passkey replaces the old one", "Android shows no picker when several passkeys of this app are on the phone, so enabling it for a second account replaces the first's on the phone, while the first's row stays on the server. `PasswordlessTab` has a commented-out place to warn the user first."),
            new GuideText("Disabling asks the device for a signature first, to prove the passkey is there and this user's, then verifies it (`VerifyWebAuthAssertion`, which also drops the options) and deletes the row with `DeleteWebAuthnCredential`, which only finds the calling user's passkeys. The `bit-webauthn` entry goes in `finally`: a cancel, a timeout and a passkey that's gone all throw the same error, and clearing it lets the user enable again."),
            new GuideCode(WebAuthnFacts.Disable),
            new GuideCallout(false, "Try it", "Sign in, open Settings, Account, Passwordless, enable it and sign out: the sign-in page now has a fingerprint button. In the browser, the app has to run on `localhost` or a domain, not an IP address."),
            new GuideText("`PasskeysTests` does the same in Chromium with a virtual authenticator, as no test can touch a real fingerprint sensor."),
        ],
        new("exclude", "You fill ExcludeCredentials with the user's existing passkeys. The user reinstalls the app on a phone that already holds one, and taps Enable. What happens?",
        [
            new("blocked", "The device answers InvalidStateError, and they can never enrol on it again", true, "The phone holds a listed credential, and the reinstalled app's bit-webauthn is empty, so the button keeps offering an enrolment the device keeps refusing."),
            new("dedupe", "Nothing changes: the server just keeps the old row", false, "The device refuses before anything reaches the server; there's no new answer to compare."),
            new("second", "The phone makes a second passkey beside the first", false, "That's what an empty ExcludeCredentials allows; listing the old one forbids it.")
        ]));

    public static readonly GuideStop SignIn = new("sign-in", "Sign in", BitIconName.Signin, "Signing in with a passkey",
        "The device signs the challenge; the server checks it and signs in the same way every other path does.",
        [
            new GuideText("`SignInPanel` shows the passkey button when WebAuthn is available and `bit-webauthn` lists at least one user. A tap runs the assertion ceremony:"),
            new GuideVisual(WebAuthnVisuals.SignIn),
            new GuideText("`GetWebAuthnAssertionOptions` is anonymous: nobody is signed in yet. It takes the user ids from the device, at most 10, and lists their passkeys, newest first, as the ones allowed to answer:"),
            new GuideCode(WebAuthnFacts.AssertionOptions),
            new GuideText("Here the options are kept by their challenge, not by a user: an anonymous caller has no user id yet. Every check that follows starts from the challenge inside the answer's `clientDataJson`:"),
            new GuideCode(WebAuthnFacts.Verify),
            new GuideList(
                "The kept options: no options for that challenge, or older than 3 minutes, and the answer is refused.",
                "The row, by the credential id the device sent.",
                "`MakeAssertionAsync`: the signature against the stored public key, the origin and relying party, user verification, and the counter, which must have gone up since the last sign-in, or the answer is a replay or a cloned key.",
                "The user handle in the answer must be the one the passkey was made for."),
            new GuideCode(WebAuthnFacts.SignIn),
            new GuideText("A verified passkey doesn't sign in by itself: the server makes a one-time code (6 digits) and signs in with it behind the scenes, the same last step as a magic link or Google (the Identity board, `/boards/identity`). So lockout, sessions and 2FA behave the same, and the session is marked trusted, like one through 2FA or an external provider."),
            new GuideText("With 2FA on, the first call answers `RequiresTwoFactor`. The user types the code from their authenticator app, or asks for one, which calls `VerifyWebAuthAndSendTwoFactorToken` with the same answer; then `VerifyWebAuthAndSignIn` runs again with the same answer and `TfaCode`. That's why the counter is saved and the options dropped only on that final step: the repeat checks the very same signature.")
        ],
        new("final", "2FA is on. Why doesn't the first VerifyWebAuthAndSignIn save the new counter or drop the options?",
        [
            new("repeat", "The repeat call checks the same answer, which would then look like a replay with its options gone", true, "Only the final step, with the code, is terminal; that's when the counter moves and the options go."),
            new("perf", "To save a database write while the user types the code", false, "It's about correctness: the second call must verify the very same assertion."),
            new("later", "The counter is saved by SendTwoFactorToken instead", false, "Sending the code saves nothing about the passkey; only the final sign-in does.")
        ]));

    public static readonly GuideStop Elevate = new("elevate", "Elevate", BitIconName.Shield, "Proving it's you again, with a passkey",
        "Before a dangerous action, a passkey stands in for the 6-digit code and raises the current session.",
        [
            new GuideText("Dangerous actions, like deleting the account or adding a passkey, ask for elevated access first (`ElevatedAccessModal`; the Identity board has the whole policy). When this device has a passkey for the user, the modal offers it beside the code, and sends a code unasked only when the user has neither an authenticator app nor a passkey."),
            new GuideCode(WebAuthnFacts.ElevateClient),
            new GuideText("The answer goes to the same endpoint the code goes to, `POST api/v1/Identity/Refresh`, as `WebAuthnClientResponse` beside the refresh token. No passkey is made and no session is started: the current session gets a new access token with an `ELEVATED_SESSION` claim, good for `BearerTokenExpiration` (5 minutes by default)."),
            new GuideCode(WebAuthnFacts.Elevate),
            new GuideList(
                "A locked-out user can't elevate.",
                "The passkey must be the refresh token's user's. `GetWebAuthnAssertionOptions` is anonymous and takes user ids from the caller, so without that check anyone with a refresh token could elevate with somebody else's passkey.",
                "The counter moves, saved with the rest of the refresh by `Refresh`'s own `SaveChangesAsync`, and the options are dropped: one answer buys one elevation.")
        ],
        new("owner", "Someone removes the credential.UserId != user.Id check from ElevateByWebAuthn. What can go wrong?",
        [
            new("other", "Anyone with a refresh token could elevate with another user's passkey", true, "The options endpoint is anonymous and takes any user ids, so a valid signature alone doesn't say whose session it may raise."),
            new("none", "Nothing: Fido2NetLib already ties the passkey to the session", false, "Fido2NetLib checks the passkey against its own user handle, not against the session asking to be raised."),
            new("signin", "The user can no longer sign in with a passkey", false, "Sign-in goes through VerifyWebAuthAndSignIn, which this method doesn't touch.")
        ]));

    public static readonly GuideStop Fido2 = new("fido2", "Fido2", BitIconName.Settings, "Fido2NetLib and the relying party",
        "The relying party is worked out from the caller's origin on every request, within what the server trusts.",
        [
            new GuideText("Fido2NetLib (the `Fido2.AspNet` package) does the cryptography and the checks. It's registered with an empty setup, and its real settings come from a scoped `Fido2Configuration`, built per request, so one server serves its web app, its subdomains and the apps' local servers:"),
            new GuideCode(WebAuthnFacts.Fido2Registration),
            new GuideCallout(true, "Setting values in AddFido2 changes nothing", "The scoped `Fido2Configuration` is what `IFido2` gets. Change the relying party, the drift tolerance or the name there."),
            new GuideList(
                "`RPID` is the host of `GetWebAppUrl()`: a passkey works only on the host it was made for.",
                "`Origins` is that same address, so an answer signed on another origin is refused.",
                "`RPName` is the name some devices show in their prompt; `TimestampDriftTolerance` is in milliseconds."),
            new GuideTable(["Fido2NetLib", "Called by", "Does"], WebAuthnFacts.Fido2Calls),
            new GuideText("`GetWebAppUrl()` decides which origins are allowed, the same check that guards CORS, return urls and links in emails:"),
            new GuideTable(["When", "The web app's address is"], WebAuthnFacts.Origins),
            new GuideText("So outside Development a remote site can't choose the relying party: a caller can only name the web app, its subdomains, a `TrustedOrigins` entry or a loopback address. List the web app's address in `TrustedOrigins` unless `WebAppUrl` is set.")
        ],
        new("setup", "You add RPName = \"My App\" inside AddFido2(options => ...). What changes in the prompt?",
        [
            new("nothing", "Nothing: IFido2 is built from the scoped Fido2Configuration", true, "AddFido2's setup is left empty on purpose; the per-request configuration is the one used."),
            new("both", "Both names show, one per platform", false, "Only one configuration reaches IFido2: the scoped one."),
            new("prompt", "The prompt shows My App from then on", false, "The scoped registration overrides it on every request; change RPName there.")
        ]));

    public static readonly GuideStop Security = new("security", "Security", BitIconName.Lock, "Blazor Hybrid's passkeys belong to localhost",
        "A passkey made on http://localhost answers anything served on localhost; bind it to your domain when that matters.",
        [
            new GuideText("Blazor Hybrid's passkeys are made on `http://localhost:<port>`, so their relying party is the shared name `localhost`, and the server accepts loopback origins. Any local process or app that serves a page on localhost can run an assertion for those passkeys that this server accepts, as long as the user approves the device's prompt."),
            new GuideText("The web app's passkeys don't share this: they belong to your domain, which only your server answers for."),
            new GuideCallout(false, "To bind the apps' passkeys to your domain", "Run the ceremonies under your domain over HTTPS: the platforms' own passkey apis with associated domains (iOS, macOS) or Digital Asset Links (Android), or an HTTPS page on your domain that hands the answer back to the app through a verified app link."),
            new GuideText("Everything else on the board holds either way: the private key never leaves the device, user verification is required, and the counter, the challenge and the user handle are checked on every answer.")
        ],
        new("local", "A user approved a passkey prompt that another program on their laptop opened from a page on localhost. Will this server accept that answer for the user's app passkey?",
        [
            new("yes", "Yes: the passkey belongs to localhost, which the server trusts", true, "That's why apps that need more bind their passkeys to their own domain."),
            new("no", "No: the session token stops it", false, "The token guards the app's local endpoints, not the passkey; the program runs its own page and calls the api itself."),
            new("prompt", "No: the device refuses a page it didn't open from the app", false, "The device only checks the origin's host, localhost, which every local page shares.")
        ]));

    public static readonly GuideStop[] Stops = [Map, Data, Device, Hybrid, LocalServer, Register, SignIn, Elevate, Fido2, Security];

    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Fingerprint, "The device keeps the private key; the server keeps one WebAuthnCredential row per passkey, with its public key and counter."),
        new(BitIconName.Devices3, "Pages call IWebAuthnService; the web app calls the browser through bit Butil, the others hand off to a page on localhost."),
        new(BitIconName.Phone, "Blazor Hybrid runs the ceremony in a browser outside the WebView, through a local server that needs its session token, and sends ?origin= with every WebAuthn call."),
        new(BitIconName.Add, "Turning it on needs elevated access; options wait 3 minutes, by user id; ExcludeCredentials stays empty on purpose."),
        new(BitIconName.Signin, "Signing in keeps options by challenge, checks signature, counter and user handle, then ends in the same one-time-code sign-in as every other path."),
        new(BitIconName.Shield, "A passkey can stand in for the elevated-access code, only for its own user, once per answer."),
        new(BitIconName.Settings, "The relying party comes from GetWebAppUrl on every request, in a scoped Fido2Configuration; AddFido2's setup is empty."),
        new(BitIconName.Lock, "The apps' passkeys belong to localhost; bind them to your domain when that matters.")
    ];
}
