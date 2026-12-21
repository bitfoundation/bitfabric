namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

/// <summary>
/// What LandingAssistantPanel asks of <see cref="LandingAssistantChat"/>, which it holds through this, as the app's panel
/// holds its chat through IAppAiChat. On WebAssembly, the first read of a field of the chat's own type has the interpreter
/// resolve the chat's fields, Bit.BlazorUI.AI's types among them, and before their download that fails for the rest of the
/// visit.
/// </summary>
internal interface ILandingAssistantChat
{
    Task SendPrompt(string prompt);

    /// <summary>Starts an evaluation of bit Fabric for the visitor's business with <paramref name="prompt"/>.</summary>
    Task Evaluate(string prompt);

    Task Clear();

    Task OnPanelClosed();
}
