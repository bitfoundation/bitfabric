//+:cnd:noEmit
using System.Text;

namespace Boilerplate.Client.Core.Infrastructure.Services.Contracts;

public interface IAuthTokenProvider
{
    Task<string?> GetAccessToken();

    public static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

    public static bool IsTokenStorageKey(string key) => key is "access_token" or "refresh_token" or "pin_lock" or "user_sessions" or "temp_user_sessions";

    private const string RoleType = "role";
    private const string NameType = "unique_name";

    /// <param name="minimumLifetime">With <paramref name="validateExpiry"/>, how much longer the token has to be valid.</param>
    public static ClaimsPrincipal ParseAccessToken(string? accessToken, bool validateExpiry, TimeSpan minimumLifetime = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken) is true)
            return Anonymous();

        var token = lastRead;

        if (token?.Text != accessToken)
        {
            try
            {
                token = Read(accessToken);
            }
            catch (Exception exp) when (exp is FormatException or JsonException or IndexOutOfRangeException or ArgumentException)
            {
                return Anonymous();
            }

            if (token is null)
                return Anonymous();

            lastRead = token;
        }

        if (validateExpiry && (token.ExpiresOn is null || token.ExpiresOn <= TimeProvider.GetUtcNow() + minimumLifetime))
            return Anonymous();

        return new(new ClaimsIdentity(claims: token.Claims, authenticationType: "Bearer", nameType: NameType, roleType: RoleType));
    }

    private sealed record ReadToken(string Text, List<Claim> Claims, DateTimeOffset? ExpiresOn);

    /// <summary>The last token that was read: a page asks for the same token's claims dozens of times.</summary>
    private static volatile ReadToken? lastRead;

    private static ReadToken? Read(string accessToken)
    {
        var parsedClaims = DeserializeAccessToken(accessToken);

        if (parsedClaims is null)
            return null;

        var claims = new List<Claim>();
        foreach (var keyValue in parsedClaims)
        {
            if (keyValue.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in keyValue.Value.EnumerateArray())
                {
                    claims.Add(new Claim(keyValue.Key, element.ToString() ?? string.Empty));
                }
            }
            else
            {
                claims.Add(new Claim(keyValue.Key, keyValue.Value.ToString() ?? string.Empty));
            }
        }

        foreach (var feat in AppFeatures.GetRoleImpliedFeatures(role => claims.Any(c => c.Type == RoleType && c.Value == role)))
            claims.Add(new Claim(AppClaimTypes.FEATURES, feat.Value));

        return new(accessToken, claims, parsedClaims.TryGetValue("exp", out var exp) && long.TryParse(exp.ToString(), out var expSeconds)
            ? DateTimeOffset.FromUnixTimeSeconds(expSeconds)
            : null);
    }

    private static Dictionary<string, JsonElement>? DeserializeAccessToken(string accessToken)
    {
        // Split the token to get the payload
        string base64UrlPayload = accessToken.Split('.')[1];

        // Convert the payload from Base64Url format to Base64
        string base64Payload = ConvertBase64UrlToBase64(base64UrlPayload);

        // Decode the Base64 string to get a JSON string
        string jsonPayload = Encoding.UTF8.GetString(Convert.FromBase64String(base64Payload));

        // Deserialize the JSON string to a dictionary
        var claims = JsonSerializer.Deserialize(jsonPayload, AppJsonContext.Default.Options.GetTypeInfo<Dictionary<string, JsonElement>>());

        return claims;
    }

    private static string ConvertBase64UrlToBase64(string base64Url)
    {
        base64Url = base64Url.Replace('-', '+').Replace('_', '/');

        // Adjust base64Url string length for padding
        switch (base64Url.Length % 4)
        {
            case 2:
                base64Url += "==";
                break;
            case 3:
                base64Url += "=";
                break;
        }

        return base64Url;
    }
}
