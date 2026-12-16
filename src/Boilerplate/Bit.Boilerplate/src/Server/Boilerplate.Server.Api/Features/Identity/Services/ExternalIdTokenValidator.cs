using System.Collections.Concurrent;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Boilerplate.Server.Api.Features.Identity.Services;

/// <summary>
/// Checks the ID token a device's own sign-in hands the app - Google's button in the browser and Android's sheet, Apple's
/// sheet on an iPhone or iPad - against its issuer's published keys and the app's own client, and reads the account from it
/// the way the provider's redirect sign-in does, so both find the same user.
/// </summary>
public partial class ExternalIdTokenValidator
{
    [AutoInject] private IConfiguration configuration = default!;
    [AutoInject] private IHttpClientFactory httpClientFactory = default!;

    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> configurationManagers = new();

    public async Task<ExternalLoginInfo> Validate(string provider, string idToken, string? fullName, CancellationToken cancellationToken)
    {
        var (metadataAddress, issuers, audience) = provider switch
        {
            "Google" => ("https://accounts.google.com/.well-known/openid-configuration", (string[])["https://accounts.google.com", "accounts.google.com"], configuration["Authentication:Google:ClientId"]),
            "Apple" => ("https://appleid.apple.com/.well-known/openid-configuration", ["https://appleid.apple.com"], configuration["Authentication:Apple:AppBundleIdentifier"]),
            _ => (null, [], null)
        };

        if (metadataAddress is null || string.IsNullOrWhiteSpace(audience))
            throw new BadRequestException().WithData("Provider", provider);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuers = issuers,
            ValidAudience = audience,
            ConfigurationManager = configurationManagers.GetOrAdd(provider, _ => new(metadataAddress, new OpenIdConnectConfigurationRetriever(), new DocumentRetriever(httpClientFactory)))
        }).WaitAsync(cancellationToken);

        object? Claim(string type) => result.Claims.TryGetValue(type, out var value) ? value : null;

        // An account is found or made by its email, so one the provider hasn't verified signs no one in. Apple sends
        // email_verified as a string, Google as a boolean.
        if (result.IsValid is false
            || Claim("sub") is not string subject
            || Claim("email") is not string email
            || Claim("email_verified") is not (true or "true"))
            throw new BadRequestException().WithData("Provider", provider).WithData("Reason", result.Exception?.Message ?? "The token has no verified email.");

        var identity = new ClaimsIdentity(provider);
        identity.AddClaim(new(ClaimTypes.NameIdentifier, subject));
        identity.AddClaim(new(ClaimTypes.Email, email));

        // Apple's token carries no name: its sheet hands the device the name on the first sign-in only.
        if ((Claim("name") as string ?? fullName) is { Length: > 0 } name)
        {
            identity.AddClaim(new(ClaimTypes.Name, name));
        }

        return new ExternalLoginInfo(new(identity), provider, subject, provider);
    }

    private sealed class DocumentRetriever(IHttpClientFactory httpClientFactory) : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            return httpClientFactory.CreateClient(nameof(ExternalIdTokenValidator)).GetStringAsync(address, cancel);
        }
    }
}
