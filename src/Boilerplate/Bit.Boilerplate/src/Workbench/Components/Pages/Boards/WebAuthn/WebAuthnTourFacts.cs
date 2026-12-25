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
                ["Android", "fingerprint; face unlock where the phone counts it a strong (Class 3) biometric; the screen lock's PIN, pattern or password"],
                ["iOS", "Touch ID, Face ID, passcode"],
                ["Windows", "Windows Hello: fingerprint, face recognition, PIN"],
                ["macOS", "Touch ID, password"],
                ["Linux", "in the browser, what it offers: a phone nearby, a security key; the Linux app has no passkey"]
            ]),
            new GuideText("Face ID is Apple's. On many Android phones face unlock is only a camera match, which Android doesn't let unlock a passkey: there the prompt asks for the fingerprint or the screen lock."),
            new GuideVisual(WebAuthnVisuals.Map),
            new GuideText("The pages never call WebAuthn themselves: they ask `IWebAuthnService`, which each app implements its own way. The web app calls the browser's WebAuthn api. The Android, iOS, macOS and Windows apps (Blazor Hybrid) call their platform's own passkey api, which shows the same fingerprint, face or PIN prompt over the app (stops 4 and 5). Linux has no such api, so the Linux app offers no passkey. Either way the server's side is the same two controllers, Fido2NetLib and one table."),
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
            new GuideText("Windows has two apps: `Client.Maui` builds for Windows too, and `Client.Windows` is a Windows Forms app; each user runs whichever one you ship. `WebAuthnServiceBase`, in `Client.Core`, holds what every app shares: the `bit-webauthn` list. Each app adds three methods of its own: whether passkeys are there, make one, use one. Options and answers pass through as `JsonElement`, untouched, from the server to the authenticator and back."),
            new GuideTable(["App", "Implementation", "Reaches WebAuthn through", "Available when"], WebAuthnFacts.Implementations),
            new GuideText("The web app's is three one-line calls to bit Butil, which wraps `navigator.credentials.create()` and `get()`:"),
            new GuideCode(WebAuthnFacts.WebService),
            new GuideText("Each app registers its own in its `Program.Services.cs` (`MauiProgram.Services.cs` on MAUI, which the Linux app runs too), as `IWebAuthnService`, so the pages and `AuthManager` never know which one they got. Where `IsWebAuthnAvailable` says no, the Passwordless tab's button is disabled and the sign-in page shows no passkey button; the rest of the app works as before.")
        ],
        new("cleared", "A user cleared the browser's site data. The sign-in page no longer shows the passkey button, though their passkey is still on the server and the device. Why?",
        [
            new("local", "The button shows only when bit-webauthn lists a user, and clearing the data emptied it", true, "The page asks the device's storage, not the server; turning passwordless on again fills it."),
            new("deleted", "Clearing site data deleted the passkey from the device", false, "A platform passkey lives in the device's authenticator, not in the site's storage."),
            new("server", "The server hides the button for a browser it doesn't recognize", false, "The server isn't asked: SignInPanel decides from IsWebAuthnAvailable and the bit-webauthn list.")
        ]));

    public static readonly GuideStop Native = new("native", "The apps", BitIconName.Phone, "The apps ask the platform for the passkey",
        "MAUI's Passkeys on Android, iOS, macOS and Windows; webauthn.dll in the Windows Forms app.",
        [
            new GuideText("WebAuthn can't run inside the apps' WebView: Blazor Hybrid serves the app from an IP-based origin (`0.0.0.1`), and WebAuthn refuses an IP address as a relying party, the domain a passkey belongs to. So the apps don't use the browser's api. Each one asks its platform, as a native app does, and hands it the server's options untouched:"),
            new GuideVisual(WebAuthnVisuals.Native),
            new GuideCode(WebAuthnFacts.MauiService),
            new GuideText("`Passkeys` is .NET MAUI's (`Microsoft.Maui.Authentication`): Android's Credential Manager, Apple's passkeys and Windows Hello behind one call. It takes the options as the server's JSON and gives back the standard WebAuthn answer, so the server can't tell an app's answer from a browser's. Below Android 14, iOS 16 and Windows 10 version 1903, `IsSupported` is false and the app offers no passkey. The macOS app runs only on Mac Catalyst 17 (macOS 14) and later, which all have it."),
            new GuideText("`Client.Windows` calls `webauthn.dll`, the api every browser on Windows calls too. MAUI's `Passkeys` needs a Windows 10 target framework and the Windows App SDK, and both drop Windows 7, where `Client.Windows` still runs. So the app keeps `net11.0-windows`, and asks Windows first whether the dll is there:"),
            new GuideCode(WebAuthnFacts.WindowsService),
            new GuideText("`Microsoft.Windows.CsWin32` writes the P/Invoke for the functions `NativeMethods.txt` lists, at build, from Windows' own metadata, so no signature is written by hand. The service builds the request from the server's options, opens Windows Hello over the app's window, and writes the answer as the same WebAuthn JSON a browser gives."),
            new GuideCode(WebAuthnFacts.NativeMethods),
            new GuideText("A browser writes the client data, what the device signs beside the challenge, itself. Through `webauthn.dll` the app writes it, with the origin Windows and Apple use for an app, `https://<the relying party>`:"),
            new GuideCode(WebAuthnFacts.WindowsClientData)
        ],
        new("windows7", "Why does Client.Windows call webauthn.dll itself, instead of MAUI's Passkeys?",
        [
            new("win7", "MAUI's needs a Windows 10 target and the Windows App SDK, which would drop Windows 7, where the app still runs", true, "Calling the dll keeps net11.0-windows: older Windows runs the app, only without passkeys."),
            new("stronger", "webauthn.dll makes stronger passkeys than MAUI's", false, "Both end in Windows Hello; the passkey is the same."),
            new("nuget", "A Windows Forms app can't reference MAUI's packages at all", false, "The reason is the target framework and the Windows versions it brings, not the kind of app.")
        ]));

    public static readonly GuideStop Domain = new("domain", "Your domain", BitIconName.Globe, "The passkeys belong to your domain",
        "The relying party is the web app's domain, and the domain says which apps may use its passkeys.",
        [
            new GuideText("A passkey belongs to a relying party: a domain. The apps send their `WebAppUrl` in the `X-Origin` header of every call, so the server names the web app's domain as the relying party for the browser and the apps alike (stop 9). The passkey is your domain's, whichever app made it."),
            new GuideText("Android and Apple make or use a passkey for a domain only in an app the domain vouches for, in files the web app serves under `/.well-known`; Windows checks no such file (stop 10). The answer then carries the app's own origin:"),
            new GuideTable(["Platform", "The domain vouches for the app in", "The answer's origin"], WebAuthnFacts.AppOrigins),
            new GuideText("In `assetlinks.json`, `get_login_creds` lets an app use the domain's passkeys, and `handle_all_urls` open its links (the .NET MAUI and Blazor Hybrid board, `/boards/maui-blazor-hybrid`). Of these two statements, from `NativeAppPasskeysTests`, only the first shares the passkeys:"),
            new GuideCode(WebAuthnFacts.AssetLinks),
            new GuideText("The template's files name bit's sample apps for their links only, and share the passkeys with no app. `bit keys android` and `bit pipeline` add your Android app with both relations and your signing key's fingerprint, and `bit pipeline` adds your Apple app here:"),
            new GuideCode(WebAuthnFacts.AppleWebCredentials),
            new GuideText("On iOS and macOS the app names the domain too, in its entitlements, beside its Universal Links. Put your domain in place of `use-your-web-app-url-here.com`, in the Development and Production entitlements of both `Platforms/iOS` and `Platforms/MacCatalyst`:"),
            new GuideCode(WebAuthnFacts.Entitlements),
            new GuideText("The server accepts an answer only when its origin is among those `WebAuthnOrigins` lists: the web app's address, `https://<its host>`, and an Android origin for each fingerprint `assetlinks.json` gives `get_login_creds`. Outside Development a loopback web app address gets none (stop 10):"),
            new GuideCode(WebAuthnFacts.AcceptedOrigins),
            new GuideCallout(true, "The server reads assetlinks.json when it's built", "`Server.Api` embeds the file. A new fingerprint takes a deploy of the server, not only of the web app's files: until then the server refuses the new app's answers."),
            new GuideText("The apps' release builds set `WebAppUrl` to the web app's address, so the relying party is your domain even when the api runs on an address of its own:"),
            new GuideCode(WebAuthnFacts.CdWebAppUrl),
            new GuideCallout(false, "Where to try it", "Windows Hello accepts `localhost`, so the Windows apps try passkeys against the app on your PC. Android and Apple read the domain's files first, so their apps try them only against a domain that serves them, such as your Test environment.")
        ],
        new("new-key", "You sign the Android app with a new key, and from then on turning passwordless on fails on Android. What's missing?",
        [
            new("fingerprint", "The new key's fingerprint in assetlinks.json, deployed with the server", true, "Android checks the served file before it opens the prompt, and the server accepts only the origins of the fingerprints it was built with."),
            new("rpname", "A new RPName in Fido2Configuration", false, "RPName is only the name a prompt may show; the app's signing key is checked against assetlinks.json."),
            new("nothing", "Nothing: Android's passkeys don't depend on the signing key", false, "The app's origin is its signing certificate's hash, and the domain must name it.")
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
                "`ResidentKeyRequirement.Required`: a discoverable passkey, the kind Android's and Apple's credential managers keep and sync. The project still keeps `bit-webauthn`: the sign-in page shows its passkey button only on a device that lists a user, and the server names those users' passkeys as the ones that may answer.",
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
            new GuideText("Disabling asks the device for a signature first, to prove the passkey is there and this user's, then verifies it (`VerifyWebAuthAssertion`, which also drops the options) and deletes the row with `DeleteWebAuthnCredential`, which only finds the calling user's passkeys. The `bit-webauthn` entry goes in `finally`: a cancel, a timeout and a passkey that's gone all throw the same error, and clearing it lets the user enable again."),
            new GuideCode(WebAuthnFacts.Disable),
            new GuideCallout(false, "Try it", "Sign in, open Settings, Account, Passwordless, enable it and sign out: the sign-in page now has a fingerprint button. In the browser, the app has to run on `localhost` or a domain, not an IP address. The Windows apps try it against `localhost` too; the Android and iOS apps need a domain that serves the files of stop 5."),
            new GuideText("`PasskeysTests` does the same in Chromium with a virtual authenticator, as no test can touch a real fingerprint sensor. `NativeAppPasskeysTests` sends the answers the apps send: an Android app's origin from `assetlinks.json` is accepted, another app's is refused, and a Windows or Apple answer, from `https://<the web app's host>`, signs in."),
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
            new GuideText("The Management pages and dangerous actions, like deleting the account or adding a passkey, ask for elevated access first (`ElevatedAccessForm`, in a modal or on the not-authorized page; the Identity board has the whole policy). When this device has a passkey for the user, the form offers it beside the code, and the modal sends a code unasked only when the user has neither an authenticator app nor a passkey."),
            new GuideCode(WebAuthnFacts.ElevateClient),
            new GuideText("The answer goes to the same endpoint the code goes to, `POST api/v1/Identity/Refresh`, as `WebAuthnClientResponse` beside the refresh token. No passkey is made and no session is started: the current session gets a new access token with an `ELEVATED_SESSION` claim, good for `ElevatedAccessExpiration` (30 minutes by default)."),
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
        "The relying party is the web app's domain, worked out on every request within what the server trusts.",
        [
            new GuideText("Fido2NetLib (the `Fido2.AspNet` package) does the cryptography and the checks. It's registered with an empty setup, and its real settings come from a scoped `Fido2Configuration`, built per request, so one server serves its web app and its subdomains:"),
            new GuideCode(WebAuthnFacts.Fido2Registration),
            new GuideCallout(true, "Setting values in AddFido2 changes nothing", "The scoped `Fido2Configuration` is what `IFido2` gets. Change the relying party, the drift tolerance or the name there."),
            new GuideList(
                "`RPID` is the host of `GetWebAppUrl()`: a passkey works only on the host it was made for.",
                "`Origins` are where an answer may come from: the web app's address, `https://<its host>` that Windows and Apple write for an app, and the Android apps' origins (stop 5). An answer from anywhere else is refused, and outside Development so is every answer for a loopback address.",
                "`RPName` is the name some devices show in their prompt; `TimestampDriftTolerance` is in milliseconds."),
            new GuideTable(["Fido2NetLib", "Called by", "Does"], WebAuthnFacts.Fido2Calls),
            new GuideText("`GetWebAppUrl()` decides which origins are allowed, the same check that guards CORS, return urls and links in emails:"),
            new GuideTable(["When", "The web app's address is"], WebAuthnFacts.WebAppAddressRules),
            new GuideText("So outside Development a remote site can't choose the relying party: a caller can only name the web app, its subdomains, a `TrustedOrigins` entry or a loopback address. List the web app's address in `TrustedOrigins` unless `WebAppUrl` is set.")
        ],
        new("setup", "You add RPName = \"My App\" inside AddFido2(options => ...). What changes in the prompt?",
        [
            new("nothing", "Nothing: IFido2 is built from the scoped Fido2Configuration", true, "AddFido2's setup is left empty on purpose; the per-request configuration is the one used."),
            new("both", "Both names show, one per platform", false, "Only one configuration reaches IFido2: the scoped one."),
            new("prompt", "The prompt shows My App from then on", false, "The scoped registration overrides it on every request; change RPName there.")
        ]));

    public static readonly GuideStop Security = new("security", "Security", BitIconName.Lock, "Who can use your domain's passkeys",
        "On Android and Apple, only the apps your domain names; on Windows, any program the user approves, as with every browser.",
        [
            new GuideText("Android's Credential Manager hands your domain's passkeys only to browsers and to the apps whose package and signing key `assetlinks.json` names; Apple's only to the apps `apple-app-site-association` lists. Another app on the phone can't ask for them."),
            new GuideText("Windows checks nothing of the kind: any program on the PC can ask Windows Hello for your domain's passkey, as every browser there does, and gets an answer once the user approves the prompt, which names your domain. Its answer says `https://<your domain>`, like your Windows app's, so the server can't tell them apart, as it can't tell one browser from another."),
            new GuideText("Outside Development the server runs no passkey ceremony for `localhost`: any program on a device can serve a page there, so a loopback web app address gets no origins, and every answer for it is refused."),
            new GuideText("The rest holds everywhere: the private key never leaves the device, user verification is required, and the challenge, the counter and the user handle are checked on every answer.")
        ],
        new("windows", "A program on a user's Windows PC asks Windows Hello for your domain's passkey, and the user approves the prompt. Will the server accept the answer?",
        [
            new("yes", "Yes: Windows lets any program ask, and the answer looks like your app's", true, "The same holds for every browser on the PC; the user's approval of a prompt that names your domain is the guard."),
            new("no-app", "No: the server accepts only Client.Windows's answers", false, "Nothing in the answer says which program asked: Windows writes the same origin for all of them."),
            new("no-check", "No: Windows refuses a program your domain doesn't name", false, "That's Android's and Apple's check; Windows has no file like assetlinks.json.")
        ]));

    public static readonly GuideStop[] Stops = [Map, Data, Device, Native, Domain, Register, SignIn, Elevate, Fido2, Security];

    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Fingerprint, "The device keeps the private key; the server keeps one WebAuthnCredential row per passkey, with its public key and counter."),
        new(BitIconName.Devices3, "Pages call IWebAuthnService; the web app calls the browser through bit Butil, the apps their platform's own passkey api."),
        new(BitIconName.Phone, "Client.Maui uses MAUI's Passkeys, from Android 14, iOS 16, Mac Catalyst 17 and Windows 10 1903; Client.Windows calls webauthn.dll and still runs on Windows 7, without passkeys."),
        new(BitIconName.Globe, "Passkeys belong to the web app's domain; assetlinks.json and apple-app-site-association name the apps that may use them, and the server accepts those apps' origins."),
        new(BitIconName.Add, "Turning it on needs elevated access; the passkey is discoverable; options wait 3 minutes, by user id; ExcludeCredentials stays empty on purpose."),
        new(BitIconName.Signin, "Signing in keeps options by challenge, checks signature, counter and user handle, then ends in the same one-time-code sign-in as every other path."),
        new(BitIconName.Shield, "A passkey can stand in for the elevated-access code, only for its own user, once per answer."),
        new(BitIconName.Settings, "The relying party comes from GetWebAppUrl on every request, which the apps' WebAppUrl sets, in a scoped Fido2Configuration; AddFido2's setup is empty."),
        new(BitIconName.Lock, "On Android and Apple only the apps your domain names use its passkeys; on Windows any program can ask, with the user's approval, as browsers do.")
    ];
}
