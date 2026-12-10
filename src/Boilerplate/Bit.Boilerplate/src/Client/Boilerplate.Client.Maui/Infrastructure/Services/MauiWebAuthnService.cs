//+:cnd:noEmit
//#if (framework == 'net11.0')
using Microsoft.Maui.Authentication;

namespace Boilerplate.Client.Maui.Infrastructure.Services;

/// <summary>
/// The platform's own passkeys: Android's Credential Manager from Android 14, Apple's from iOS 16 and on every Mac the app runs on, and
/// Windows Hello from Windows 10 1903. A passkey belongs to the web app's domain, which lets the app use it through
/// its assetlinks.json and apple-app-site-association, so the same passkey signs in to the site and the app.
/// </summary>
public partial class MauiWebAuthnService : WebAuthnServiceBase
{
    public override async ValueTask<bool> IsWebAuthnAvailable() => Passkeys.IsSupported;

    public override async ValueTask<JsonElement> CreateWebAuthnCredential(JsonElement options)
    {
        var response = await Passkeys.CreateAsync(options.GetRawText());

        return JsonElement.Parse(response.ToString());
    }

    public override async ValueTask<JsonElement> GetWebAuthnCredential(JsonElement options)
    {
        var response = await Passkeys.AssertAsync(options.GetRawText());

        return JsonElement.Parse(response.ToString());
    }
}
//#else
//#if (IsInsideProjectTemplate == true)
/*
//#endif
namespace Boilerplate.Client.Maui.Infrastructure.Services;

/// <summary>
/// MAUI's Passkeys come with .NET 11, so on .NET 10 the app offers no passkey.
/// </summary>
public partial class MauiWebAuthnService : WebAuthnServiceBase
{
    public override async ValueTask<bool> IsWebAuthnAvailable() => false;

    public override ValueTask<JsonElement> CreateWebAuthnCredential(JsonElement options) => throw new NotSupportedException();

    public override ValueTask<JsonElement> GetWebAuthnCredential(JsonElement options) => throw new NotSupportedException();
}
//#if (IsInsideProjectTemplate == true)
*/
//#endif
//#endif
