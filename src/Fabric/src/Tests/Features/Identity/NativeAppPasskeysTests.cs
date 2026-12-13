using System.Buffers.Binary;
using System.Buffers.Text;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Bit.Fabric.Server.Api.Features.Identity.Services;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The Windows, Android and iOS apps make and use passkeys through the platform's own api rather than a browser. The
/// passkey belongs to the web app's domain, so one made in an app signs in on the site and the other way around. Windows
/// and Apple write the client data's origin as <c>https://&lt;the domain&gt;</c>; Android writes the app's signing
/// certificate, which the server takes from the domain's assetlinks.json, the same file Android reads. The passkey here is
/// a key the test holds, answering as the platform would.
/// </summary>
[TestClass]
public class NativeAppPasskeysTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task NativeAppPasskeys()
    {
        var cancellationToken = TestContext.CancellationToken;

        // The repository's assetlinks.json names no app, so the server gets one naming a test app, as a deployment gets its own.
        var androidAppCertificate = RandomNumberGenerator.GetBytes(32);

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => services.AddSingleton(new WebAuthnOrigins(AssetLinks("com.example.passkeys", androidAppCertificate))))
            .Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var userController = client.GetController<IUserController>();
        var identityController = client.GetController<IIdentityController>();

        // The passkey is the web app domain's, and one the platform keeps and offers without a user name.
        var options = await userController.GetWebAuthnCredentialOptions(cancellationToken);
        var rpId = options.GetProperty("rp").GetProperty("id").GetString()!;
        Assert.AreEqual(server.WebAppAddress.Host, rpId);
        Assert.AreEqual("required", options.GetProperty("authenticatorSelection").GetProperty("residentKey").GetString());

        // The Android app makes it, under the signing certificate the domain's assetlinks.json lets use its passkeys.
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var credentialId = RandomNumberGenerator.GetBytes(16);
        var androidOrigin = $"android:apk-key-hash:{Base64Url.EncodeToString(androidAppCertificate)}";
        await userController.CreateWebAuthnCredential(Attestation(options, rpId, credentialId, key, androidOrigin), cancellationToken);

        // An Android app whose certificate the domain's assetlinks.json doesn't list can't sign in with it.
        var anotherApp = $"android:apk-key-hash:{Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32))}";
        var assertionOptions = await identityController.GetWebAuthnAssertionOptions(new() { UserIds = [userId] }, cancellationToken);
        var refused = await Assert.ThrowsExactlyAsync<UnknownException>(() => identityController.VerifyWebAuthAndSignIn(new() { ClientResponse = Assertion(assertionOptions, rpId, credentialId, key, anotherApp, UserHandle(options)) }, cancellationToken));
        Assert.Contains($"Fully qualified origin {anotherApp}", refused.Message);

        // The Windows app signs in with it.
        await using var windowsApp = server.CreateAppClient();
        identityController = windowsApp.GetController<IIdentityController>();
        assertionOptions = await identityController.GetWebAuthnAssertionOptions(new() { UserIds = [userId] }, cancellationToken);
        var signIn = await identityController.VerifyWebAuthAndSignIn(new() { ClientResponse = Assertion(assertionOptions, rpId, credentialId, key, $"https://{rpId}", UserHandle(options)) }, cancellationToken);
        Assert.IsFalse(string.IsNullOrEmpty(signIn.AccessToken), "The Windows app's passkey didn't sign in.");
    }

    [TestMethod, TestCategory("FastTest")]
    public void AndroidOrigins_ComeOnlyFromTheAppsTheDomainSharesItsPasskeysWith()
    {
        var statements = JsonElement.Parse("""
            [
                { "relation": [ "delegate_permission/common.handle_all_urls", "delegate_permission/common.get_login_creds" ],
                  "target": { "namespace": "android_app", "package_name": "com.example.app", "sha256_cert_fingerprints": [ "01:02:03" ] } },
                { "relation": [ "delegate_permission/common.handle_all_urls" ],
                  "target": { "namespace": "android_app", "package_name": "com.example.links", "sha256_cert_fingerprints": [ "04:05:06" ] } },
                { "relation": [ "delegate_permission/common.get_login_creds" ],
                  "target": { "namespace": "web", "site": "https://example.org" } },
                { "target": { "namespace": "android_app", "package_name": "com.example.norelation", "sha256_cert_fingerprints": [ "07:08:09" ] } }
            ]
            """);

        Assert.AreSequenceEqual(["android:apk-key-hash:AQID"], WebAuthnOrigins.AndroidOrigins(statements));
    }

    [TestMethod, TestCategory("FastTest")]
    public void ALoopbackWebApp_HasNoPasskeyOrigins_OutsideDevelopment()
    {
        var origins = new WebAuthnOrigins(AssetLinks("com.example.passkeys", [1, 2, 3]));

        Assert.IsEmpty(origins.For(new("http://localhost:5030/"), isDevelopment: false));
        Assert.Contains("http://localhost:5030", origins.For(new("http://localhost:5030/"), isDevelopment: true));
        Assert.Contains("https://app.example.com", origins.For(new("https://app.example.com/"), isDevelopment: false));
    }

    /// <summary>An assetlinks.json that lets <paramref name="packageName"/>, signed with <paramref name="certificate"/>, use the domain's passkeys.</summary>
    private static JsonElement AssetLinks(string packageName, byte[] certificate) => JsonElement.Parse($$"""
        [
            { "relation": [ "delegate_permission/common.handle_all_urls", "delegate_permission/common.get_login_creds" ],
              "target": { "namespace": "android_app", "package_name": "{{packageName}}", "sha256_cert_fingerprints": [ "{{BitConverter.ToString(certificate).Replace('-', ':')}}" ] } }
        ]
        """);

    private static byte[] UserHandle(JsonElement options) => Base64Url.DecodeFromChars(options.GetProperty("user").GetProperty("id").GetString());

    /// <summary>What a platform answers once it made the passkey: a "none" attestation of <paramref name="key"/>.</summary>
    private static JsonElement Attestation(JsonElement options, string rpId, byte[] credentialId, ECDsa key, string origin)
    {
        var clientDataJson = ClientDataJson("webauthn.create", options, origin);

        var parameters = key.ExportParameters(includePrivateParameters: false);
        var coseKey = new CborWriter();
        coseKey.WriteStartMap(5);
        coseKey.WriteInt32(1); coseKey.WriteInt32(2); // EC2
        coseKey.WriteInt32(3); coseKey.WriteInt32(-7); // ES256
        coseKey.WriteInt32(-1); coseKey.WriteInt32(1); // P-256
        coseKey.WriteInt32(-2); coseKey.WriteByteString(parameters.Q.X!);
        coseKey.WriteInt32(-3); coseKey.WriteByteString(parameters.Q.Y!);
        coseKey.WriteEndMap();

        var credentialIdLength = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(credentialIdLength, (ushort)credentialId.Length);
        byte[] authenticatorData = [.. AuthenticatorData(rpId, flags: 0x45), .. new byte[16], .. credentialIdLength, .. credentialId, .. coseKey.Encode()];

        var attestationObject = new CborWriter();
        attestationObject.WriteStartMap(3);
        attestationObject.WriteTextString("fmt"); attestationObject.WriteTextString("none");
        attestationObject.WriteTextString("attStmt"); attestationObject.WriteStartMap(0); attestationObject.WriteEndMap();
        attestationObject.WriteTextString("authData"); attestationObject.WriteByteString(authenticatorData);
        attestationObject.WriteEndMap();

        return Credential(credentialId, new()
        {
            ["clientDataJSON"] = Base64Url.EncodeToString(clientDataJson),
            ["attestationObject"] = Base64Url.EncodeToString(attestationObject.Encode()),
            ["transports"] = new JsonArray("internal"),
        });
    }

    /// <summary>What a platform answers once the user approved signing in with the passkey.</summary>
    private static JsonElement Assertion(JsonElement options, string rpId, byte[] credentialId, ECDsa key, string origin, byte[] userHandle)
    {
        var clientDataJson = ClientDataJson("webauthn.get", options, origin);
        var authenticatorData = AuthenticatorData(rpId, flags: 0x05);
        var signature = key.SignData([.. authenticatorData, .. SHA256.HashData(clientDataJson)], HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

        return Credential(credentialId, new()
        {
            ["clientDataJSON"] = Base64Url.EncodeToString(clientDataJson),
            ["authenticatorData"] = Base64Url.EncodeToString(authenticatorData),
            ["signature"] = Base64Url.EncodeToString(signature),
            ["userHandle"] = Base64Url.EncodeToString(userHandle),
        });
    }

    /// <summary>
    /// The domain's hash, the flags (0x01 the user's presence, 0x04 their verification, 0x40 a new credential) and a
    /// counter of zero, which passkeys a platform syncs keep.
    /// </summary>
    private static byte[] AuthenticatorData(string rpId, byte flags) => [.. SHA256.HashData(Encoding.UTF8.GetBytes(rpId)), flags, 0, 0, 0, 0];

    private static byte[] ClientDataJson(string type, JsonElement options, string origin) => Encoding.UTF8.GetBytes(new JsonObject
    {
        ["type"] = type,
        ["challenge"] = options.GetProperty("challenge").GetString(),
        ["origin"] = origin,
        ["crossOrigin"] = false,
    }.ToJsonString());

    private static JsonElement Credential(byte[] credentialId, JsonObject response) => JsonElement.Parse(new JsonObject
    {
        ["id"] = Base64Url.EncodeToString(credentialId),
        ["rawId"] = Base64Url.EncodeToString(credentialId),
        ["type"] = "public-key",
        ["response"] = response,
        ["clientExtensionResults"] = new JsonObject(),
    }.ToJsonString());
}
