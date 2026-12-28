namespace Boilerplate.LandingPage.Server.Features.Email.Templates;

public partial class WaitlistConfirmationEmail
{
    [AutoInject] private IStringLocalizer<LandingStrings> L = default!;

    [Parameter] public string SiteName { get; set; } = default!;

    [Parameter] public string AccentColor { get; set; } = "#17171A";

    [Parameter] public LandingCompany Company { get; set; } = default!;

    /// <summary>Null for whoever confirmed before and joins again, whose email says that they are on the list.</summary>
    [Parameter] public Uri? ConfirmUrl { get; set; }

    [Parameter] public Uri UnsubscribeUrl { get; set; } = default!;
}
