using System.Text;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using Boilerplate.Server.Api.Features.Identity.Services;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Google and Apple for a test that signs in with their ID tokens: the test mints each token the way their own sign-in
/// would hand it to the app, and the server reads the keys that check it from this stand-in, not from the providers.
/// </summary>
public sealed class IdTokenStandIn : IDisposable
{
    public const string GoogleIssuer = "https://accounts.google.com";
    public const string AppleIssuer = "https://appleid.apple.com";
    public const string GoogleClientId = "test-client.apps.googleusercontent.com";
    public const string AppleBundleId = "com.test.app";

    private readonly RSA rsa = RSA.Create(2048);
    private readonly RsaSecurityKey key;

    public IdTokenStandIn()
    {
        key = new(rsa) { KeyId = Guid.NewGuid().ToString("N") };
    }

    public void Configure(IConfiguration configuration)
    {
        configuration["Authentication:Google:ClientId"] = GoogleClientId;
        configuration["Authentication:Google:ClientSecret"] = "test-secret";
        configuration["Authentication:Apple:AppBundleIdentifier"] = AppleBundleId;
    }

    public void Serve(IServiceCollection services)
    {
        services.AddHttpClient(nameof(ExternalIdTokenValidator)).ConfigurePrimaryHttpMessageHandler(() => new KeysHandler(rsa.ExportParameters(includePrivateParameters: false), key.KeyId));
    }

    public string Google(string subject, string? email, bool emailVerified = true, string? name = null, string audience = GoogleClientId, TimeSpan? expiresIn = null)
    {
        return Mint(GoogleIssuer, audience, subject, email, emailVerified, name, expiresIn);
    }

    /// <summary>Apple's token names no one, and sends <c>email_verified</c> as a string.</summary>
    public string Apple(string subject, string? email)
    {
        return Mint(AppleIssuer, AppleBundleId, subject, email, "true", name: null, expiresIn: null);
    }

    private string Mint(string issuer, string audience, string subject, string? email, object emailVerified, string? name, TimeSpan? expiresIn)
    {
        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object> { ["sub"] = subject, ["email_verified"] = emailVerified };
        if (email is not null) claims["email"] = email;
        if (name is not null) claims["name"] = name;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = now.AddMinutes(-10),
            NotBefore = now.AddMinutes(-10),
            Expires = now + (expiresIn ?? TimeSpan.FromMinutes(5)),
            SigningCredentials = new(key, SecurityAlgorithms.RsaSha256)
        });
    }

    public void Dispose() => rsa.Dispose();

    private sealed class KeysHandler(RSAParameters publicKey, string keyId) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var issuer = request.RequestUri!.GetLeftPart(UriPartial.Authority);

            var json = request.RequestUri.AbsolutePath.EndsWith("openid-configuration", StringComparison.Ordinal)
                ? $$"""{"issuer":"{{issuer}}","jwks_uri":"{{issuer}}/keys"}"""
                : $$"""{"keys":[{"kty":"RSA","use":"sig","alg":"RS256","kid":"{{keyId}}","n":"{{Base64UrlEncoder.Encode(publicKey.Modulus)}}","e":"{{Base64UrlEncoder.Encode(publicKey.Exponent)}}"}]}""";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }
}
