//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.WebAuthn;

/// <summary>A part of the passkey map: its name, the file or package it is, and what it does, in a line.</summary>
public sealed record WebAuthnMapPart(string Name, string Where, string What);

/// <summary>A step of a ceremony: who takes it (an index into its sequence's actors), what happens, and the call or file behind it.</summary>
public sealed record WebAuthnStep(int Actor, string What, string? Code = null, bool IsBranch = false);

/// <summary>A ceremony drawn step by step between its actors.</summary>
public sealed record WebAuthnSequence(string[] Actors, WebAuthnStep[] Steps);

/// <summary>
/// What the WebAuthn and passwordless board shows, read from the code it points at. The excerpts are the project's code,
/// trimmed to the lines a stop is about.
/// </summary>
public static class WebAuthnFacts
{
    public const string UserWebAuthnFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.WebAuthn.cs";
    public const string IdentityWebAuthnFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.WebAuthn.cs";
    public const string IdentityControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.cs";
    public const string CredentialFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Models/WebAuthnCredential.cs";
    public const string CredentialConfigurationFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Configurations/WebAuthnCredentialConfiguration.cs";
    public const string PersonalDataFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityPersonalDataSource.cs";
    public const string ProgramServicesFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string OriginsFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/WebAuthnOrigins.cs";
    public const string HttpRequestExtensionsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/HttpRequestExtensions.cs";
    public const string ServerSharedSettingsFile = "src/Server/Boilerplate.Server.Shared/ServerSharedSettings.cs";
    public const string AssertionRequestFile = "src/Shared/Features/Identity/Dtos/WebAuthnAssertionOptionsRequestDto.cs";
    public const string ServiceContractFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/Contracts/IWebAuthnService.cs";
    public const string ServiceBaseFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/WebAuthnServiceBase.cs";
    public const string WebServiceFile = "src/Client/Boilerplate.Client.Web/Infrastructure/Services/WebAuthnService.cs";
    public const string MauiServiceFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiWebAuthnService.cs";
    public const string WindowsServiceFile = "src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsWebAuthnService.cs";
    public const string NativeMethodsFile = "src/Client/Boilerplate.Client.Windows/NativeMethods.txt";
    public const string AssetLinksFile = "src/Client/Boilerplate.Client.Web/wwwroot/.well-known/assetlinks.json";
    public const string AppleAssociationFile = "src/Client/Boilerplate.Client.Web/wwwroot/.well-known/apple-app-site-association.json";
    public const string EntitlementsFile = "src/Client/Boilerplate.Client.Maui/Platforms/iOS/Entitlements.Production.plist";
    public const string CdFile = ".github/workflows/cd-template.yml";
    public const string PasswordlessTabFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/Account/PasswordlessTab.razor.cs";
    public const string SignInPanelFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Identity/SignIn/SignInPanel.razor.cs";
    public const string ElevatedAccessFormFile = "src/Client/Boilerplate.Client.Core/Components/Common/ElevatedAccessForm.razor.cs";
    public const string AuthManagerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AuthManager.cs";
    public const string UiTestFile = "src/Tests/Features/Identity/PasskeysTests.cs";
    public const string NativeTestFile = "src/Tests/Features/Identity/NativeAppPasskeysTests.cs";

    // ---- The map

    public static readonly WebAuthnMapPart[] UiParts =
    [
        new("SignInPanel", "Client.Core", "the passkey button on the sign-in page"),
        new("PasswordlessTab", "Client.Core", "Settings, Account, Passwordless: turn it on or off"),
        new("ElevatedAccessForm", "Client.Core", "prove it's you before a dangerous action")
    ];

    public static readonly WebAuthnMapPart WebPart = new("WebAuthnService", "Client.Web", "calls the browser's WebAuthn api through bit Butil");

    public static readonly WebAuthnMapPart[] AppParts =
    [
        new("MauiWebAuthnService", "Client.Maui: Android, iOS, macOS, Windows", "hands the options to MAUI's Passkeys, which opens the platform's own prompt"),
        new("WindowsWebAuthnService", "Client.Windows", "calls Windows' webauthn.dll, which opens Windows Hello over the app")
    ];

    public static readonly WebAuthnMapPart[] ServerParts =
    [
        new("UserController.WebAuthn", "signed in", "adds and removes a passkey"),
        new("IdentityController.WebAuthn", "anonymous", "signs in, sends the 2FA code, elevates"),
        new("Fido2NetLib", "the Fido2.AspNet package", "makes challenges, checks signatures"),
        new("WebAuthnCredential", "a table", "one row per passkey: its public key")
    ];

    // ---- What the server keeps

    public static readonly GuideExcerpt Credential = new(CredentialFile, """
        public class WebAuthnCredential
        {
            public required byte[] Id { get; set; }
            public Guid UserId { get; set; }

            [ForeignKey(nameof(UserId))]
            public User? User { get; set; }

            public byte[]? PublicKey { get; set; }

            public uint SignCount { get; set; }

            public AuthenticatorTransport[]? Transports { get; set; }

            public bool IsBackupEligible { get; set; }

            public bool IsBackedUp { get; set; }

            public byte[]? AttestationObject { get; set; }

            public byte[]? AttestationClientDataJson { get; set; }

            public byte[]? UserHandle { get; set; }

            public string? AttestationFormat { get; set; }

            public DateTimeOffset RegDate { get; set; }

            public Guid AaGuid { get; set; }
        }
        """, [3, 4, 9, 11, 13, 15, 17, 23]);

    public static readonly string[][] CredentialColumns =
    [
        ["`Id`", "the credential's id, made by the device; the row's key"],
        ["`UserId`", "whose passkey it is; deleting the user deletes it (cascade)"],
        ["`PublicKey`", "checks every signature; the private key never leaves the device"],
        ["`SignCount`", "the device's counter, which only goes up: a lower one is a replayed or cloned answer"],
        ["`Transports`", "how the device is reached: internal, USB, NFC, BLE"],
        ["`IsBackupEligible`, `IsBackedUp`", "whether the passkey may sync to the user's cloud, and whether it has"],
        ["`UserHandle`", "the user id the passkey was made for, checked again at every sign-in"],
        ["`AttestationObject`, `AttestationClientDataJson`, `AttestationFormat`", "what the device answered when the passkey was made, kept as it came"],
        ["`RegDate`, `AaGuid`", "when it was made, and the model of authenticator that made it"]
    ];

    public static readonly GuideExcerpt LocalUserIds = new(ServiceBaseFile, """
        public abstract partial class WebAuthnServiceBase : IWebAuthnService
        {
            private const string STORE_KEY = "bit-webauthn";

            public abstract ValueTask<bool> IsWebAuthnAvailable();

            public abstract ValueTask<JsonElement> CreateWebAuthnCredential(JsonElement options);

            public abstract ValueTask<JsonElement> GetWebAuthnCredential(JsonElement options);

            public virtual async ValueTask<Guid[]> GetWebAuthnConfiguredUserIds()
            {
                var userIdsAsString = await storageService.GetItem(STORE_KEY);

                if (string.IsNullOrWhiteSpace(userIdsAsString))
                    return [];

                return JsonSerializer.Deserialize(userIdsAsString, jsonSerializerOptions.GetTypeInfo<Guid[]>())!;
            }

            public async ValueTask SetWebAuthnConfiguredUserId(Guid userId)
            {
                var userIds = (await GetWebAuthnConfiguredUserIds())!;

                await storageService.SetItem(STORE_KEY, JsonSerializer.Serialize([.. userIds.Union([userId])], jsonSerializerOptions.GetTypeInfo<Guid[]>()));
            }

            // ... IsWebAuthnConfigured and RemoveWebAuthnConfiguredUserId
        }
        """, [3, 5, 7, 9, 13, 25]);

    public static readonly GuideExcerpt WebService = new(WebServiceFile, """
        public partial class WebAuthnService : WebAuthnServiceBase
        {
            [AutoInject] private Bit.Butil.WebAuthn webAuthn = default!;

            public override async ValueTask<bool> IsWebAuthnAvailable()
            {
                return await webAuthn.IsAvailable();
            }

            public override async ValueTask<JsonElement> CreateWebAuthnCredential(JsonElement options)
            {
                return await webAuthn.CreateCredential<JsonElement, JsonElement>(options);
            }

            public override async ValueTask<JsonElement> GetWebAuthnCredential(JsonElement options)
            {
                return await webAuthn.GetCredential<JsonElement, JsonElement>(options);
            }
        }
        """, [3, 7, 12, 17]);

    public static readonly string[][] Implementations =
    [
        ["Web (`Client.Web`)", "`WebAuthnService`", "the browser's WebAuthn api, through bit Butil", "`webAuthn.IsAvailable()`, the browser's answer"],
        ["Android, iOS, macOS, Windows (`Client.Maui`)", "`MauiWebAuthnService`", "MAUI's `Passkeys`: Android's Credential Manager, Apple's passkeys, Windows Hello", "`Passkeys.IsSupported`: Android 14, iOS 16, Mac Catalyst 17 (macOS 14) and Windows 10 version 1903 or newer"],
        ["Linux (`Client.Linux`)", "`MauiWebAuthnService`, from Client.Maui's files", "none: MAUI's `Passkeys` has no Linux implementation", "never: `Passkeys.IsSupported` is false there"],
        ["Windows (`Client.Windows`)", "`WindowsWebAuthnService`", "Windows' own `webauthn.dll`, called directly", "Windows 10 version 1903 (build 18362) or newer, where `webauthn.dll` answers; the app still runs on older Windows, without passkeys"]
    ];

    // ---- The apps

    public static readonly GuideExcerpt MauiService = new(MauiServiceFile, """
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
        """, [3, 7, 9, 14]);

    public static readonly GuideExcerpt WindowsService = new(WindowsServiceFile, """
        public override async ValueTask<bool> IsWebAuthnAvailable()
        {
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362) is false)
                return false;

            try
            {
                return PInvoke.WebAuthNGetApiVersionNumber() > 0;
            }
            catch (DllNotFoundException)
            {
                return false;
            }
        }

        public override async ValueTask<JsonElement> CreateWebAuthnCredential(JsonElement options)
        {
            var window = (HWND)Application.OpenForms[0]!.Handle;

            return await Task.Run(() => MakeCredential(window, options));
        }
        """, [3, 8, 18, 20]);

    public static readonly GuideExcerpt NativeMethods = new(NativeMethodsFile, """
        WebAuthNGetApiVersionNumber
        WebAuthNAuthenticatorMakeCredential
        WebAuthNAuthenticatorGetAssertion
        WebAuthNFreeCredentialAttestation
        WebAuthNFreeAssertion
        WebAuthNGetErrorName
        """, [2, 3]);

    public static readonly GuideExcerpt WindowsClientData = new(WindowsServiceFile, """
        private static byte[] ClientDataJson(string type, JsonElement options, string rpId)
        {
            return Encoding.UTF8.GetBytes(new JsonObject
            {
                ["type"] = type,
                ["challenge"] = options.GetProperty("challenge").GetString(),
                ["origin"] = $"https://{rpId}",
                ["crossOrigin"] = false,
            }.ToJsonString());
        }
        """, [6, 7]);

    public static readonly WebAuthnSequence Native = new(
        ["App", "Platform", "Your web app", "Server"],
        [
            new(0, "Asks for the options; the app's X-Origin header is its WebAppUrl, so the relying party is the web app's domain", "GET api/v1/User/GetWebAuthnCredentialOptions"),
            new(0, "Hands them, as they came, to the platform", "Passkeys.CreateAsync(options) or WebAuthNAuthenticatorMakeCredential"),
            new(2, "Names the apps that may use its passkeys; Android and Apple read it first, Windows doesn't", "/.well-known/assetlinks.json, /.well-known/apple-app-site-association"),
            new(1, "Shows its fingerprint, face or PIN prompt over the app and makes the key pair"),
            new(1, "Answers with the standard WebAuthn JSON, its client data naming the app's origin", "android:apk-key-hash:..., or https://<your domain>"),
            new(3, "Accepts that origin among the ones WebAuthnOrigins lists, and stores the public key", "PUT api/v1/User/CreateWebAuthnCredential")
        ]);

    // ---- Your domain

    public static readonly GuideExcerpt AssetLinks = new(NativeTestFile, """
        { "relation": [ "delegate_permission/common.handle_all_urls", "delegate_permission/common.get_login_creds" ],
          "target": { "namespace": "android_app", "package_name": "com.example.app", "sha256_cert_fingerprints": [ "01:02:03" ] } },
        { "relation": [ "delegate_permission/common.handle_all_urls" ],
          "target": { "namespace": "android_app", "package_name": "com.example.links", "sha256_cert_fingerprints": [ "04:05:06" ] } },
        """, [1, 2]);

    public static readonly GuideExcerpt AppleWebCredentials = new(AppleAssociationFile, """
        "webcredentials": {
            "apps": []
        },
        """, [1, 2]);

    public static readonly GuideExcerpt Entitlements = new(EntitlementsFile, """
        <key>com.apple.developer.associated-domains</key>
        <array>
            <string>applinks:use-your-web-app-url-here.com</string>
            <string>webcredentials:use-your-web-app-url-here.com</string>
        </array>
        """, [4]);

    public static readonly GuideExcerpt AcceptedOrigins = new(OriginsFile, """
        public static HashSet<string> For(Uri webAppUrl, bool isDevelopment) => webAppUrl.IsLoopback && isDevelopment is false
            ? []
            : [webAppUrl.GetLeftPart(UriPartial.Authority), $"https://{webAppUrl.Host}", .. androidOrigins.Value];

        public static string[] AndroidOrigins(JsonElement statements) => [.. statements.EnumerateArray()
            .Where(statement => statement.TryGetProperty("relation", out var relations)
                                && relations.EnumerateArray().Any(relation => relation.GetString() is "delegate_permission/common.get_login_creds"))
            .Select(statement => statement.TryGetProperty("target", out var target) ? target : default)
            .Where(target => target.ValueKind is JsonValueKind.Object
                             && target.TryGetProperty("namespace", out var targetNamespace) && targetNamespace.GetString() is "android_app"
                             && target.TryGetProperty("sha256_cert_fingerprints", out _))
            .SelectMany(target => target.GetProperty("sha256_cert_fingerprints").EnumerateArray())
            .Select(fingerprint => $"android:apk-key-hash:{Base64Url.EncodeToString(Convert.FromHexString(fingerprint.GetString()!.Replace(":", "")))}")
            .Distinct()];
        """, [1, 2, 3, 7, 10, 13]);

    public static readonly GuideExcerpt CdWebAppUrl = new(CdFile, """
        ServerAddress: ${{ vars.SERVER_API_ADDRESS || vars.SERVER_ADDRESS }}
        WebAppUrl: ${{ vars.SERVER_ADDRESS }}
        """, [2]);

    public static readonly string[][] AppOrigins =
    [
        ["Android", "`assetlinks.json` delegates `get_login_creds` to the app's package and signing certificate", "`android:apk-key-hash:` and the certificate's SHA-256, in base64url"],
        ["iOS, macOS", "`apple-app-site-association` lists `<team id>.<bundle id>` under `webcredentials`; the app's entitlement names the domain", "`https://<your domain>`"],
        ["Windows", "nothing: Windows lets any program on the PC ask for the domain's passkey, as it lets every browser", "`https://<your domain>`, written by the app"],
        ["The browser", "nothing: the page is on the domain", "the page's own origin"]
    ];

    // ---- Turning it on and off

    public static readonly GuideExcerpt CreateOptions = new(UserWebAuthnFile, """
        var fidoUser = new Fido2User
        {
            Id = Encoding.UTF8.GetBytes(userId.ToString()),
            Name = user.DisplayUserName,
            DisplayName = user.DisplayName,
        };

        var authenticatorSelection = new AuthenticatorSelection
        {
            // A passkey Android's and Apple's credential managers keep, and offer without a user name.
            ResidentKey = ResidentKeyRequirement.Required,
            UserVerification = UserVerificationRequirement.Required,
            AuthenticatorAttachment = AuthenticatorAttachment.Platform
        };

        var options = fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = fidoUser,
            ExcludeCredentials = [], //[.. existingKeys],
            AuthenticatorSelection = authenticatorSelection,
            AttestationPreference = AttestationConveyancePreference.None,
        });

        var key = GetWebAuthnCacheKey(userId);
        await cache.SetAsync(key, options,
            options => options.SetDuration(TimeSpan.FromMinutes(3)).SetPriority(CacheItemPriority.NeverRemove),
            cancellationToken);
        """, [3, 11, 12, 13, 19, 24, 26]);

    public static readonly GuideExcerpt CreateCredential = new(UserWebAuthnFile, """
        [HttpPut, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
        public async Task CreateWebAuthnCredential(AuthenticatorAttestationRawResponse attestationResponse, CancellationToken cancellationToken)
        {
            // ...
            var key = GetWebAuthnCacheKey(userId);
            var options = await cache.GetOrSetAsync<CredentialCreateOptions>(key,
                async _ => throw new ResourceNotFoundException().WithData("Reason", "WebAuthn credential options not found."),
                token: cancellationToken);

            var credential = await fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = attestationResponse,
                OriginalOptions = options,
                IsCredentialIdUniqueToUserCallback = IsCredentialIdUniqueToUser
            }, cancellationToken);

            var newCredential = new WebAuthnCredential
            {
                UserId = userId,
                Id = credential.Id,
                PublicKey = credential.PublicKey,
                UserHandle = credential.User.Id,
                SignCount = credential.SignCount,
                // ...
            };

            await DbContext.WebAuthnCredential.AddAsync(newCredential, cancellationToken);

            await cache.RemoveAsync(key, token: cancellationToken);

            await DbContext.SaveChangesAsync(cancellationToken);
        }

        private static string GetWebAuthnCacheKey(Guid userId) => $"WebAuthn_Options_{userId}";
        """, [1, 5, 10, 14, 21, 22, 23, 29, 34]);

    public static readonly GuideExcerpt Enable = new(PasswordlessTabFile, """
        private async Task EnablePasswordless()
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

            var options = await userController.GetWebAuthnCredentialOptions(CurrentCancellationToken);

            JsonElement attestationResponse;
            try
            {
                attestationResponse = (await webAuthnService.CreateWebAuthnCredential(options));
            }
            catch (Exception ex)
            {
                ExceptionHandler.Handle(ex, AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
                return;
            }

            await userController.CreateWebAuthnCredential(attestationResponse, CurrentCancellationToken);

            await webAuthnService.SetWebAuthnConfiguredUserId(User.Id);
            // ...
        }
        """, [3, 5, 10, 18, 20]);

    public static readonly WebAuthnSequence Register = new(
        ["Device", "App", "Server"],
        [
            new(1, "Settings, Account, Passwordless: the user taps Enable passwordless sign-in"),
            new(1, "Raises the session to elevated access first, or asks for a code or a passkey", "AuthManager.TryEnterElevatedAccessMode"),
            new(2, "Makes a challenge and the options, kept 3 minutes under the user's id", "GET api/v1/User/GetWebAuthnCredentialOptions"),
            new(0, "Asks for a fingerprint, face or PIN, and makes a key pair", "CreateWebAuthnCredential(options)"),
            new(2, "Checks the answer against the kept options and stores the public key", "PUT api/v1/User/CreateWebAuthnCredential"),
            new(1, "Remembers on this device that this user has a passkey", "SetWebAuthnConfiguredUserId, key bit-webauthn")
        ]);

    public static readonly GuideExcerpt Disable = new(PasswordlessTabFile, """
        try
        {
            assertion = (await webAuthnService.GetWebAuthnCredential(options));
        }
        catch (Exception ex)
        {
            ExceptionHandler.Handle(ex, ExceptionDisplayKind.None);
            return;
        }
        finally
        {
            await webAuthnService.RemoveWebAuthnConfiguredUserId(User.Id);
            isConfigured = false;
        }

        await identityController.VerifyWebAuthAssertion(assertion, CurrentCancellationToken);

        await userController.DeleteWebAuthnCredential(assertion, CurrentCancellationToken);
        """, [10, 12, 16, 18]);

    // ---- Signing in

    public static readonly GuideExcerpt AssertionOptions = new(IdentityWebAuthnFile, """
        [HttpPost]
        public async Task<AssertionOptions> GetWebAuthnAssertionOptions(WebAuthnAssertionOptionsRequestDto request, CancellationToken cancellationToken)
        {
            var existingKeys = new List<PublicKeyCredentialDescriptor>();

            if (request.UserIds is not null)
            {
                var existingCredentials = await DbContext.WebAuthnCredential.Where(c => request.UserIds.Contains(c.UserId))
                                                                            .OrderByDescending(c => c.RegDate)
                                                                            .Select(c => new { c.Id, c.Transports })
                                                                            .ToArrayAsync(cancellationToken);
                existingKeys.AddRange(existingCredentials.Select(c => new PublicKeyCredentialDescriptor(PublicKeyCredentialType.PublicKey, c.Id, c.Transports)));
            }

            var options = fido2.GetAssertionOptions(new GetAssertionOptionsParams
            {
                AllowedCredentials = existingKeys,
                UserVerification = UserVerificationRequirement.Required,
            });

            await cache.SetAsync(GetAssertionOptionsCacheKey(options.Challenge), options,
                options => options.SetDuration(TimeSpan.FromMinutes(3)).SetPriority(CacheItemPriority.NeverRemove),
                cancellationToken);

            return options;
        }

        private static string GetAssertionOptionsCacheKey(byte[] challenge) => $"WebAuthn_AssertionOptions_{Base64Url.EncodeToString(challenge)}";
        """, [8, 17, 18, 21, 28]);

    public static readonly GuideExcerpt Verify = new(IdentityWebAuthnFile, """
        var response = JsonSerializer.Deserialize(clientResponse.Response.ClientDataJson, jsonSerializerOptions.GetTypeInfo<AuthenticatorResponse>())
                        ?? throw new InvalidOperationException("Invalid client data.");

        var key = GetAssertionOptionsCacheKey(response.Challenge);
        var options = await cache.GetOrSetAsync<AssertionOptions>(key,
            async _ => throw new ResourceNotFoundException().WithData("Reason", "Assertion options not found in cache."),
            token: cancellationToken);

        var credential = (await DbContext.WebAuthnCredential.FirstOrDefaultAsync(c => c.Id == clientResponse.RawId, cancellationToken))
                            ?? throw new ResourceNotFoundException().WithData("Reason", "WebAuthn credential not found.");

        var verifyResult = await fido2.MakeAssertionAsync(new MakeAssertionParams
        {
            AssertionResponse = clientResponse,
            OriginalOptions = options,
            StoredPublicKey = credential.PublicKey!,
            StoredSignatureCounter = credential.SignCount,
            IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(args.CredentialId.SequenceEqual(credential.Id)
                                                                                   && credential.UserHandle is not null
                                                                                   && args.UserHandle.SequenceEqual(credential.UserHandle))
        }, cancellationToken);
        """, [4, 9, 16, 17, 18]);

    public static readonly GuideExcerpt SignIn = new(IdentityWebAuthnFile, """
        [HttpPost, Produces<SignInResponseDto>()]
        public async Task VerifyWebAuthAndSignIn(VerifyWebAuthnAndSignInRequestDto<AuthenticatorAssertionRawResponse> request, CancellationToken cancellationToken)
        {
            var (verifyResult, credential, assertionOptionsCacheKey) = await Verify(request.ClientResponse, cancellationToken);

            var user = await userManager.FindByIdAsync(credential.UserId.ToString())
                        ?? throw new ResourceNotFoundException().WithData("Reason", "User not found.");

            var (otp, _) = await GenerateAutomaticSignInLink(user, null, "WebAuthn");

            var isFinalStep = user.TwoFactorEnabled is false || request.TfaCode is not null;

            if (isFinalStep)
            {
                credential.SignCount = verifyResult.SignCount;
                DbContext.WebAuthnCredential.Update(credential);
                await DbContext.SaveChangesAsync(cancellationToken);
            }

            await SignIn(new() { Otp = otp, TwoFactorCode = request.TfaCode }, user, cancellationToken);

            if (isFinalStep)
            {
                await cache.RemoveAsync(assertionOptionsCacheKey, token: cancellationToken);
            }
        }
        """, [4, 9, 11, 15, 20, 24]);

    public static readonly WebAuthnSequence SignInSteps = new(
        ["Device", "App", "Server"],
        [
            new(1, "Shows the passkey button when this device has a user id under bit-webauthn", "SignInPanel"),
            new(2, "Lists those users' passkeys, makes a challenge, keeps the options 3 minutes under it", "POST api/v1/Identity/GetWebAuthnAssertionOptions"),
            new(0, "The user picks a passkey and unlocks it; the device signs the challenge", "GetWebAuthnCredential(options)"),
            new(2, "Checks the signature, the counter and the user, then signs in with a one-time code it makes", "POST api/v1/Identity/VerifyWebAuthAndSignIn"),
            new(1, "2FA on: asks for the code, or has it sent", "POST api/v1/Identity/VerifyWebAuthAndSendTwoFactorToken", IsBranch: true),
            new(2, "The same answer again, with the code: now the counter is saved and the options dropped", "VerifyWebAuthAndSignIn, with TfaCode", IsBranch: true),
            new(1, "Stores the tokens; the session is a trusted one", "AuthManager.CompleteSignIn")
        ]);

    // ---- Elevated access

    public static readonly GuideExcerpt Elevate = new(IdentityWebAuthnFile, """
        private async Task<DateTimeOffset> ElevateByWebAuthn(User user, JsonElement clientResponse, CancellationToken cancellationToken)
        {
            if (await userManager.IsLockedOutAsync(user))
                throw UserLockedOutException(user);

            var assertion = clientResponse.Deserialize(jsonSerializerOptions.GetTypeInfo<AuthenticatorAssertionRawResponse>())
                            ?? throw new BadRequestException(nameof(AppStrings.InvalidToken)).WithData("Reason", "Invalid WebAuthn client response.");

            var (verifyResult, credential, assertionOptionsCacheKey) = await Verify(assertion, cancellationToken);

            if (credential.UserId != user.Id)
                throw new UnauthorizedException().WithData("Reason", "The WebAuthn credential belongs to another user.");

            credential.SignCount = verifyResult.SignCount;

            await cache.RemoveAsync(assertionOptionsCacheKey, token: cancellationToken);

            return NewElevatedSessionExpiresOn();
        }
        """, [3, 9, 11, 14, 16, 18]);

    public static readonly GuideExcerpt ElevateClient = new(ElevatedAccessFormFile, """
        var options = await identityController.GetWebAuthnAssertionOptions(new() { UserIds = [userId] }, CurrentCancellationToken);

        // ...
        assertion = await webAuthnService.GetWebAuthnCredential(options);
        // ...

        var accessToken = await AuthManager.RefreshToken(requestedBy: nameof(ElevateWithPasskey), webAuthnClientResponse: assertion);
        """, [1, 4, 7]);

    // ---- Fido2 and the relying party

    public static readonly GuideExcerpt Fido2Registration = new(ProgramServicesFile, """
        services.AddFido2(options =>
        {

        });

        services.AddScoped(sp =>
        {
            var webAppUrl = sp.GetRequiredService<IHttpContextAccessor>()
                .HttpContext!.Request.GetWebAppUrl();

            var options = new Fido2Configuration
            {
                RPID = webAppUrl.Host,
                TimestampDriftTolerance = 1000,
                RPName = "Boilerplate WebAuthn",
                Origins = WebAuthnOrigins.For(webAppUrl, env.IsDevelopment()),
                ServerIcon = new Uri(webAppUrl, "images/icons/bit-logo.png").ToString()
            };

            return options;
        });
        """, [1, 6, 9, 13, 16]);

    public static readonly string[][] Fido2Calls =
    [
        ["`RequestNewCredential`", "`GetWebAuthnCredentialOptions`", "the options and challenge to make a passkey"],
        ["`MakeNewCredentialAsync`", "`CreateWebAuthnCredential`", "checks the device's answer and gives the public key"],
        ["`GetAssertionOptions`", "`GetWebAuthnAssertionOptions`", "the options and challenge to use a passkey"],
        ["`MakeAssertionAsync`", "`Verify`, behind sign-in, 2FA and elevation", "checks the signature, the counter and the user"]
    ];

    public static readonly string[][] WebAppAddressRules =
    [
        ["Nothing says where the web app is", "`WebAppUrl` when it's set; otherwise the server's own address, if `TrustedOrigins` vouches for it; otherwise a 400"],
        ["`?origin=` or the `X-Origin` header", "accepted only when it's the server's own address under `WebAppUrl` (or a subdomain of it), a `TrustedOrigins` entry, or a loopback address. The apps send their `WebAppUrl` in `X-Origin` on every call"],
        ["Loopback addresses", "`localhost`, `127.0.0.1`, `0.0.0.0` and `0.0.0.1`, on any port, over `http`, `https` or `app`: `0.0.0.1` is the WebView's own origin, trusted for the app's other calls, though WebAuthn never runs there"],
        ["In Development only", "also sub-domains of `dev.localhost`, the Android emulator's `10.0.2.2`, dev tunnels (`devtunnels.ms`), Codespaces (`github.dev`) and Cloudflare quick tunnels (`trycloudflare.com`)"]
    ];

    public static readonly BoardSource[] Sources =
    [
        new(UserWebAuthnFile),
        new(IdentityWebAuthnFile),
        new(IdentityControllerFile),
        new(CredentialFile),
        new(CredentialConfigurationFile),
        new(PersonalDataFile),
        new(ProgramServicesFile),
        new(OriginsFile),
        new(HttpRequestExtensionsFile),
        new(ServerSharedSettingsFile),
        new(AssertionRequestFile),
        new(ServiceContractFile),
        new(ServiceBaseFile),
        new(WebServiceFile),
        new(MauiServiceFile),
        new(WindowsServiceFile),
        new(NativeMethodsFile),
        new(AssetLinksFile),
        new(AppleAssociationFile),
        new(EntitlementsFile),
        new(CdFile),
        new(PasswordlessTabFile),
        new(SignInPanelFile),
        new(ElevatedAccessFormFile),
        new(AuthManagerFile),
        new(UiTestFile),
        new(NativeTestFile),
        new("Fido2NetLib (fido2-net-lib)", "https://github.com/passwordless-lib/fido2-net-lib"),
        new(".NET MAUI passkeys", "https://learn.microsoft.com/dotnet/maui/platform-integration/communication/passkeys"),
        new("Windows WebAuthn api (webauthn.h)", "https://learn.microsoft.com/windows/win32/api/webauthn/"),
        new("Android: sign in with passkeys, Digital Asset Links", "https://developer.android.com/identity/sign-in/credential-manager"),
        new("Apple: associated domains and webcredentials", "https://developer.apple.com/documentation/xcode/supporting-associated-domains"),
        new("Web Authentication, W3C", "https://www.w3.org/TR/webauthn-3/")
    ];
}
