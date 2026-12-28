using System.Diagnostics;
using Bit.Butil;

namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class WaitlistForm
{
    [AutoInject] private IWaitlistClient waitlistClient = default!;
    [AutoInject] private Document document = default!;
    [AutoInject] private SessionStorage sessionStorage = default!;
    [AutoInject] private ILogger<WaitlistForm> logger = default!;

    // Where landing.js keeps what is typed before the form can take it
    private const string DraftKey = "lp-waitlist-email";

    [Parameter, EditorRequired] public LandingSite Site { get; set; } = default!;

    [Parameter] public IReadOnlyList<LandingPlatform>? Platforms { get; set; }

    [Parameter] public bool ShowUpdates { get; set; } = true;

    [Parameter] public string? SubmitText { get; set; }

    [Parameter] public string? Id { get; set; }

    [Parameter] public string? Class { get; set; }

    [SupplyParameterFromQuery(Name = "utm_source")] public string? UtmSource { get; set; }

    [SupplyParameterFromQuery(Name = "utm_medium")] public string? UtmMedium { get; set; }

    [SupplyParameterFromQuery(Name = "utm_campaign")] public string? UtmCampaign { get; set; }

    private string? email;
    private string? website;
    private bool hasDraft;
    private (string? Source, string? Medium, string? Campaign) campaign;
    private bool wantsUpdates;
    private bool isSubmitting;
    private string? error;
    private bool isEmailInvalid;
    private bool isDone;
    private bool shouldFocus;
    private ElementReference doneTitle;
    private List<LandingPlatform> offeredPlatforms = [];
    private readonly HashSet<LandingPlatform> selectedPlatforms = [];
    private readonly Stopwatch stopwatch = new();

    protected override void OnInitialized()
    {
        // Read as the form starts, since the page's own buttons lead to its sections without the query
        campaign = (UtmSource, UtmMedium, UtmCampaign);

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // A pre-order platform already has its store page, so the waitlist offers only the ones coming soon
        offeredPlatforms = [.. Platforms ?? Site.Platforms.Where(p => p.Status is LandingPlatformStatus.ComingSoon).Select(p => p.Platform)];

        if (selectedPlatforms.Count is 0)
        {
            selectedPlatforms.UnionWith(offeredPlatforms);
        }

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // The fill time counts from when the form can be used; the server turns away one sent too quickly
            stopwatch.Start();

            if (await sessionStorage.GetItem(DraftKey) is { Length: > 0 } draft)
            {
                email ??= draft;
                hasDraft = true;
                StateHasChanged();
            }
        }

        if (shouldFocus)
        {
            shouldFocus = false;
            await doneTitle.FocusAsync();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private void Toggle(LandingPlatform platform, bool selected)
    {
        if (selected)
        {
            selectedPlatforms.Add(platform);
        }
        else
        {
            selectedPlatforms.Remove(platform);
        }
    }

    private async Task Submit()
    {
        if (isSubmitting)
            return;

        error = null;
        isEmailInvalid = string.IsNullOrWhiteSpace(email) || email.Contains('@') is false;

        if (isEmailInvalid)
        {
            error = Localizer[nameof(LandingStrings.WaitlistInvalidEmail)];
            return;
        }

        isSubmitting = true;

        try
        {
            await waitlistClient.JoinAsync(new()
            {
                Site = Site.Key,
                Email = email!.Trim(),
                Platforms = [.. selectedPlatforms.Select(p => p.ToString())],
                WantsUpdates = wantsUpdates,
                Culture = CurrentCulture.Name,
                Source = campaign.Source,
                Medium = campaign.Medium,
                Campaign = campaign.Campaign,
                Referrer = await document.GetReferrer(),
                Website = website,
                // A draft was typed before the form came alive, so its time isn't on the stopwatch
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds + (hasDraft ? 2_000 : 0)
            }, CancellationToken.None);

            await sessionStorage.RemoveItem(DraftKey);

            // The heading takes the focus, as the button that had it is gone and a screen reader would say nothing. Set last,
            // so the render right after it is the one that brings the heading
            isDone = true;
            shouldFocus = true;
        }
        catch (WaitlistException exp)
        {
            error = exp.Message;
        }
        catch (Exception exp)
        {
            // The mail server is down, or the like: the page and the typed address stay
            LogJoinFailed(logger, exp, Site.Key);
            error = Localizer[nameof(LandingStrings.WaitlistFailed)];
        }
        finally
        {
            isSubmitting = false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A sign-up for {Site} failed")]
    private static partial void LogJoinFailed(ILogger logger, Exception exception, string site);
}
