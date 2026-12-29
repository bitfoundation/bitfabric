# Profile and privacy

## Purpose

What users keep about themselves, and what they control about their data. In Settings, the Profile section edits their name and picture, the Account section changes their email, phone number or password and deletes the account, and the Privacy section downloads a copy of everything the app holds about them and, where the project has something to ask, keeps their consent choices. The terms page says what the app holds, why, for how long and who else receives it. A feature that stores something about a user joins the export and the account deletion through one list, not a mechanism of its own.

## Requirements

- **Profile** (`/settings/profile`): full name (required), birth date (never in the future), gender (male, female, other) and a picture. Birth date and gender are asked only while their switch on the App settings page is on (`app-settings.md`); with it off, what a user saved before stays. The picture is a JPEG, PNG, WebP, GIF, AVIF or BMP of up to 10 MB and at least 256 x 256, which the user crops and rotates in the image editor first or keeps as it is, and can remove. The app stores it upright, at full size and as a copy of at most 256 x 256 for beside the name, without its location and camera data, and serves it to anyone who has the user's id.
  - Acceptance: a picture that is too small, isn't a picture, or is an SVG or a TIFF is refused with a reason, and the picture the user had stays. A new picture replaces the old one rather than being added beside it. `/pages/settings?sw-section=profile&data=loading` shows placeholders where the picture and the fields go.
<!--#if (signalR == true)-->
- **A profile change reaches the user's other devices at once**: a new name or picture shows in the header of every other signed-in device, without a reload.
<!--#endif-->
- **Changing the email or phone number takes two proofs** (Account section): a step-up code sent to what the account already holds (elevated access, `sessions.md`), then a code sent to the new email or number. The email also carries a link that opens the Email tab and finishes the change. A code lives 2 minutes (`Identity:EmailTokenLifetime`, `Identity:PhoneNumberTokenLifetime`), and another can't be asked for sooner. An email or number another account holds is refused.
  - Acceptance: a wrong code counts against the account like a wrong password. Once the change goes through, the new email or number is confirmed and signs the user in, and every other session of the account ends at once, this one at its next refresh (`sessions.md`). In `/pages/settings?sw-section=account&sw-confirm=ask`, submitting a new email first asks for the step-up code.
- **Changing the password** takes the current one, and a wrong one counts toward lockout. A user with no password yet, such as one who signed up with a code, sets one through Forgot password (`sign-in.md`), which the Password tab links to. A new password ends every other session at once, and this one at its next refresh.
  - Acceptance: after a change, the old password is refused at sign-in and the new one signs in.
- **Deleting the account** (Account section) asks for confirmation and elevated access, then erases the account and everything held under it, and signs out this device and every other one. An admin deleting a user on the Users page goes through the same erasure (`users-and-groups.md`). Messages already queued for delivery and technical logs outlive it until they age out.
  - Acceptance: nothing of the account is left: no account row, session, authenticator key or picture, its stored files included, and none of the rows the other personal data sources hold. A stored file that can't be removed once the rows are gone is logged as critical with its path, to be deleted by hand.
- **Exporting personal data** (Privacy section) asks for elevated access, then downloads a zip: a `data.json` with one section per store the app keeps the user's data in, each saying why it is kept, for how long, who else receives it and whether deleting the account removes it, and the user's files beside it. No credential is in it: no password hash, security stamp, two-factor secret, passkey key or push encryption key. An admin downloads the same file for a user from the Users page.
  - Acceptance: without the step-up code the download is refused. With it, the zip is marked not to be cached, holds the user's picture and the apps they authorized (`connected-apps.md`), and none of their credentials.
- **Every store of personal data is an `IPersonalDataSource`.** A feature that stores something about a user registers one, saying what it holds, why, for how long and how account deletion reaches it. The export and the erasure both read that list, so a store missing from it is missing from both. The terms page's lists of what is held and who receives it change with it.
<!--#if (appInsights == true || ads == true)-->
- **Consent, per purpose, for what the app doesn't need to work** (`ConsentCategory`, the ones the project can ask about in `ConsentService.AskableCategories`). Nothing is granted until the user answers. Until then, a banner at the bottom of the app, which doesn't block it, offers Accept and Reject as equal one-press answers, and a link to the Privacy section, where a toggle per purpose changes the answer at any time. The answers are kept on the device. Signing in, remembering the language and appearance, and error reports happen either way, and error reports carry no identifier of the device.
<!--#if (appInsights == true)-->
  - Acceptance: with Analytics refused, nothing on the device recognizes it between visits and no page view leaves it; granted, both happen; withdrawn, the identifiers written while it stood are removed.
<!--#endif-->
<!--#if (ads == true)-->
  - Acceptance: the advertising script loads nothing until Advertising is granted, and agreeing to it to watch an ad in Upgrade account sets the same toggle (`ads.md`).
<!--#endif-->
<!--#else-->
- **No consent banner.** None of the project's options needs the user's consent, so nothing asks for it and the Privacy section holds only the export.
<!--#endif-->
- **The terms page** (`/terms`, and `/privacy-policy` for the same page) holds the privacy notice and the end-user license agreement: who is responsible for the data (the `Company` setting in Shared's `appsettings.json`, whose sample values the server refuses outside Development), what the app holds, why and for how long, who else receives it, what it stores on the device, and the user's rights, each pointing to the Settings section that carries it out. Its lists follow the options the project was made with, and it reads in English in every language of the app.

## Decisions

- **Two proofs for a new email or phone number.** With only a code sent to the new address, someone holding a stolen access token picks an address of their own, and every way back into the account (password reset, magic link, one-time code) then points at them. The step-up code is asked before the code to the new address is sent, so following the emailed link doesn't ask for it again.
- **A new email, phone number or password signs every session out.** Otherwise changing the account's way back in leaves every other session alive.
- **The export takes the same gate as deleting the account**: a full copy of an identity is worth as much to a stolen token as deleting it. It is rate limited, for the reason GDPR Article 12(5) exists.
- **One list of stores for both the export and the deletion.** GDPR Articles 15, 20 and 17 name the same stores, so they are answered from one list rather than two that agree by habit, and a feature with personal data and no source is a visible omission in review. The user's own delete and an admin's share one erasure, and an admin's export is the user's own file, so neither can cover a different, and therefore incomplete, set of stores.
<!--#if (multitenant == true)-->
- **Only a global admin exports another user's data.** The file spans every tenant the account belongs to, which would tell a tenant admin about tenants that are none of their business.
<!--#endif-->
- **Stored files go after the rows.** The other way round, a deletion that fails would leave a live account whose picture is gone.
- **No credentials in the export.** Handing them out weakens the account and tells the reader nothing about themselves.
- **The picture keeps only its color profile.** EXIF carries the GPS location and the camera's serial, and the picture is public to whoever has the user's id; without the color profile, a wide-gamut photo looks washed out.
<!--#if (appInsights == true || ads == true)-->
- **Consent by purpose, not by vendor.** A vendor list is only ever the list somebody noticed, which is how a compiled-in SDK gets missed. Error reporting stays outside it, on legitimate interests: behind a toggle it would show only the crashes of users who agreed, so it is minimized instead.
- **A toggle in the Privacy section, besides the banner.** Withdrawing has to be as easy as agreeing (GDPR Article 7(3)), which a banner shown once can't be. Reject weighs as much as Accept, as a refusal buried deeper than the agreement is what supervisory authorities single out.
<!--#else-->
- **No banner while there's nothing to ask.** A banner whose answer changes nothing teaches people to dismiss the one that matters.
<!--#endif-->
- **The terms page isn't translated by the app.** A privacy notice and a license are legal instruments, and a machine translation of one is a different document: translate it with a lawyer, per market, or link to a translated copy.

## Open questions

- The terms page leaves the retention of technical logs unstated. A project states its own before it ships.
- An admin's export of a user's data is recorded only as a warning in the logs. A record of it that deleting the account doesn't erase doesn't exist yet.
- **Can a user remove a birth date or gender they saved while the switch is off?** The profile no longer shows them and the server keeps them, so today only deleting the account removes them.
