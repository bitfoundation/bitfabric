namespace Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

public partial class TfaPanel
{
    [Parameter] public bool IsWaiting { get; set; }

    [Parameter] public SignInRequestDto Model { get; set; } = default!;

    [Parameter] public EventCallback OnSendTfaToken { get; set; }
    [Parameter] public EventCallback OnTokenProvided { get; set; }
    [Parameter] public EventCallback OnStartOver { get; set; }

    /// <summary>The number the last code was texted to, when the page knows it: after a password with a phone number.</summary>
    [Parameter] public string? CodeSentToPhoneNumber { get; set; }

    /// <summary>Changes with every code texted, so the WhatsApp and Telegram links start over for it.</summary>
    [Parameter] public int CodeSentCount { get; set; }

    private string? otpCode;
    private string? recoveryCode;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (Model.TwoFactorCode is null)
        {
            otpCode = recoveryCode = null; // A refused code leaves its own field too.
        }
    }

    private void SetOtpCode(string? value)
    {
        otpCode = value;
        SyncTwoFactorCode();
    }

    private void SetRecoveryCode(string? value)
    {
        recoveryCode = value;
        SyncTwoFactorCode();
    }

    /// <summary>
    /// The recovery code wins while it has content, otherwise the authenticator code does. This runs on every
    /// change to either control so that clearing one falls back to the other instead of submitting an empty code.
    /// </summary>
    private void SyncTwoFactorCode()
    {
        Model.TwoFactorCode = string.IsNullOrWhiteSpace(recoveryCode) ? otpCode : recoveryCode;
    }
}
