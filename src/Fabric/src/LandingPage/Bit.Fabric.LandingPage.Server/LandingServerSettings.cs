using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;

namespace Bit.Fabric.LandingPage.Server;

public partial class LandingServerSettings
{
    public WebAppRenderOptions WebAppRender { get; set; } = new();

    /// <summary>What the one-line installers at /install.ps1 and /install.sh put on the visitor's computer.</summary>
    [ValidateObjectMembers]
    public InstallOptions Install { get; set; } = new();

    // [mirror] trusted origins - keep in sync with:
    // - src/Server/Bit.Fabric.Server.Shared/ServerSharedSettings.cs
    public string[] TrustedOrigins { get; set; } = [];

    public static string GetTrustedOriginHost(string trustedOrigin)
    {
        var host = trustedOrigin;

        var schemeSeparatorIndex = host.IndexOf("://", StringComparison.Ordinal);
        if (schemeSeparatorIndex >= 0)
            host = host[(schemeSeparatorIndex + 3)..];

        host = host.Split('/')[0];
        host = host.Split(':')[0];

        return host;
    }
}

[OptionsValidator]
public partial class LandingServerSettingsValidator : IValidateOptions<LandingServerSettings>
{
}

// [mirror] WebAppRenderOptions - keep in sync with:
// - src/Server/Bit.Fabric.Server.Web/ServerWebSettings.cs
public partial class WebAppRenderOptions
{
    public BlazorWebAppMode BlazorMode { get; set; } = BlazorWebAppMode.BlazorWebAssembly;

    private BlazorWebAppMode EffectiveBlazorMode
    {
        get
        {
            var mode = BlazorMode;
#if DebugBlazorServer
            mode = BlazorWebAppMode.BlazorServer;
#endif
            return mode;
        }
    }

    public IComponentRenderMode RenderMode => EffectiveBlazorMode switch
    {
        BlazorWebAppMode.BlazorAuto => new InteractiveAutoRenderMode(),
        BlazorWebAppMode.BlazorServer => new InteractiveServerRenderMode(),
        _ => new InteractiveWebAssemblyRenderMode()
    };

    public bool IsWebAssembly => EffectiveBlazorMode is BlazorWebAppMode.BlazorWebAssembly;
}

public enum BlazorWebAppMode
{
    BlazorAuto,
    BlazorServer,
    BlazorWebAssembly
}

public partial class InstallOptions
{
    /// <summary>The .NET SDK channel they install when the computer lacks it, the one the template targets.</summary>
    [Required, RegularExpression(@"^\d+\.\d+$")]
    public string SdkChannel { get; set; } = "11.0";

    /// <summary>The bit CLI version they install; empty for the newest one bit Fabric's release notes list that nuget.org has, a preview as well as a release. It goes into the scripts as it is, so only a version's characters are allowed.</summary>
    [RegularExpression(@"^[0-9A-Za-z.\-]*$")]
    public string? BitCliVersion { get; set; }
}
