//+:cnd:noEmit
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Authorization;
using Boilerplate.Server.Api.Features.Identity;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// An api action without a feature of <see cref="AppFeatures"/> answers every signed-in user, and one that is
/// <c>[AllowAnonymous]</c> everybody. Each of them is written down here, so an action that forgot its feature is noticed.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class ApiActionsSayWhoMayCallThemTests
{
    private static readonly string[] openToEverybody =
    [
        "AppSettingsController.GetClientValues",
        "AttachmentController.GetAttachment",
        //#if (signalR == true)
        "ChatbotController.RequestHumanFollowUp",
        //#endif
        "DiagnosticController.PerformDiagnostic",
        //#if (notification == true)
        "DiagnosticController.SendTestPushNotification",
        //#endif
        "IdentityController.ConfirmEmail", "IdentityController.ConfirmPhone", "IdentityController.ExternalSignIn", "IdentityController.ExternalSignInCallback",
        "IdentityController.GetExternalSignInUri", "IdentityController.GetPhoneCodeChannels", "IdentityController.GetSupportedExternalAuthSchemes", "IdentityController.GetWebAuthnAssertionOptions",
        "IdentityController.Refresh", "IdentityController.ResetPassword", "IdentityController.RevokeRefreshToken", "IdentityController.SendConfirmEmailToken",
        "IdentityController.SendConfirmPhoneToken", "IdentityController.SendOtp", "IdentityController.SendPhoneCode", "IdentityController.SendResetPasswordToken",
        "IdentityController.SendTwoFactorToken", "IdentityController.SignIn", "IdentityController.SignInWithIdToken", "IdentityController.SignUp",
        "IdentityController.VerifyWebAuthAndSendTwoFactorToken", "IdentityController.VerifyWebAuthAndSignIn", "IdentityController.VerifyWebAuthAssertion",
        //#if (module == "Sales")
        "ProductViewController.Get", "ProductViewController.GetCategories", "ProductViewController.GetReviews", "ProductViewController.GetSiblings",
        "ProductViewController.GetSimilar", "ProductViewController.Rate",
        //#endif
        //#if (notification == true)
        "PushNotificationController.Subscribe", "PushNotificationController.TestPushNotificationSetup", "PushNotificationController.Unsubscribe",
        //#endif
        "StatisticsController.GetNugetStats",
        //#if (multitenant == true)
        "TenantController.GetProfile",
        //#endif
        "UserController.DeleteAccessTokenCookie",
    ];

    private static readonly string[] openToEverySignedInUser =
    [
        "AttachmentController.DeleteUserProfileImage", "AttachmentController.UploadUserProfileImage",
        //#if (signalR == true)
        "AttachmentController.UploadAiChatImage",
        //#endif
        "AuditController.GetMine",
        //#if (signalR == true)
        "ChatbotController.StartVoiceCall", "ChatbotController.SynthesizeSpeech", "ChatbotController.TranscribeSpeech",
        //#endif
        "OAuthController.Approve", "OAuthController.Deny", "OAuthController.Review",
        //#if (module == "Sales")
        "ProductViewController.AddReview",
        //#endif
        //#if (multitenant == true)
        "TenantController.Create", "TenantController.GetCurrentTenant",
        //#endif
        "UserController.ChangeEmail", "UserController.ChangePassword", "UserController.ChangePhoneNumber", "UserController.ChangeUserName",
        "UserController.CreateWebAuthnCredential", "UserController.Delete", "UserController.DeleteWebAuthnCredential", "UserController.ExportPersonalData",
        "UserController.GetCurrentUser", "UserController.GetUserSessions", "UserController.GetWebAuthnCredentialOptions", "UserController.RevokeOtherSessions",
        "UserController.RevokeSession", "UserController.SendChangeEmailToken", "UserController.SendChangePhoneNumberToken", "UserController.SendElevatedAccessToken",
        "UserController.SignOut", "UserController.TwoFactorAuth", "UserController.Update", "UserController.UpdateSession",
        //#if (multitenant == true)
        "UserController.GetTenants", "UserController.LeaveTenant",
        //#endif
        //#if (signalR == true || notification == true)
        "UserController.SetNotificationEnabled",
        //#endif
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
            && action.Attributes.OfType<IAuthorizeData>().Any(data => data.Policy is not null && features.Contains(data.Policy)) is false).Select(action => action.Name).ToArray();

        Assert.AreSequenceEqual(openToEverybody.Order(StringComparer.Ordinal), anonymous.Distinct().Order(StringComparer.Ordinal), "Who may call these without signing in?");
        Assert.AreSequenceEqual(openToEverySignedInUser.Order(StringComparer.Ordinal), signedIn.Distinct().Order(StringComparer.Ordinal), "Do these answer every signed-in user on purpose?");
    }
}
