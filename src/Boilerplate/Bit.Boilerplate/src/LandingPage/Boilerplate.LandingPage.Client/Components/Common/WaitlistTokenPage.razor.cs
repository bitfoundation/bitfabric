namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class WaitlistTokenPage
{
    [AutoInject] private IWaitlistClient waitlistClient = default!;

    [Parameter, EditorRequired] public LandingSite Site { get; set; } = default!;

    /// <summary>Whether the page confirms or unsubscribes; null reads it from the address.</summary>
    [Parameter] public bool? IsConfirm { get; set; }

    /// <summary>The person's token; null reads it from the address.</summary>
    [Parameter] public string? Token { get; set; }

    [SupplyParameterFromQuery(Name = "token")] public string? QueryToken { get; set; }

    private bool isConfirm;
    private bool isSubmitting;
    private bool isDone;
    private int position;
    private string? token;
    private string? error;
    private bool shouldFocus;
    private ElementReference doneTitle;

    private string Title => isConfirm ? Localizer[nameof(LandingStrings.WaitlistConfirmTitle)] : Localizer[nameof(LandingStrings.WaitlistUnsubscribeTitle)];

    protected override void OnParametersSet()
    {
        isConfirm = IsConfirm ?? NavigationManager.ToAbsoluteUri(NavigationManager.Uri).AbsolutePath.EndsWith("/confirm", StringComparison.OrdinalIgnoreCase);
        token = Token ?? QueryToken;

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (shouldFocus)
        {
            shouldFocus = false;
            await doneTitle.FocusAsync();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private async Task Submit()
    {
        if (string.IsNullOrEmpty(token))
            return;

        isSubmitting = true;
        error = null;

        try
        {
            if (isConfirm)
            {
                position = (await waitlistClient.ConfirmAsync(token, CancellationToken.None)).Position;
            }
            else
            {
                await waitlistClient.UnsubscribeAsync(token, CancellationToken.None);
            }

            isDone = true;
            shouldFocus = true;
        }
        catch (WaitlistException exp)
        {
            error = exp.Message;
        }
        finally
        {
            isSubmitting = false;
        }
    }
}
