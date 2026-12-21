using Boilerplate.Workbench.Components.Pages.AppPages;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The one-tap sheet of the native apps, which the sign-in page's switch picks for its view, and the one-tap button
/// opens; never opened here. One for the whole Workbench, as the button finds it in a scope of its own, so it reads the
/// view from the circuit whose work runs (See WorkbenchCircuitServices).
/// </summary>
public sealed class WorkbenchOneTapSignIn(WorkbenchCircuitServices circuit) : IOneTapSignInService
{
    /// <summary>Google's button needs a client id to draw; this one only draws it, and signing in with it fails.</summary>
    public const string PlaceholderGoogleClientId = "workbench.apps.googleusercontent.com";

    private string OneTapCase => circuit.Services?.GetService<WorkbenchScenarioState>() is { } state
        ? SignInHost.Pick(state.Scenario, SignInHost.OneTapSwitch)
        : SignInHost.GoogleWeb;

    public string Provider => OneTapCase is SignInHost.AppleIos ? "Apple" : "Google";

    public bool IsSupported => OneTapCase is SignInHost.GoogleAndroid or SignInHost.AppleIos;

    public Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken) => Task.FromResult<(string, string?)?>(null);
}
