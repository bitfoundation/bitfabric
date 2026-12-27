using Boilerplate.Client.Core;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;

namespace Boilerplate.Workbench.Components.Pages.AppPages;

public partial class SignInHost
{
    public const string PageKey = "sign-in";

    /// <summary>How the server answers a password or a request for a code.</summary>
    public const string AnswerSwitch = "answer";
    public const string WrongPassword = "wrong-password";
    public const string LockedOut = "locked";
    public const string NotConfirmed = "not-confirmed";

    public const string OneTapSwitch = "one-tap";
    public const string GoogleWeb = "google-web";
    public const string GoogleAndroid = "google-android";
    public const string AppleIos = "apple-ios";
    public const string NoOneTap = "none";

    public const string ProvidersSwitch = "providers";
    public const string FourProviders = "four";
    public const string EveryProvider = "every";
    public const string GoogleOnly = "google";
    public const string NoProviders = "none";

    public const string PasskeySwitch = "device-passkey";
    public const string PasskeyShown = "yes";
    public const string NoPasskey = "no";

    public const string SurfaceSwitch = "surface";
    public const string PageSurface = "page";
    public const string DialogSurface = "dialog";

    [AutoInject] private ClientCoreSettings settings = default!;
    [AutoInject] private BitModalService modalService = default!;
    [AutoInject] private WorkbenchAccess access = default!;

    private BitModalReference? dialog;
    private string? shownKey;

    private string key = default!;
    private string surface = default!;

    /// <summary>What one of the sign-in page's switches picks in a view's scenario: its default on another page.</summary>
    public static string Pick(WorkbenchScenario scenario, string switchKey)
        => WorkbenchPageCatalog.Find(PageKey)!.Switches.Single(s => s.Key == switchKey).Resolve(scenario).Value;

    /// <summary>The providers the server offers in a view, most used first, as the app lists them.</summary>
    public static string[] Providers(WorkbenchScenario scenario) => Pick(scenario, ProvidersSwitch) switch
    {
        EveryProvider => ["Google", "GitHub", "Apple", "Twitter", "AzureAD", "Facebook", "Keycloak"],
        GoogleOnly => ["Google"],
        NoProviders => [],
        _ => ["Google", "GitHub", "Apple", "AzureAD"]
    };

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var oneTapCase = Pick(Scenario, OneTapSwitch);
        var providers = Pick(Scenario, ProvidersSwitch);
        var passkey = Pick(Scenario, PasskeySwitch);
        surface = Pick(Scenario, SurfaceSwitch);

        // The sign-in panel shows its passkey button when this device holds a passkey of an account.
        access.DevicePasskey = passkey is PasskeyShown;

        // Google's button draws on the web; the native apps' sheet takes its place (See WorkbenchOneTapSignIn).
        settings.GoogleClientId = oneTapCase is GoogleWeb ? WorkbenchOneTapSignIn.PlaceholderGoogleClientId : null;

        // A new page for each pick: the button reads all of this once, as it starts.
        key = $"{oneTapCase} {providers} {passkey} {surface}";
    }

    // The dialog opens the way SignInModalService opens it, in the layout's modal container, over the page.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (shownKey == key)
            return;

        shownKey = key;
        dialog?.Close();
        dialog = null;

        if (surface is DialogSurface)
        {
            dialog = await modalService.Show<SignInModal>(new Dictionary<string, object>
            {
                [nameof(SignInModal.ReturnUrl)] = "/",
                [nameof(SignInModal.OnClose)] = (Action)(() => _ = InvokeAsync(ShowPage))
            }, new BitModalParameters
            {
                AriaLabel = AppLocalizer[nameof(AppStrings.SignIn)],
                Draggable = true,
                DragElementSelector = ".header-stack",
                OnDismiss = EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, ShowPage)
            });
        }
    }

    // A closed dialog leaves the page it opened over, and the switch says so, so the dialog can be picked again.
    private Task ShowPage() => ReportScenario(Scenario.WithSwitch(SurfaceSwitch, null));

    public override async ValueTask DisposeAsync()
    {
        dialog?.Close();
        settings.GoogleClientId = null;
        access.DevicePasskey = null;
        await base.DisposeAsync();
    }
}
