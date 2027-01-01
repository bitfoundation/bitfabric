# Languages and time zones

## Purpose

The app speaks to each user in their own language, in its direction, with dates in their calendar and time zone. Users pick a language and a time zone in the app menu; the server answers in the same language. Every text a user reads is a key in a `.resx` file with a value per language, so a new text is a key, never a hard-coded string or a table of translations.

## Requirements

- **The languages**, in `CultureInfoManager.SupportedCultures`: English (US, the default, and UK), Dutch, Persian, Swedish, Hindi, Chinese, Spanish, French, Arabic, German and Danish. Each text file ships English and the ten translations (`ar`, `da`, `de`, `es`, `fa`, `fr`, `hi`, `nl`, `sv`, `zh`): the `AppStrings` files in `src/Shared` (the shared texts in `Resources/AppStrings`, .NET's own, such as the validation messages, in `Resources/DotNetStrings`, bit BlazorUI's in `Resources/BitBlazorUIStrings`, each feature's own in `Features/<Feature>/<Feature>Strings`), and the `ApiStrings` files in `src/Server/Boilerplate.Server.Api` (the emails' in `Features/Identity/Resources/EmailStrings`). A text missing from a language shows its English.
  - Acceptance: every language file has every key of its English file, with the same placeholders, and none blank.
- **Right to left.** Arabic and Persian lay the whole app out right to left: the page's `lang` and `dir`, the components and the arrows follow the language.
- **Calendars and formats** follow the language. Persian shows dates in the Persian calendar with its own month and day names; `CultureInfoManager.CreateCultureInfo` is where a language's formats are adjusted.
<!--#if (module == "Admin" || module == "Sales")-->
  - Acceptance: a price keeps its amount and currency in every language; the language formats only the number.
<!--#endif-->
- **Picking a language**, in the app menu and in the header of the sign-in pages, switches the app in place where it can and is kept: in a cookie on the web, for 30 days from the last visit, and in the app's storage in the Android, iOS, macOS and Windows apps, which start in it, else in the closest language to the device's. A link in another language opens in its own and leaves the picked one as it is; only a visitor who has none yet keeps the link's.
  - Acceptance: a language picked on the sign-in page stays after signing in or up, whatever language the address the user came from names.
  - Acceptance: after a link in another language, an address without one opens in the picked language.
- **Which language a web page opens in.** Every page is served at `/{culture}/...`. An address without one is redirected to the language picked before, else the closest to the browser's, else English (US). An address that names a supported language is served in it for everyone; one that names something else is the not found page.
  - The closest language is the one asked for, else the first the app has in the same language: a bare `fa`, `de-AT` and `es-MX` get Persian, German and Spanish.
  - Acceptance: a picked right-to-left language shows at once, with its `lang` and `dir`, survives a reload and outranks the browser's on an address that names none; the redirect is never cached; files, the app shell and api calls are never redirected.
  - Acceptance: a Blazor Server page keeps the language it was served in when it turns interactive.
- **The time zone** is picked in the app menu, searchable, and kept on the device. Until one is picked, the device's zone is used. Every date and time on screen is shown in it through `TimeZoneService.ToLocalTime`, and picking another rebuilds the screen.
  - Acceptance: a first visit shows the browser's zone; a zone picked in the menu shows at once and is still picked after a reload.
- **The server answers in the user's language.** The app sends its language with every call, and the server's messages, validation errors, sign-in errors and wait times ("try again in ...") come back translated.
- **Emails** are written in the language of the request that sends them and declare their `lang` and `dir`; their links open the app in the same language, as do those in text messages.
  - Acceptance: every email renders in the reader's language, right to left in Persian.
<!--#if (multitenant == true)-->
  - A tenant invitation is written in the invitee's language, the one their latest session reported, else the inviter's (`tenants.md`).
<!--#endif-->
- **Search engines** index each language's own pages: each page names its address in every language (`hreflang`), with the address without a language as the default, and the sitemap lists the language-prefixed addresses. Each language also gets an entry of its own, so a reader of it in another region, Spanish in Mexico say, gets their language rather than the default.
- **Adding a language** takes five lists that can't share code: `CultureInfoManager.SupportedCultures`, the language paths of the Android app's links (`MainActivity`'s `DataPathPrefixes`, in both casings), the cultures in the web app's `index.html`, `SupportedLanguages` in `Bit.ResxTranslator.json`, and the website's `LandingCultures`, which leaves British English out. Keycloak's `dev-realm.json` lists the languages of its own pages, which no test checks. English is the language without a text file of its own, whichever language is the default.
  - Acceptance: a language in `SupportedCultures` but missing from any of the other four fails a test.
- **Translations.** `bit translate` asks an AI model for every key a language lacks and keeps every translation already there, so a person's wording stays. The deploy runs it before it publishes.
- **One language only.** `InvariantGlobalization` set to true in `src/Directory.Build.props` builds the app in English only: no language picker, no redirect, and a language in an address is the not found page.

## Decisions

- **The language is in the address.** The address alone then tells the languages apart, so pre-rendered pages are cached by the CDN and the browser, one purge of a page clears it in every language, and search engines index each language. No cache varies on a cookie or the browser's language.
- **A link that names a language wins over the visitor's own choice**, so a shared link opens in its language for everyone. The redirect of an address without one is per visitor and never cached, or every later visitor would get the first one's language.
- **Only the app writes the language cookie, never the server**: a `Set-Cookie` keeps a page out of the CDN's cache, and the server can't tell a picked language from the one a link names. Once it runs, the app renews the cookie a visitor has, or saves the page's language for one who has none.
- **In the browser, WebAssembly downloads one language's data as the app starts**, megabytes less on a first visit. Switching to a language outside that data reloads the app, which then starts in it.
- **The time zone is kept on the device, not the account**, so it works the same signed in or out. Dates go through `TimeZoneService`, never the machine's zone: on Blazor Server that is the server's, shared by every visitor.
- **A feature's texts live in its own folder, and the build makes them one class.** `src/Strings.targets` merges every `*Strings.resx` of `Boilerplate.Shared` into one `AppStrings` class and one resource per language, so code reads every text as `nameof(AppStrings.X)` with a single localizer, a project made without a feature has none of its texts, and a key that two files declare fails the build (`STRINGS001`). The validation messages, .NET's own texts translated, are in `Resources/DotNetStrings`, and every DTO's `[DtoResourceType(typeof(AppStrings))]` reads them through `AppStrings`. `Boilerplate.Server.Api` merges its own `*Strings.resx` files into `ApiStrings` the same way, for what only the server shows, such as the emails, and the Workbench merges its own into `WorkbenchStrings`: a page's or a part's texts sit next to it, and `Resources/WorkbenchStrings` has what several parts share and what the page and board catalogs name, which bit's VS Code extension reads from that file. The landing page merges the files of the parts its samples share into `LandingStrings`, while each sample, the gallery and the tour have a class of their own.
- **bit BlazorUI's built-in texts are set in the user's language** through `AppBitParams`, for every component the app uses whose texts a user reads or hears: buttons, empty and loading states, errors and screen reader labels. Labels that read the same in every language, like a color picker's HEX, RGB, R, G and B, keep the library's.
- **Missing translations are filled in as the app deploys.** Commit only what you translate by hand; what ships is complete and the source stays small. Without the `OPENAI_APIKEY` secret, a deploy with translations missing fails rather than ship English to a language.

## Open questions
