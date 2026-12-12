namespace Boilerplate.Workbench.Components.Pages.Boards.WebAuthn;

/// <summary>A visual among the WebAuthn guide's text (<see cref="WebAuthnVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class WebAuthnVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private static WebAuthnSequence? SequenceOf(string kind) => kind switch
    {
        WebAuthnVisuals.Native => WebAuthnFacts.Native,
        WebAuthnVisuals.Register => WebAuthnFacts.Register,
        WebAuthnVisuals.SignIn => WebAuthnFacts.SignInSteps,
        _ => null
    };
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class WebAuthnVisuals
{
    /// <summary>The parts from the pages to the table: the web app's and the apps' ways to the device, then the server's.</summary>
    public const string Map = "map";

    /// <summary>An app making a passkey through the platform's own api, step by step.</summary>
    public const string Native = "native";

    /// <summary>Turning passwordless on, step by step.</summary>
    public const string Register = "register";

    /// <summary>Signing in with a passkey, step by step, with 2FA's extra steps.</summary>
    public const string SignIn = "sign-in";
}
