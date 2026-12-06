using System.Text.Json;
using System.Security.Cryptography;
using System.Runtime.CompilerServices;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography.X509Certificates;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Rotating the certificate the app signs its tokens with - a new one beside the retired one - signs nobody out, here or on
/// another backend of the customer's that trusts the app's discovery document, while a token signed by any other key, or
/// none, is refused.
/// </summary>
[TestClass]
public class SigningKeyRotationTests
{
    private const string RetiredCertificateName = "AppCertificate.rotation-overlap";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Puts a retired certificate next to the active one, so every server of this run is mid-rotation. Before any server
    /// starts, because the app reads its certificates once per process.
    /// </summary>
    [ModuleInitializer]
    internal static void StageRetiredCertificate()
    {
        var path = Path.Combine(AppContext.BaseDirectory, RetiredCertificateName);

        using var rsa = RSA.Create(3072);
        var request = new CertificateRequest($"CN={RetiredCertificateName}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));

        File.WriteAllText($"{path}.crt", certificate.ExportCertificatePem());
        File.WriteAllText($"{path}.key", rsa.ExportPkcs8PrivateKeyPem());
    }

    [TestMethod]
    public async Task SigningKeyRotation()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        var storage = client.Services.GetRequiredService<IStorageService>();
        var accessToken = (await storage.GetItem("access_token"))!;

        var certificates = AppCertificateService.GetAllAppCertificates(server.WebApp.Configuration);
        var active = AppCertificateService.GetActiveAppCertificate(server.WebApp.Configuration);
        var retired = certificates.Single(certificate => certificate.Subject.Contains(RetiredCertificateName, StringComparison.Ordinal));

        // A token names the certificate that signed it, and the JWKS publishes every certificate the app accepts, so a
        // validator holding several keys finds the right one.
        Assert.AreEqual(active.Thumbprint, new JwtSecurityToken(accessToken).Header.Kid);

        using (var httpClient = server.CreateRawHttpClient())
        using (var jwks = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/jwks", cancellationToken)))
        {
            var publishedKeyIds = jwks.RootElement.GetProperty("keys").EnumerateArray().Select(key => key.GetProperty("kid").GetString());
            Assert.AreSequenceEqual(certificates.Select(certificate => certificate.Thumbprint), publishedKeyIds, SequenceOrder.InAnyOrder);
        }

        // Another backend of the customer's, wired with stock JwtBearer and nothing but the app's address, accepts the app's
        // tokens as the user they belong to, and a token signed by the retired certificate too...
        await using (var otherBackend = await StartAnotherBackend(server))
        {
            Assert.AreEqual((HttpStatusCode.OK, userId.ToString()), await CallOtherBackend(otherBackend, accessToken));
            Assert.AreEqual((HttpStatusCode.OK, userId.ToString()), await CallOtherBackend(otherBackend, ReSign(accessToken, Key(retired))));

            // ...while trusting the app opens no door there: no token, or one signed by any other key, is refused.
            using var rogueKey = RSA.Create(3072);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await CallOtherBackend(otherBackend, accessToken: null)).Status);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await CallOtherBackend(otherBackend, ReSign(accessToken, new RsaSecurityKey(rogueKey) { KeyId = "rogue" }))).Status);
        }

        // The app itself keeps accepting a token signed by the retired certificate, so the rotation signs nobody out...
        var userController = client.GetController<IUserController>();

        await storage.SetItem("access_token", ReSign(accessToken, Key(retired)));
        Assert.AreEqual(email, (await userController.GetCurrentUser(cancellationToken)).Email, ignoreCase: true);

        // ...and refuses one signed by a key it doesn't trust, however well-formed.
        using var untrustedKey = RSA.Create(3072);
        await storage.SetItem("access_token", ReSign(accessToken, new RsaSecurityKey(untrustedKey) { KeyId = "rogue" }));
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => userController.GetCurrentUser(cancellationToken));
    }

    private static RsaSecurityKey Key(X509Certificate2 certificate) => new(certificate.GetRSAPrivateKey()!) { KeyId = certificate.Thumbprint };

    /// <summary>The same token, its claims untouched, signed with <paramref name="key"/>.</summary>
    private static string ReSign(string accessToken, RsaSecurityKey key)
    {
        var source = new JwtSecurityToken(accessToken);

        string[] registeredClaims = [JwtRegisteredClaimNames.Exp, JwtRegisteredClaimNames.Iat, JwtRegisteredClaimNames.Nbf, JwtRegisteredClaimNames.Iss, JwtRegisteredClaimNames.Aud];

        return new JwtSecurityTokenHandler().CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Issuer = source.Issuer,
            Audience = source.Audiences.Single(),
            Expires = DateTimeOffset.UtcNow.AddMinutes(5).UtcDateTime,
            Subject = new ClaimsIdentity(source.Claims.Where(claim => registeredClaims.Contains(claim.Type) is false)),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256Signature)
        });
    }

    /// <summary>
    /// A backend that knows only the app's address: it finds the issuer and the keys in the app's discovery document, and
    /// answers with the user id it read from the token.
    /// </summary>
    private async Task<WebApplication> StartAnotherBackend(AppTestServer server)
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseUrls(AppTestServer.GenerateServerUrl("127.0.0.1"));

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.Authority = server.ApiAppAddress.ToString();
            options.RequireHttpsMetadata = false;
            options.TokenValidationParameters = new()
            {
                ClockSkew = TimeSpan.Zero,
                RequireSignedTokens = true,
                ValidateIssuerSigningKey = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                RequireExpirationTime = true,
                ValidateAudience = true,
                ValidAudience = server.WebApp.Configuration["Identity:Audience"],
                // The issuer comes from the discovery document, so a document and tokens that drift apart fail here.
                ValidateIssuer = true
            };
        });
        builder.Services.AddAuthorization();

        var otherBackend = builder.Build();

        otherBackend.UseAuthentication();
        otherBackend.UseAuthorization();
        otherBackend.MapGet("/protected", (ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "").RequireAuthorization();

        await otherBackend.StartAsync(TestContext.CancellationToken);

        return otherBackend;
    }

    private async Task<(HttpStatusCode Status, string Body)> CallOtherBackend(WebApplication otherBackend, string? accessToken)
    {
        using var httpClient = new HttpClient { BaseAddress = new Uri(otherBackend.Urls.Single()) };
        using var request = new HttpRequestMessage(HttpMethod.Get, "protected");

        if (accessToken is not null)
        {
            request.Headers.Authorization = new("Bearer", accessToken);
        }

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }
}
