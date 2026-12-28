using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Boilerplate.LandingPage.Server.Features.Email.Templates;

namespace Boilerplate.Workbench.Components.Pages.LandingPages;

/// <summary>One of the emails of a landing page's waitlist: the real template of its server, with a sample's values (See WaitlistService).</summary>
public partial class LandingEmailView
{
    private static readonly Uri sampleLink = new("https://example.com/");

    [AutoInject] private IServiceProvider serviceProvider = default!;
    [AutoInject] private ILoggerFactory loggerFactory = default!;
    [AutoInject] private IStringLocalizer<LandingStrings> landingLocalizer = default!;

    [Parameter, EditorRequired] public LandingSite Site { get; set; } = default!;

    /// <summary>The email that says the app is out, rather than the one that asks to confirm the address.</summary>
    [Parameter] public bool IsLaunch { get; set; }

    /// <summary>The email of somebody who confirmed before and joins again, which has nothing to confirm.</summary>
    [Parameter] public bool IsAlreadyJoined { get; set; }

    private string? html;

    protected override async Task OnParametersSetAsync()
    {
        Dictionary<string, object?> parameters = new()
        {
            [nameof(WaitlistConfirmationEmail.SiteName)] = Site.Name,
            [nameof(WaitlistConfirmationEmail.AccentColor)] = Site.AccentColor,
            [nameof(WaitlistConfirmationEmail.Company)] = Site.Company,
            [nameof(WaitlistConfirmationEmail.UnsubscribeUrl)] = sampleLink
        };

        if (IsLaunch)
        {
            parameters[nameof(LaunchAnnouncementEmail.Links)] = Site.Platforms.Select(platform => (landingLocalizer[$"Platform{platform.Platform}"].Value, sampleLink.ToString())).ToArray();
        }
        else if (IsAlreadyJoined is false)
        {
            parameters[nameof(WaitlistConfirmationEmail.ConfirmUrl)] = sampleLink;
        }

        await using var renderer = new HtmlRenderer(serviceProvider, loggerFactory);
        html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync(IsLaunch ? typeof(LaunchAnnouncementEmail) : typeof(WaitlistConfirmationEmail), ParameterView.FromDictionary(parameters))).ToHtmlString());

        await base.OnParametersSetAsync();
    }
}
