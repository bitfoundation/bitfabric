namespace Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

public partial class SignInModal
{
    [Parameter] public string? ReturnUrl { get; set; }
    [Parameter] public Action? OnClose { get; set; }
    [Parameter] public Action? OnSuccess { get; set; } // The SignInModalService will show this page as a modal dialog, and this action will be invoked when the sign-in is successful.

    [Parameter] public Action<SignInModal>? OnShown { get; set; }

    private SignInPanel signInPanel = default!;

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        OnShown?.Invoke(this);
    }

    /// <summary>From a code's step back to the form. False on the form itself, which has no step to go back to.</summary>
    public bool GoBack() => signInPanel.GoBack();

    private void CloseModal()
    {
        OnClose?.Invoke();
    }
}
