namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

/// <summary>
/// What the page says about the template's options (See <see cref="NewProjectTemplateOption"/>), shared by the technical
/// choices and "Super technical", each option by its name in bit new.
/// </summary>
public static class NewProjectOptionTexts
{
    /// <summary>The title of an option, or of one of the sections' own parts.</summary>
    public static string Title(IStringLocalizer localizer, string name) => name switch
    {
        "default" => localizer[nameof(LandingStrings.NewProjectOptionDefault)],
        "builtIn" => localizer[nameof(LandingStrings.NewProjectOptionBuiltIn)],
        "framework" => localizer[nameof(LandingStrings.NewProjectOptionFramework)],
        "api" => localizer[nameof(LandingStrings.NewProjectOptionApi)],
        "filesStorage" => localizer[nameof(LandingStrings.NewProjectOptionFilesStorage)],
        "captcha" => localizer[nameof(LandingStrings.NewProjectOptionCaptcha)],
        "aspire" => "Aspire",
        "redis" => "Redis",
        "cloudflare" => "Cloudflare",
        "brouter" => "bit Brouter",
        "ads" => "Google Ads",
        _ => name
    };

    public static string? Lead(IStringLocalizer localizer, string name) => name switch
    {
        "intro" => localizer[nameof(LandingStrings.NewProjectOptionIntroLead)],
        "builtIn" => localizer[nameof(LandingStrings.NewProjectOptionBuiltInLead)],
        "framework" => localizer[nameof(LandingStrings.NewProjectOptionFrameworkLead)],
        "api" => localizer[nameof(LandingStrings.NewProjectOptionApiLead)],
        "filesStorage" => localizer[nameof(LandingStrings.NewProjectOptionFilesStorageLead)],
        "captcha" => localizer[nameof(LandingStrings.NewProjectOptionCaptchaLead)],
        "aspire" => localizer[nameof(LandingStrings.NewProjectOptionAspireLead)],
        "redis" => localizer[nameof(LandingStrings.NewProjectOptionRedisLead)],
        "cloudflare" => localizer[nameof(LandingStrings.NewProjectOptionCloudflareLead)],
        "brouter" => localizer[nameof(LandingStrings.NewProjectOptionBrouterLead)],
        "ads" => localizer[nameof(LandingStrings.NewProjectOptionAdsLead)],
        _ => (string?)null
    };

    public static string ChoiceText(IStringLocalizer localizer, string name, string value) => (name, value) switch
    {
        ("framework", "net10.0") => "C# .NET 10",
        ("framework", _) => "C# .NET 11",
        ("api", "Integrated") => localizer[nameof(LandingStrings.NewProjectOptionApiIntegrated)],
        ("api", _) => localizer[nameof(LandingStrings.NewProjectOptionApiStandalone)],
        ("filesStorage", "Local") => localizer[nameof(LandingStrings.NewProjectOptionStorageLocal)],
        ("filesStorage", "S3") => localizer[nameof(LandingStrings.NewProjectOptionStorageS3)],
        ("filesStorage", "AzureBlobStorage") => "Azure Blob Storage",
        ("filesStorage", _) => localizer[nameof(LandingStrings.NewProjectOptionStorageOther)],
        ("captcha", "reCaptcha") => "Google reCAPTCHA",
        ("captcha", _) => localizer[nameof(LandingStrings.NewProjectOptionNone)],
        _ => value
    };

    public static string? ChoiceDescription(IStringLocalizer localizer, string name, string? value) => (name, value) switch
    {
        ("framework", "net10.0") => localizer[nameof(LandingStrings.NewProjectOptionNet10Text)],
        ("framework", _) => localizer[nameof(LandingStrings.NewProjectOptionNet11Text)],
        ("api", "Integrated") => localizer[nameof(LandingStrings.NewProjectOptionApiIntegratedText)],
        ("api", _) => localizer[nameof(LandingStrings.NewProjectOptionApiStandaloneText)],
        ("filesStorage", "Local") => localizer[nameof(LandingStrings.NewProjectOptionStorageLocalText)],
        ("filesStorage", "S3") => localizer[nameof(LandingStrings.NewProjectOptionStorageS3Text)],
        ("filesStorage", "AzureBlobStorage") => localizer[nameof(LandingStrings.NewProjectOptionStorageAzureText)],
        ("filesStorage", _) => localizer[nameof(LandingStrings.NewProjectOptionStorageOtherText)],
        ("captcha", "None") => localizer[nameof(LandingStrings.NewProjectOptionCaptchaNoneText)],
        _ => (string?)null
    };
}
