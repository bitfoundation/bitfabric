namespace Boilerplate.Client.Maui.Infrastructure.Services;

/// <summary>
/// More info at <see cref="IPermissionService"/>
/// <para>
/// The web view is inside a native app, so the platform refuses the capability to the page unless the app itself
/// holds it. Every permission asked for here has to be declared for the platform as well - Android's
/// MainApplication.cs, the Info.plist of iOS and macOS, and Package.appxmanifest on Windows - and a missing
/// declaration is a build-time configuration mistake that MAUI reports by throwing rather than by refusing.
/// macOS also needs its entitlement in Entitlements.Production.plist, which only the published app is signed with.
/// </para>
/// </summary>
public partial class MauiPermissionService : IPermissionService
{
    public async Task<bool> RequestMicrophonePermission()
    {
        //-:cnd:noEmit
#if Linux
        // Linux gives a desktop app the microphone without asking, and what the page asks WebKitGTK for, MauiProgram grants.
        return true;
#else
        // MAUI asks nobody when the app already has it.
        return await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.Microphone>) is PermissionStatus.Granted;
#endif
        //+:cnd:noEmit
    }
}
