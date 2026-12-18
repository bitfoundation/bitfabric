using System.Buffers.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Authentication.WebAuthn;

namespace Boilerplate.Client.Windows.Infrastructure.Services;

/// <summary>
/// Windows Hello through webauthn.dll, the api browsers call too, which Windows has from Windows 10 1903. The app keeps
/// running on older Windows without passkeys. A passkey belongs to the web app's domain, so the client data says
/// <c>https://&lt;rp id&gt;</c>, as Windows writes for an app, and the same passkey signs in to the site.
/// The other way is MAUI's <c>Passkeys</c>, whose Windows code ships only for a <c>net11.0-windows10.0.19041.0</c> target
/// framework. That brings the Windows App SDK and its floor of Windows 10 1809, so the app would need a second build to
/// keep running on Windows 7 SP1 to Windows 10 1803. Calling the dll keeps one <c>net11.0-windows</c> build for all of them.
/// </summary>
public partial class WindowsWebAuthnService : WebAuthnServiceBase
{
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

        return await Ceremony(window, options, cancellationId => MakeCredential(window, options, cancellationId));
    }

    public override async ValueTask<JsonElement> GetWebAuthnCredential(JsonElement options)
    {
        var window = (HWND)Application.OpenForms[0]!.Handle;

        return await Ceremony(window, options, cancellationId => GetAssertion(window, options, cancellationId));
    }

    /// <summary>
    /// Windows sometimes opens its prompt behind the app's window, and doesn't always return at the request's timeout or
    /// once the user cancelled the prompt. So while the app's window has the front, Windows' prompt is brought over it, and
    /// at the timeout the ceremony is cancelled; a call Windows still holds after that is left to it.
    /// </summary>
    private static async Task<JsonElement> Ceremony(HWND window, JsonElement options, Func<Guid, JsonElement> ceremony)
    {
        ThrowIfFailed(PInvoke.WebAuthNGetCancellationId(out var cancellationId));

        var call = Task.Run(() => ceremony(cancellationId));
        var elapsed = Stopwatch.StartNew();

        while (call.IsCompleted is false && elapsed.ElapsedMilliseconds < Timeout(options))
        {
            if (PInvoke.GetForegroundWindow() == window && VisiblePrompt() is { IsNull: false } prompt)
            {
                WindowsForeground.BringToFront((nint)prompt);
            }

            await Task.WhenAny(call, Task.Delay(500));
        }

        if (call.IsCompleted is false)
        {
            PInvoke.WebAuthNCancelCurrentOperation(in cancellationId);

            return await call.WaitAsync(TimeSpan.FromSeconds(5));
        }

        return await call;
    }

    private static HWND VisiblePrompt()
    {
        const string promptClass = "Credential Dialog Xaml Host";

        for (var prompt = PInvoke.FindWindowEx(HWND.Null, HWND.Null, promptClass, null); prompt.IsNull is false; prompt = PInvoke.FindWindowEx(HWND.Null, prompt, promptClass, null))
        {
            if (PInvoke.IsWindowVisible(prompt))
                return prompt;
        }

        return HWND.Null;
    }

    private static unsafe JsonElement MakeCredential(HWND window, JsonElement options, Guid cancellationId)
    {
        using var native = new NativeMemory();

        var rp = options.GetProperty("rp");
        var rpId = rp.GetProperty("id").GetString()!;
        var user = options.GetProperty("user");
        var selection = Property(options, "authenticatorSelection");
        var clientDataJson = ClientDataJson("webauthn.create", options, rpId);

        var rpInfo = new WEBAUTHN_RP_ENTITY_INFORMATION
        {
            dwVersion = 1,
            pwszId = native.String(rpId),
            pwszName = native.String(Text(rp, "name") ?? rpId),
        };

        var userId = Base64Url.DecodeFromChars(user.GetProperty("id").GetString());
        var userInfo = new WEBAUTHN_USER_ENTITY_INFORMATION
        {
            dwVersion = 1,
            cbId = (uint)userId.Length,
            pbId = native.Bytes(userId),
            pwszName = native.String(Text(user, "name") ?? ""),
            pwszDisplayName = native.String(Text(user, "displayName") ?? Text(user, "name") ?? ""),
        };

        var algorithms = Property(options, "pubKeyCredParams") is { ValueKind: JsonValueKind.Array } parameters
            ? parameters.EnumerateArray().Select(p => p.GetProperty("alg").GetInt32()).ToArray()
            : [-7, -257];
        var coseParameters = native.Array<WEBAUTHN_COSE_CREDENTIAL_PARAMETER>(algorithms.Length);
        for (var i = 0; i < algorithms.Length; i++)
        {
            coseParameters[i] = new() { dwVersion = 1, pwszCredentialType = native.String("public-key"), lAlg = algorithms[i] };
        }
        var coseParameterList = new WEBAUTHN_COSE_CREDENTIAL_PARAMETERS { cCredentialParameters = (uint)algorithms.Length, pCredentialParameters = coseParameters };

        var clientData = native.ClientData(clientDataJson);

        var makeCredentialOptions = new WEBAUTHN_AUTHENTICATOR_MAKE_CREDENTIAL_OPTIONS
        {
            dwVersion = 3,
            dwTimeoutMilliseconds = Timeout(options),
            CredentialList = native.Credentials(Property(options, "excludeCredentials")),
            pCancellationId = &cancellationId,
            dwAuthenticatorAttachment = Text(selection, "authenticatorAttachment") switch { "platform" => 1u, "cross-platform" => 2u, _ => 0u },
            bRequireResidentKey = Text(selection, "residentKey") is "required" || Property(selection, "requireResidentKey").ValueKind is JsonValueKind.True,
            dwUserVerificationRequirement = UserVerification(Text(selection, "userVerification")),
            dwAttestationConveyancePreference = Text(options, "attestation") switch { "none" => 1u, "indirect" => 2u, "direct" => 3u, _ => 0u },
        };

        ThrowIfFailed(PInvoke.WebAuthNAuthenticatorMakeCredential(window, in rpInfo, in userInfo, in coseParameterList, in clientData, makeCredentialOptions, out var attestation));

        try
        {
            var credentialId = ToBase64Url(attestation->pbCredentialId, attestation->cbCredentialId);

            return Response(credentialId, new()
            {
                ["clientDataJSON"] = Base64Url.EncodeToString(clientDataJson),
                ["attestationObject"] = ToBase64Url(attestation->pbAttestationObject, attestation->cbAttestationObject),
                ["transports"] = new JsonArray("internal"),
            });
        }
        finally
        {
            PInvoke.WebAuthNFreeCredentialAttestation(attestation);
        }
    }

    private static unsafe JsonElement GetAssertion(HWND window, JsonElement options, Guid cancellationId)
    {
        using var native = new NativeMemory();

        var rpId = options.GetProperty("rpId").GetString()!;
        var clientDataJson = ClientDataJson("webauthn.get", options, rpId);
        var clientData = native.ClientData(clientDataJson);

        var getAssertionOptions = new WEBAUTHN_AUTHENTICATOR_GET_ASSERTION_OPTIONS
        {
            dwVersion = 4,
            dwTimeoutMilliseconds = Timeout(options),
            CredentialList = native.Credentials(Property(options, "allowCredentials")),
            dwUserVerificationRequirement = UserVerification(Text(options, "userVerification")),
            pCancellationId = &cancellationId,
        };

        ThrowIfFailed(PInvoke.WebAuthNAuthenticatorGetAssertion(window, rpId, in clientData, getAssertionOptions, out var assertion));

        try
        {
            var credentialId = ToBase64Url(assertion->Credential.pbId, assertion->Credential.cbId);

            return Response(credentialId, new()
            {
                ["clientDataJSON"] = Base64Url.EncodeToString(clientDataJson),
                ["authenticatorData"] = ToBase64Url(assertion->pbAuthenticatorData, assertion->cbAuthenticatorData),
                ["signature"] = ToBase64Url(assertion->pbSignature, assertion->cbSignature),
                ["userHandle"] = assertion->cbUserId > 0 ? ToBase64Url(assertion->pbUserId, assertion->cbUserId) : null,
            });
        }
        finally
        {
            PInvoke.WebAuthNFreeAssertion(assertion);
        }
    }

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

    private static JsonElement Response(string credentialId, JsonObject response)
    {
        return JsonElement.Parse(new JsonObject
        {
            ["id"] = credentialId,
            ["rawId"] = credentialId,
            ["type"] = "public-key",
            ["authenticatorAttachment"] = "platform",
            ["response"] = response,
            ["clientExtensionResults"] = new JsonObject(),
        }.ToJsonString());
    }

    private static uint Timeout(JsonElement options) => Property(options, "timeout") is { ValueKind: JsonValueKind.Number } timeout ? timeout.GetUInt32() : 60_000;

    private static uint UserVerification(string? value) => value switch { "required" => 1u, "preferred" => 2u, "discouraged" => 3u, _ => 0u };

    private static JsonElement Property(JsonElement element, string name) =>
        element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement element, string name) => Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static unsafe string ToBase64Url(byte* bytes, uint length) => Base64Url.EncodeToString(new ReadOnlySpan<byte>(bytes, (int)length));

    private static void ThrowIfFailed(HRESULT result)
    {
        if (result.Failed)
            throw new InvalidOperationException($"Windows Hello failed: {PInvoke.WebAuthNGetErrorName(result)} ({result})");
    }

    /// <summary>The unmanaged copies a ceremony's structures point to, freed once its synchronous call returns.</summary>
    private sealed unsafe class NativeMemory : IDisposable
    {
        private readonly List<nint> allocations = [];

        public T* Array<T>(int length) where T : unmanaged
        {
            var pointer = Marshal.AllocHGlobal(sizeof(T) * Math.Max(length, 1));
            allocations.Add(pointer);
            return (T*)pointer;
        }

        public byte* Bytes(byte[] bytes)
        {
            var pointer = Array<byte>(bytes.Length);
            bytes.CopyTo(new Span<byte>(pointer, bytes.Length));
            return pointer;
        }

        public PCWSTR String(string value)
        {
            var pointer = Marshal.StringToHGlobalUni(value);
            allocations.Add(pointer);
            return (char*)pointer;
        }

        public WEBAUTHN_CLIENT_DATA ClientData(byte[] clientDataJson) => new()
        {
            dwVersion = 1,
            cbClientDataJSON = (uint)clientDataJson.Length,
            pbClientDataJSON = Bytes(clientDataJson),
            pwszHashAlgId = String("SHA-256"),
        };

        public WEBAUTHN_CREDENTIALS Credentials(JsonElement descriptors)
        {
            if (descriptors.ValueKind is not JsonValueKind.Array || descriptors.GetArrayLength() is 0)
                return default;

            var ids = descriptors.EnumerateArray().Select(d => Base64Url.DecodeFromChars(d.GetProperty("id").GetString())).ToArray();
            var credentials = Array<WEBAUTHN_CREDENTIAL>(ids.Length);
            for (var i = 0; i < ids.Length; i++)
            {
                credentials[i] = new() { dwVersion = 1, cbId = (uint)ids[i].Length, pbId = Bytes(ids[i]), pwszCredentialType = String("public-key") };
            }

            return new() { cCredentials = (uint)ids.Length, pCredentials = credentials };
        }

        public void Dispose()
        {
            foreach (var pointer in allocations)
            {
                Marshal.FreeHGlobal(pointer);
            }
        }
    }
}
