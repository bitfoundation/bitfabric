namespace Boilerplate.Client.Core.Components.Pages.Identity.Components;

public partial class ExternalIdentityProviders
{
    [Parameter] public bool IsWaiting { get; set; }
    [Parameter] public bool IsInModal { get; set; }
    [Parameter] public EventCallback<string> OnClick { get; set; }

    /// <summary>The providers the server offers, which the page loads for this row and its one-tap button; null while they load.</summary>
    [Parameter] public string[]? Providers { get; set; }

    private async Task HandleGoogle() => await OnClick.InvokeAsync("Google");
    private async Task HandleGitHub() => await OnClick.InvokeAsync("GitHub");
    private async Task HandleTwitter() => await OnClick.InvokeAsync("Twitter");
    private async Task HandleApple() => await OnClick.InvokeAsync("Apple");
    private async Task HandleAzureAD() => await OnClick.InvokeAsync("AzureAD");
    private async Task HandleFacebook() => await OnClick.InvokeAsync("Facebook");
    private async Task HandleKeycloak() => await OnClick.InvokeAsync("Keycloak");
}
