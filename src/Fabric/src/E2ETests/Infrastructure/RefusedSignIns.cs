using System.Security.Cryptography;
using System.Text;

namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// The sign-ins a deployment refused, kept on this machine across runs and outside the repository: each refusal counts
/// towards the account's lockout, so a run never tries the same secret again. A marker holds the account and a salted
/// hash of the refused secret, never the secret itself, so a new value in the user secrets is tried again.
/// </summary>
public sealed class RefusedSignIns(string folder)
{
    private const int HashIterations = 100_000;

    public static RefusedSignIns OnThisMachine { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bit.Fabric.E2ETests", "RefusedSignIns"));

    /// <summary>Why <paramref name="site"/> refused exactly this <paramref name="secret"/> of <paramref name="email"/>, or null if it didn't.</summary>
    public string? Find(Uri site, string email, string secret)
    {
        var path = MarkerPath(site, email);

        if (File.Exists(path) is false)
            return null;

        var marker = JsonSerializer.Deserialize<Marker>(File.ReadAllText(path))!;

        if (CryptographicOperations.FixedTimeEquals(Hash(secret, marker.Salt), marker.Hash) is false)
            return null;

        return $"{site.Host} refused {email} on {marker.RefusedOn:u} ({marker.Reason}), and the user secrets still hold the value it refused, so nothing signs in with it: each refusal counts towards the account's lockout. Put the current value in this project's user secrets, or delete {path} to try the same one again.";
    }

    /// <summary>
    /// Keeps the refusal for the next run. <paramref name="reason"/> is the api's status and reason key, never its body,
    /// which may echo the request.
    /// </summary>
    public void Remember(Uri site, string email, string secret, string reason)
    {
        Directory.CreateDirectory(folder);

        var salt = RandomNumberGenerator.GetBytes(16);

        File.WriteAllText(MarkerPath(site, email), JsonSerializer.Serialize(new Marker(email, DateTimeOffset.UtcNow, reason, salt, Hash(secret, salt))));
    }

    private string MarkerPath(Uri site, string email)
        => Path.Combine(folder, $"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{site.Host}\n{email.ToLowerInvariant()}")))}.json");

    private static byte[] Hash(string secret, byte[] salt)
        => Rfc2898DeriveBytes.Pbkdf2(secret, salt, HashIterations, HashAlgorithmName.SHA256, 32);

    private sealed record Marker(string Email, DateTimeOffset RefusedOn, string Reason, byte[] Salt, byte[] Hash);
}
