//+:cnd:noEmit

namespace Boilerplate.Shared.Features.Identity;

/// <summary>
/// https://devblogs.microsoft.com/dotnet/try-the-new-system-text-json-source-generator/
/// </summary>
[JsonSourceGenerationOptions(
  AllowTrailingCommas = true,
  PropertyNameCaseInsensitive = true,
  GenerationMode = JsonSourceGenerationMode.Default,
  PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase
)]
[JsonSerializable(typeof(UserDto))]
[JsonSerializable(typeof(IdentityRequestDto))]
[JsonSerializable(typeof(SignInRequestDto))]
[JsonSerializable(typeof(SignInResponseDto))]
[JsonSerializable(typeof(TokenResponseDto))]
[JsonSerializable(typeof(RefreshTokenRequestDto))]
[JsonSerializable(typeof(SignUpRequestDto))]
[JsonSerializable(typeof(EditUserRequestDto))]
[JsonSerializable(typeof(SendEmailTokenRequestDto))]
[JsonSerializable(typeof(SendPhoneTokenRequestDto))]
[JsonSerializable(typeof(ConfirmEmailRequestDto))]
[JsonSerializable(typeof(ChangeEmailRequestDto))]
[JsonSerializable(typeof(ChangePasswordRequestDto))]
[JsonSerializable(typeof(ConfirmPhoneRequestDto))]
[JsonSerializable(typeof(ChangePhoneNumberRequestDto))]
[JsonSerializable(typeof(ChangeUserNameRequestDto))]
[JsonSerializable(typeof(SendResetPasswordTokenRequestDto))]
[JsonSerializable(typeof(ResetPasswordRequestDto))]
[JsonSerializable(typeof(TwoFactorAuthRequestDto))]
[JsonSerializable(typeof(TwoFactorAuthResponseDto))]
[JsonSerializable(typeof(ElevatedAccessTokenSentDto))]
[JsonSerializable(typeof(SendPhoneCodeRequestDto))]
[JsonSerializable(typeof(PhoneCodeChannel[]))]
[JsonSerializable(typeof(List<UserSessionDto>))]
[JsonSerializable(typeof(RoleDto))]
[JsonSerializable(typeof(PagedResponse<RoleDto>))]
[JsonSerializable(typeof(PagedResponse<UserDto>))]
[JsonSerializable(typeof(List<DeviceUserSessionDto>))]
[JsonSerializable(typeof(DevicePinLockDto))]
[JsonSerializable(typeof(List<ClaimDto>))]
[JsonSerializable(typeof(UserClaimsDto))]
[JsonSerializable(typeof(UserRoleDto))]
[JsonSerializable(typeof(UpdateUserSessionRequestDto))]
//#if (notification == true || signalR == true)
[JsonSerializable(typeof(SendNotificationToRoleDto))]
//#endif
[JsonSerializable(typeof(VerifyWebAuthnAndSignInRequestDto))]
[JsonSerializable(typeof(IdTokenSignInRequestDto))]
[JsonSerializable(typeof(WebAuthnAssertionOptionsRequestDto))]
public partial class IdentityJsonContext : JsonSerializerContext
{
}
