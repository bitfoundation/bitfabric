namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Apple's own sign-in sheet of the iPhone app, which the one-tap button opens; never opened here. A service of the
/// server, so the pages draw that button only under Blazor Server.
/// </summary>
public sealed class AppleSheetStandIn : IOneTapSignInService
{
    public string Provider => "Apple";

    public bool IsSupported => true;

    public Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken) => Task.FromResult<(string, string?)?>(null);
}
