using Fido2NetLib;
using Microsoft.AspNetCore.Mvc.Controllers;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Server.Api.Features.Identity;

namespace Boilerplate.Server.Api.Features.Diagnostic;

/// <summary>
/// The part of <see cref="BitFabricSettingsDto"/> only the api knows: its sign-in and the apps it serves (See
/// MapBitFabricEndpoints). The minimum app versions are the ones <c>GetDeploymentConfiguration</c> reports.
/// </summary>
public static class ApiBitFabricSettings
{
    public static void Add(HttpContext context, BitFabricSettingsDto settings)
    {
        var services = context.RequestServices;
        var apiSettings = services.GetRequiredService<ServerApiSettings>();

        settings.Security.PasskeysEnabled = services.GetService<IFido2>() is not null;
        settings.Security.SignUpOpen = apiSettings.FeatureSwitches.SignUp && IsSignUpOpen(services.GetRequiredService<EndpointDataSource>());

        settings.Apps.MinimumAndroidVersion = apiSettings.GetEnforcedMinimumAppVersion(AppPlatformType.Android);
        settings.Apps.MinimumIosVersion = apiSettings.GetEnforcedMinimumAppVersion(AppPlatformType.Ios);
        settings.Apps.MinimumMacOSVersion = apiSettings.GetEnforcedMinimumAppVersion(AppPlatformType.MacOS);
        settings.Apps.MinimumWindowsVersion = apiSettings.GetEnforcedMinimumAppVersion(AppPlatformType.Windows);
        settings.Apps.MinimumLinuxVersion = apiSettings.GetEnforcedMinimumAppVersion(AppPlatformType.Linux);
        settings.Apps.MinimumWebVersion = apiSettings.GetEnforcedMinimumAppVersion(AppPlatformType.Web);
    }

    /// <summary>Whether IdentityController's SignUp is mapped and takes a caller who isn't signed in.</summary>
    private static bool IsSignUpOpen(EndpointDataSource endpoints)
    {
        return endpoints.Endpoints.Any(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action
                                                   && action.ControllerTypeInfo.AsType() == typeof(IdentityController)
                                                   && action.ActionName == nameof(IdentityController.SignUp)
                                                   && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null);
    }
}
