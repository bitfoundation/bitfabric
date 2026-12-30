using System.Reflection;
using Bit.Fabric.Server.Api.Features.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// An api action without a feature of <see cref="AppFeatures"/> or <see cref="AuthPolicies.TENANT_SELECTED"/>
/// answers every signed-in user, and one that is <c>[AllowAnonymous]</c> everybody. Each of them is written down here,
/// so an action that forgot its feature is noticed.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class ApiActionsSayWhoMayCallThemTests
{
    private static readonly string[] openToEverybody =
    [
        "AppSettingsController.GetClientValues",
        "AttachmentController.GetAttachment", "AttachmentController.UploadAiChatImage",
        "ChatbotController.RequestHumanFollowUp", "ChatbotController.StartVoiceCall", "ChatbotController.SynthesizeSpeech", "ChatbotController.TranscribeSpeech",
        "DiagnosticController.PerformDiagnostic", "DiagnosticController.SendTestPushNotification",
        "IdentityController.ConfirmEmail", "IdentityController.ConfirmPhone", "IdentityController.ExternalSignIn", "IdentityController.ExternalSignInCallback",
        "IdentityController.GetExternalSignInUri", "IdentityController.GetPhoneCodeChannels", "IdentityController.GetSupportedExternalAuthSchemes", "IdentityController.GetWebAuthnAssertionOptions",
        "IdentityController.Refresh", "IdentityController.ResetPassword", "IdentityController.RevokeRefreshToken", "IdentityController.SendConfirmEmailToken",
        "IdentityController.SendConfirmPhoneToken", "IdentityController.SendOtp", "IdentityController.SendPhoneCode", "IdentityController.SendResetPasswordToken",
        "IdentityController.SendTwoFactorToken", "IdentityController.SignIn", "IdentityController.SignInWithIdToken", "IdentityController.SignUp",
        "IdentityController.VerifyWebAuthAndSendTwoFactorToken", "IdentityController.VerifyWebAuthAndSignIn", "IdentityController.VerifyWebAuthAssertion",
        "LicenseController.Claim", "LicenseController.Trial",
        "MonitoringClientController.Callback", "MonitoringClientController.Metadata",
        "MonitoringNetworkController.Results", "MonitoringNetworkController.Targets",
        "PublicStatusController.Atom", "PublicStatusController.Badge", "PublicStatusController.Calendar", "PublicStatusController.Embed",
        "PublicStatusController.Follow", "PublicStatusController.Get", "PublicStatusController.GetProfile", "PublicStatusController.Rss",
        "PublicStatusController.SlugOf", "PublicStatusController.Summary", "PublicStatusController.Unfollow",
        "PushNotificationController.Subscribe", "PushNotificationController.TestPushNotificationSetup", "PushNotificationController.Unsubscribe",
        "ReleaseNotesController.GetNotes", "ReleaseNotesController.GetPackageCaps", "ReleaseNotesController.GetStories", "ReleaseNotesController.GetVersions",
        "StatisticsController.GetNugetStats",
        "UserController.DeleteAccessTokenCookie",
    ];

    private static readonly string[] openToEverySignedInUser =
    [
        "AttachmentController.DeleteUserProfileImage", "AttachmentController.UploadUserProfileImage",
        "AuditController.GetMine",
        "LicenseController.GetLicenses", "LicenseController.GetTeams", "LicenseController.Issue",
        "OAuthController.Approve", "OAuthController.Deny", "OAuthController.Review",
        "TenantController.Create", "TenantController.GetCurrentTenant",
        "UserController.ChangeEmail", "UserController.ChangePassword", "UserController.ChangePhoneNumber", "UserController.ChangeUserName",
        "UserController.CreateWebAuthnCredential", "UserController.Delete", "UserController.DeleteWebAuthnCredential", "UserController.ExportPersonalData",
        "UserController.GetCurrentUser", "UserController.GetTenants", "UserController.GetUserSessions", "UserController.GetWebAuthnCredentialOptions",
        "UserController.LeaveTenant", "UserController.RevokeOtherSessions", "UserController.RevokeSession", "UserController.SendChangeEmailToken",
        "UserController.SendChangePhoneNumberToken", "UserController.SendElevatedAccessToken", "UserController.SetNotificationEnabled", "UserController.SignOut",
        "UserController.TwoFactorAuth", "UserController.Update", "UserController.UpdateSession",
    ];

    [TestMethod]
    public void AnApiAction_Should_NameItsFeature_OrBeListedHere()
    {
        var features = typeof(AppFeatures).GetNestedTypes()
            .SelectMany(group => group.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(feature => (string)feature.GetRawConstantValue()!).ToHashSet();

        var actions = typeof(IdentityController).Assembly.GetTypes()
            .Where(type => type.IsAssignableTo(typeof(ControllerBase)) && type.IsAbstract is false)
            .SelectMany(controller => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(action => action.IsDefined(typeof(HttpMethodAttribute), inherit: true))
                .Select(action => (Name: $"{controller.Name}.{action.Name}", Attributes: controller.GetCustomAttributes(inherit: true).Concat(action.GetCustomAttributes(inherit: true)).ToArray())))
            .ToArray();

        var anonymous = actions.Where(action => action.Attributes.OfType<IAllowAnonymous>().Any()).Select(action => action.Name).ToArray();
        var signedIn = actions.Where(action => action.Attributes.OfType<IAllowAnonymous>().Any() is false
            && action.Attributes.OfType<IAuthorizeData>().Any(data => data.Policy is not null && (features.Contains(data.Policy) || data.Policy is AuthPolicies.TENANT_SELECTED)) is false).Select(action => action.Name).ToArray();

        Assert.AreSequenceEqual(openToEverybody.Order(StringComparer.Ordinal), anonymous.Distinct().Order(StringComparer.Ordinal), "Who may call these without signing in?");
        Assert.AreSequenceEqual(openToEverySignedInUser.Order(StringComparer.Ordinal), signedIn.Distinct().Order(StringComparer.Ordinal), "Do these answer every signed-in user on purpose?");
    }
}
