//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Localization;

/// <summary>
/// How the project speaks the user's language, stop by stop, read from the code each stop points at, in the template's
/// conditions of what each part describes.
/// </summary>
public static class LocalizationTourFacts
{
    public static readonly GuideStop Files = new("files", "Resource files", BitIconName.TextDocument, "Resource files: one key, a value per language",
        "Every text the user reads is a key in a .resx file, with one file per language.",
        [
            new GuideText("A `.resx` file is XML: each `<data>` has a key in `name` and the text in `<value>`. The default file holds English; each translation sits beside it as `<Name>.<language>.resx`, with the same keys and its own values. `xml:space=\"preserve\"` keeps the value's spaces, and `{0}`, `{1}` mark where a value is filled in when the app runs."),
            new GuideCode(LocalizationFacts.DefaultFile),
            new GuideCode(LocalizationFacts.PersianFile),
            new GuideVisual(LocalizationVisuals.Keys),
            new GuideText("The key is what ties the languages together, so a key is never renamed in one file alone. A key a language file doesn't have shows the default file's English, and nothing reports it."),
            new GuideText("`AppStrings` is split into files in `src/Shared`, where the client and the server both read them, so a feature's texts sit in its own folder and go with it when it is removed. `ApiStrings` is built the same way from the files in `src/Server/Boilerplate.Server.Api`, and holds what only the server shows, apart from the client's texts:"),
            new GuideTable(["Files", "What they hold"],
            [
                ["`Resources/AppStrings`", "the texts several features share"],
                ["`Resources/DotNetStrings`", ".NET's own texts, translated: the validation messages of `[Required]`, `[EmailAddress]` and the rest"],
                ["`Features/<Feature>/<Feature>Strings`", "one feature's texts: `Features/Identity/IdentityStrings` holds sign-in's, ASP.NET Core Identity's errors included"],
                ["`Resources/BitBlazorUIStrings`", "bit BlazorUI's built-in texts (a dialog's OK and Cancel, the data grid's), set in `AppBitParams`"],
                ["`Features/Identity/Resources/EmailStrings`", "the emails the server sends, part of `ApiStrings`"]
            ]),
            new GuideText("Each family ships English and ten translations: `ar`, `da`, `de`, `es`, `fa`, `fr`, `hi`, `nl`, `sv` and `zh`, two-letter ISO 639-1 language codes. A culture the app supports, such as `fa-IR`, reads its language's file, `fa`."),
            new GuideText("The build merges each language's `AppStrings` files into one and turns the default one into the `AppStrings` class, with a member per key, so code names a key as `nameof(AppStrings.Settings)` whichever file holds it, and a key two files declare fails the build. `ApiStrings` is built the same way, as a class of its own. The classes are regenerated on every build; `dotnet build -t:PrepareResources` in `src/Shared` regenerates `AppStrings` alone."),
            new GuideCode(LocalizationFacts.StronglyTyped)
        ],
        new("missing", "You add Export to AppStrings.resx and nowhere else. What does a Swedish user see?",
        [
            new("key", "The key's name", false, "The key exists in the default file, so its English value is found."),
            new("english", "Export, in English", true, "A key the Swedish file lacks falls back to the default file, silently."),
            new("error", "An error, until AppStrings.sv.resx has it too", false, "Nothing fails: the fallback is what makes a missing translation easy to miss.")
        ]));

    public static readonly GuideStop Localizer = new("localizer", "Localizer", BitIconName.Code, "IStringLocalizer: reading a key in code",
        "Components, pages, controllers and services read texts through IStringLocalizer<AppStrings>, in the current culture.",
        [
            new GuideText("Every component that inherits `AppComponentBase`, and every page through `AppPageBase`, which inherits it, already has a `Localizer`. Nothing to inject:"),
            new GuideCode(LocalizationFacts.ComponentBase),
            new GuideCode(LocalizationFacts.Razor),
            new GuideText("A controller that inherits `AppControllerBase` has one too:"),
            new GuideCode(LocalizationFacts.ControllerBase),
            new GuideText("Anything else asks for it: a service with `[AutoInject]`, a class with a primary constructor through that constructor. Another family takes its own class, as the email templates take `IStringLocalizer<ApiStrings>`."),
            new GuideCode(LocalizationFacts.ServiceInjection),
            new GuideCode(LocalizationFacts.HandlerInjection),
            new GuideCallout(false, "While you build, write the English", $"`.resx` changes aren't hot reloaded and force a full restart. So while you work, `{LocalizationFacts.AgentsFile}` has you, and your AI agent, pass the English text itself, `Localizer[\"Welcome back {{0}}!\", user.GetDisplayName()]`: a text that is no key shows as it is, placeholders filled. Keep `Localizer[nameof(AppStrings.X)]` for keys that exist. Before you push, ask your agent to run the `localize-strings` skill (`{LocalizationFacts.LocalizeStringsSkillFile}`): it moves those texts into `AppStrings.resx`, switches the call sites to `nameof` and fills in the other languages.")
        ],
        new("literal", "You add an Export button while the app runs with hot reload. What do you write?",
        [
            new("key", "A new Export key in AppStrings.resx, and @Localizer[nameof(AppStrings.Export)]", false, "Right when you push, but a .resx change stops hot reload and restarts the app.", IsCode: true),
            new("plain", "Export, as plain text in the markup", false, "Nothing would ever pick it up to translate; the Localizer call is what marks it."),
            new("literal", "@Localizer[\"Export\"]", true, "The English text works at once; localize-strings turns it into a key before you push.", IsCode: true)
        ]));

    public static readonly GuideStop Server = new("server", "Server messages", BitIconName.Server, "Server messages arrive in the user's language",
        "The server reads the user's culture from each request, so the messages it throws are already translated.",
        [
            new GuideText("The client sends its current culture in `Accept-Language` with every call to its own server:"),
            new GuideCode(LocalizationFacts.RequestCulture),
            new GuideText("The server sets its culture from that header for the request, so a `Localizer` there reads the same language. A known exception built from it (`BadRequestException`, `ResourceNotFoundException` and the rest of `KnownException`'s kind, whose message is meant for the user) reaches the client with its message already translated, and the client shows it as it is."),
            new GuideCode(LocalizationFacts.ControllerThrows),
            //#if (module == "Admin")
            new GuideText("Parameters work the same everywhere: `Localizer[key, args]` fills `{0}`, `{1}` of the value. `UserLockedOut` is \"User is locked out. Try again in {0}\", and the time is written by Humanizer in the user's culture too, so the whole sentence is one language:"),
            new GuideCode(LocalizationFacts.ChangePassword),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("`Localizer[key, args]` fills `{0}`, `{1}` of the value. `UserLockedOut` is \"User is locked out. Try again in {0}\", and the time is written by Humanizer in the user's culture, so the whole sentence is one language."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideText("Identity's own errors, like a wrong old password, come from Identity's texts through `AppIdentityErrorDescriber`:"),
            new GuideCode(LocalizationFacts.IdentityErrors),
            new GuideCode(LocalizationFacts.Parameters),
            new GuideList(
                "Always name a key with `nameof()`: a renamed or deleted key is then a build error, refactoring renames it everywhere and IntelliSense offers it. `Localizer[\"Save\"]` names no key the compiler knows: a typo just shows as the text. That's why the English text is only for while you build.",
                "Never join translated pieces: `Localizer[Hello] + \" \" + userName` fixes the word order in code. Put the whole sentence in one key with a placeholder, `Localizer[HelloUser, userName]`.",
                "A translation may move its placeholders: `Delete {0} from {1}?` can read `{1} থেকে {0} মুছবেন?` in Bengali. Keep every number; the order is the language's.",
                "Name a key for what it's for, `CategoryDeleteConfirmation` rather than `Confirm`, so one key isn't stretched over texts that differ in another language.")
        ],
        new("header", "A Persian user's failed save shows the server's message in Persian. Where did the server get the language?",
        [
            new("client", "The client translated the server's English message", false, "The client shows the message as it arrives; it has no key to look up."),
            new("header", "From the Accept-Language header the client adds to each request", true, "RequestHeadersDelegatingHandler sends CurrentUICulture, and the server localizes for it."),
            new("profile", "From the language saved in the user's profile", false, "The request alone decides, so it works signed out too.")
        ]));

    public static readonly GuideStop Dtos = new("dtos", "[DtoResourceType]", BitIconName.Contact, "[DtoResourceType]: a DTO's rules in every language",
        "One attribute on the class tells every rule and label of a DTO which resource file holds its texts.",
        [
            new GuideText("A validation attribute's `ErrorMessage` and a `[Display]`'s `Name` are keys, written with `nameof()`. Without help, each one would also need the resource class:"),
            new GuideCode(LocalizationFacts.Repetitive),
            new GuideText("`[DtoResourceType]` says it once, for the whole class:"),
            new GuideCode(LocalizationFacts.Dto),
            new GuideList(
                "`ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError)` is the message's key, `The {0} field is required.`",
                "`[Display(Name = nameof(AppStrings.Name))]` is the field's name, which fills that `{0}` and labels the field.",
                LocalizationFacts.DtoNote,
                "A property that sets `ErrorMessageResourceType` itself keeps it: the DTO's type is only used where none is set."),
            new GuideText("Both sides read it. The client's forms read it through `AppDataAnnotationsValidator` (next stop). The server's model validation reads it through `StringLocalizerProvider`, which falls back to `AppStrings` for a DTO without it; the client's forms have no such fallback. A request that fails it comes back as a `ResourceValidationException`, field by field, in the user's language:"),
            new GuideCode(LocalizationFacts.ServerValidation),
            new GuideCode(LocalizationFacts.LocalizerProvider),
            new GuideCode(LocalizationFacts.DtoResourceType)
        ],
        new("typo", "You write ErrorMessage = \"RequiredAttribute_ValidatonError\", with a typo. When do you find out?",
        [
            new("runtime", "Only when that rule fails while the app runs", true, "A string is never checked against the keys; nameof() would have made it a build error."),
            new("build", "The build fails", false, "Only nameof(AppStrings.…) is checked when you build; a string compiles as it is."),
            new("translate", "bit translate reports the unknown key", false, "bit translate reads the .resx files, not your C#.")
        ]));

    public static readonly GuideStop Forms = new("forms", "Forms", BitIconName.Edit, "AppDataAnnotationsValidator: forms that speak the language",
        "A Blazor form uses AppDataAnnotationsValidator, which reads [DtoResourceType] and shows the server's errors on their fields.",
        [
            new GuideText("Blazor's `DataAnnotationsValidator` doesn't know `[DtoResourceType]`: it would show a rule's key as its message. `AppDataAnnotationsValidator` (`src/Client/Boilerplate.Client.Core/Components`) takes its place in every form. As a field changes, and when the form is submitted, it:"),
            new GuideList(
                "reads the DTO's `[DtoResourceType]` and looks each rule's message and each field's `[Display]` name up in that resource file, including the other field a `[Compare]` names;",
                "translates the messages an `IValidatableObject`'s `Validate` returns, which are keys too;",
                "shows a server's `ResourceValidationException` under the fields it names, with `DisplayErrors`."),
            new GuideText($"{LocalizationFacts.FormName} puts it inside its `EditForm`, with a `ValidationMessage` under each field:"),
            new GuideCode(LocalizationFacts.Form),
            new GuideText("Some rules only the server can check, against the database. Saving catches the server's `ResourceValidationException` and hands it to the validator:"),
            new GuideCode(LocalizationFacts.FormCode),
            new GuideCode(LocalizationFacts.FieldError),
            new GuideText(LocalizationFacts.FieldErrorNote),
            new GuideText("`DisplayErrors` puts each error under the field it names; an error with no field, named `*`, goes to a snackbar:"),
            new GuideCode(LocalizationFacts.DisplayErrors)
        ],
        new("validator", "A new form uses Blazor's DataAnnotationsValidator. The user leaves a required field empty. What shows?",
        [
            new("english", "The English message, as the resource file falls back", false, "Nothing looks the key up at all; the fallback only happens once a lookup is made."),
            new("nothing", "Nothing: the form submits", false, "The rule still runs; only its message is wrong."),
            new("key", "The key itself: RequiredAttribute_ValidationError", true, "Without the DTO's resource type, the key is taken as the message's text.")
        ]));

    public static readonly GuideStop Translate = new("translate", "bit translate", BitIconName.Translate, "bit translate: an LLM fills in what's missing",
        "Write the English; bit translate adds every key a language file lacks, and keeps what's there.",
        [
            new GuideText("`bit translate`, a command of bit CLI, reads `Bit.ResxTranslator.json` in the current folder or the nearest one above it, compares each default file with its language files, and asks an OpenAI-compatible model to translate the keys a language lacks. It:"),
            new GuideList(
                "never touches a translation that's there: a person's wording stays;",
                "creates a language file that doesn't exist yet;",
                "checks every `{0}`: a translation that drops or renumbers one is asked for once more, then left out, which fails the run;",
                "writes each language file in its default file's order, leaving out a key the default file no longer has."),
            new GuideCode(LocalizationFacts.TranslatorConfig),
            new GuideList(
                "`DefaultLanguage`: the language of the default files, `en`.",
                "`SupportedLanguages`: the languages to translate into, as ISO 639-1 codes.",
                "`ResxPaths`: where the default `.resx` files are, as globs relative to the file's folder; the Workbench's own `WorkbenchStrings` and the landing page's texts are among them.",
                "`OpenAI`: `Model`, `Endpoint` and `ApiKey`. Any OpenAI-compatible endpoint works: OpenAI, Azure AI Foundry (`https://YOUR_AZURE_FOUNDRY.services.ai.azure.com/openai/v1`), Google AI Studio, xAI.",
                "`ChatOptions`, optional: the model's options, such as `\"Temperature\": \"0\"` for steadier wording. A model that refuses a temperature is asked again without it."),
            new GuideCallout(true, "Never commit the API key", "Leave `ApiKey` null and set the `OpenAI__ApiKey` environment variable: `$env:OpenAI__ApiKey = \"...\"` in PowerShell, `set OpenAI__ApiKey=...` in CMD, `export OpenAI__ApiKey=\"...\"` on Linux and macOS. `OpenAI__Endpoint` and `OpenAI__Model` work the same way."),
            new GuideCode(new GuideExcerpt("Run it", $"""
                # nothing to install: straight from NuGet
                {LocalizationFacts.BitCliRun}

                # or, with bit CLI installed as a .NET global tool
                {LocalizationFacts.BitCliInstall}
                bit translate

                bit translate --check          # calls no model; fails when a translation is missing, for CI
                bit translate --dry-run        # lists what would be translated
                bit translate --language fa    # only the languages you name
                """, [2, 6])),
            new GuideText("Run it after you add keys, before a commit with new texts, or when you add a language."),
            new GuideCallout(false, "Only missing keys are translated", "Change the English of a key that exists and its translations stay as they were. Fix them by hand, or delete the key from the language files so the next run translates it again.")
        ],
        new("reword", "You reword the English value of an existing key and run bit translate. What happens to its Persian?",
        [
            new("redone", "It's translated again from the new English", false, "bit translate never overwrites a translation, so a person's wording is safe."),
            new("stays", "It stays as it was, now out of date", true, "Only keys a language file lacks are translated; delete the stale ones to have them redone."),
            new("fails", "The run fails until you update it", false, "It can't tell a reworded value from a translated one.")
        ]));

    public static readonly GuideStop Deploy = new("deploy", "In CD", BitIconName.Rocket, "Translate as you deploy",
        "Commit the languages that matter to you; the CD pipeline fills in the rest before it publishes.",
        [
            new GuideText("You don't have to translate or commit every language. Translate by hand the keys and languages that matter to you, and leave the others missing, or leave a language out of the repository altogether. Every build that publishes runs `bit translate` first, so what ships is complete, and the source stays small."),
            new GuideCode(LocalizationFacts.CdStep),
            new GuideText("The server, Windows, Linux, Android and iOS builds of `.github/workflows/cd-template.yml` each run it, after bit platform's `bit-setup` action installs bit CLI."),
            new GuideCallout(true, "The names must match", "The secret is `OPENAI_APIKEY` (no underscore between API and KEY), and the endpoint is the repository variable `OPENAI_ENDPOINT`. Without a key, `bit translate` only checks, like `--check`, and fails the deploy whenever a `.resx` key is untranslated; leave the secret blank only when every translation is committed.")
        ],
        new("nokey", "You commit only English and Persian and leave OPENAI_APIKEY blank. What does the next deploy do?",
        [
            new("english", "It ships, and Swedish users see English", false, "That's what a missing key does at run time; the CD step won't let it get that far."),
            new("skips", "It skips translating and ships what's committed", false, "Without a key it only checks, and the check fails."),
            new("fails", "It fails at the translate step", true, "With languages missing and no key, bit translate stops the build rather than ship English to them.")
        ]));

    public static readonly GuideStop Url = new("url", "Culture in the URL", BitIconName.Link, "The culture is part of the URL",
        "Every page is served at /{culture}/..., so the address alone says which language a page is in.",
        [
            new GuideText("The app is multilingual while `InvariantGlobalization` is false in `src/Directory.Build.props`. Set to true, or with `-p:InvariantGlobalization=true` on a publish, it speaks English only: the translated `.resx` files are left out of the build, the server resolves no culture and redirects nothing, a culture in a URL leads to the not found page, and the language picker is hidden."),
            new GuideCode(LocalizationFacts.InvariantSwitch),
            new GuideText("Each page answers at its own route and at the same route under a culture, `{culture?}`. `AppPageBase` sends a first segment that isn't a supported culture to the not found page, as the router can't tell `/fa-IR` from `/some-invalid-url` by itself."),
            new GuideCode(LocalizationFacts.Routes),
            new GuideText("For each request, `UseLocalization` asks these in order, and the first that names a supported culture wins; when none does, the default, `en-US`:"),
            new GuideVisual(LocalizationVisuals.Providers),
            new GuideCode(LocalizationFacts.Providers),
            new GuideText("Then `UseCultureUrlRedirection` (Server.Web, before `UseOutputCache`) 302s every Blazor page GET or HEAD whose URL isn't the canonical `/{culture}/...` form onto it: `/about`, `/about?culture=fa-IR` and `/FA-ir/about` all land on `/fa-IR/about`. A URL without a culture goes where the cookie, or else the browser, says; a URL that names one is served in that one, for everyone. The redirect is per caller and `no-store`."),
            new GuideCode(LocalizationFacts.Redirect),
            new GuideList(
                "That's what lets a CDN and the browser cache pre-rendered pages: the address alone tells the languages apart, so no cache varies on a cookie or `Accept-Language` (the Response caching board, `/boards/response-caching`).",
                "The service worker's `?no-prerender` app-shell request is let through, as a service worker may not answer a navigation with a redirect.",
                //#if (module == "Sales")
                "`sitemap.xml` and `products.xml` list only the culture-prefixed URLs, since the bare ones always redirect."
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "`sitemap.xml` lists only the culture-prefixed URLs, since the bare ones always redirect."
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            )
        ],
        new("link", "A visitor whose cookie says fa-IR opens a shared link to /en-US/about. What do they get?",
        [
            new("persian", "The page in Persian, from their cookie", false, "The cookie only decides for a URL without a culture."),
            new("english", "The page in English", true, "The route segment is asked before the cookie: a URL that names a culture wins."),
            new("redirect", "A redirect to /fa-IR/about", false, "/en-US/about is already canonical, so it's served as it is.")
        ]));

    public static readonly GuideStop Switch = new("switch", "Switching", BitIconName.LocaleLanguage, "Changing the language, and adding one",
        "CultureService.ChangeCulture saves the choice and switches in place where it can; a new language goes in four lists.",
        [
            new GuideText("The language picker, in the app's menu and in the header of the sign-in pages, calls `CultureService.ChangeCulture`; so does a link the app follows to a URL in another culture. It saves the choice, in the `.AspNetCore.Culture` cookie on the web and in `IStorageService` in the MAUI, Windows and Linux apps, then switches:"),
            new GuideCode(LocalizationFacts.ChangeCulture),
            new GuideTable(["Where", "How it switches"],
            [
                ["Blazor WebAssembly", "in place, once it has downloaded the language's resources (`_framework/<language>/Boilerplate.Shared.resources`): only the start-up language's are loaded at first. If the download fails, a full reload. A language outside the ICU data the app started with (`icudt_EFIGS`, `icudt_CJK` or `icudt_no_CJK`) is a full reload too, which starts with its data."],
                ["MAUI, Windows and Linux", "in place: the resources ship inside the app."],
                ["Blazor Server", "a full reload of the page."]
            ]),
            new GuideText("The URL stays truthful: a URL that carries a culture gets the new one (`UriExtensions.GetUrlWithCulture`), and a culture-less URL is left alone, for the next full load to localize, through the redirect on Server.Web, or the stored choice and the system's language elsewhere."),
            new GuideText("Blazor WebAssembly standalone, MAUI, Windows and Linux have no server to redirect them, so they pick their culture as they start: from the URL first, then the stored choice, then the browser's or the system's language (`AppClientCoordinator.ConfigureUISetup` for the in-app part)."),
            new GuideCode(LocalizationFacts.StartupCulture),
            new GuideText("A new language goes in five places, which can't share code:"),
            new GuideCode(LocalizationFacts.SupportedCultures),
            new GuideList(
                "`CultureInfoManager.SupportedCultures`, what the app offers. `CreateCultureInfo` is where a culture can be adjusted: `fa-IR` gets the Persian calendar and its own day and month names.",
                "`DataPathPrefixes` in Android's `MainActivity`, in its exact and lowercase forms (`/fa-IR` and `/fa-ir`), so `https://your-app/fa-IR/...` links open in the installed app instead of the browser.",
                "A file in `Platforms/Apple/InfoPlist`, such as `it.strings`, with the iPhone's and the Mac's questions about the camera and the microphone. Without it they and the system's own words in the app, such as Paste, stay in English.",
                "The `cultures` list in Client.Web's `index.html`, which picks the ICU data the browser downloads at start; `SupportedCulturesInMainActivityTests` checks it.",
                "`SupportedLanguages` in `Bit.ResxTranslator.json`, so `bit translate` fills in its files, here and in the CD.")
        ],
        new("android", "You add pt-BR to SupportedCultures and pt to Bit.ResxTranslator.json. Android users' /pt-BR/ links open in the browser. Why?",
        [
            new("route", "The pages need a pt-BR route of their own", false, "{culture?} already matches any supported culture."),
            new("files", "AppStrings.pt.resx hasn't been committed", false, "A missing translation shows English; it doesn't change where a link opens."),
            new("prefixes", "MainActivity's DataPathPrefixes don't list /pt-BR and /pt-br", true, "Android hands only the paths it lists to the app; the rest stay in the browser.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Files, Localizer, Server, Dtos, Forms, Translate, Deploy, Url, Switch];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.TextDocument, "A text is a key in AppStrings.resx, or in its feature's <Feature>Strings.resx; each language has the same keys in its <language>.resx, and a missing one falls back to English."),
        new(BitIconName.Code, "Read it with Localizer[nameof(AppStrings.Key)], with parameters for anything filled in; write the English while you build, and localize-strings moves it."),
        new(BitIconName.Server, "The server localizes from the request's Accept-Language, so its messages arrive translated."),
        new(BitIconName.Contact, "[DtoResourceType] on a DTO makes its rules and labels resource keys, on the client and the server."),
        new(BitIconName.Edit, "Forms use AppDataAnnotationsValidator, and DisplayErrors puts the server's errors on their fields."),
        new(BitIconName.Translate, "bit translate fills in missing keys with an LLM and keeps the rest; the CD runs it with OPENAI_APIKEY."),
        new(BitIconName.Link, "Pages live at /{culture}/...: query, route, cookie, then browser decide, and a bare URL is redirected."),
        new(BitIconName.LocaleLanguage, "A new language goes in SupportedCultures, MainActivity's DataPathPrefixes, Platforms/Apple/InfoPlist, index.html's cultures and SupportedLanguages.")
    ];
}
