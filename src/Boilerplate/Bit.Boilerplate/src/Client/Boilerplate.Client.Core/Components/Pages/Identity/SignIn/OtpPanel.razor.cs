namespace Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

public partial class OtpPanel
{
    [Parameter] public bool IsWaiting { get; set; }

    [Parameter] public SignInRequestDto Model { get; set; } = default!;

    [Parameter] public EventCallback<string?> OnSignIn { get; set; }

    [Parameter] public EventCallback OnResendOtp { get; set; }

    [Parameter] public EventCallback OnStartOver { get; set; }

    /// <summary>A new account's first code confirms its phone, the rest sign in.</summary>
    [Parameter] public PhoneCodePurpose CodePurpose { get; set; }

    /// <summary>Changes with every code texted, so the WhatsApp and Telegram links start over for it.</summary>
    [Parameter] public int CodeSentCount { get; set; }
}
