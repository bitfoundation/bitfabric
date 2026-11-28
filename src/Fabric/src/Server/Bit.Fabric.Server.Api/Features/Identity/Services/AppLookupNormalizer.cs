namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// Identity's lookup key for user names, role names and emails (bitfabric-internal/specs/accounts.md, "One inbox, one
/// account"). Names are upper-cased, as Identity's own <see cref="UpperInvariantLookupNormalizer"/> does. An email gets the
/// form of the inbox it reaches, so <c>y.smoradi+1@googlemail.com</c> and <c>ysmoradi@gmail.com</c> are one key: a
/// <c>+tag</c> before the @ is dropped on every domain, and Gmail's dots and its googlemail.com alias too, which Google
/// says only of gmail.com, not of a company's own domain. Every lookup by email and the unique index on
/// <c>NormalizedEmail</c> use it, while <c>Email</c> keeps what the person typed.
/// </summary>
public sealed class AppLookupNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name?.Normalize().ToUpperInvariant();

    public string? NormalizeEmail(string? email) => email is null ? null : CanonicalEmail(email);

    public static string CanonicalEmail(string email)
    {
        var upper = email.Normalize().ToUpperInvariant();

        var at = upper.LastIndexOf('@');
        if (at <= 0 || at == upper.Length - 1)
            return upper;

        var local = upper[..at];
        var domain = upper[(at + 1)..];

        var plus = local.IndexOf('+');
        if (plus > 0)
        {
            local = local[..plus];
        }

        if (domain is "GMAIL.COM" or "GOOGLEMAIL.COM")
        {
            local = local.Replace(".", string.Empty, StringComparison.Ordinal);
            domain = "GMAIL.COM";
        }

        return $"{local}@{domain}";
    }
}
