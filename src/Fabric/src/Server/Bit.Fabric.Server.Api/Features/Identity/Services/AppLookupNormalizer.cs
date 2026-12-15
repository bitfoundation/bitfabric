using Bit.Bmail;

namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// Identity's lookup key for user names, role names and emails (bitfabric-internal/specs/accounts.md, "One inbox, one
/// account"). Names are upper-cased, as Identity's own <see cref="UpperInvariantLookupNormalizer"/> does. An email gets the
/// canonical form of the inbox it reaches (<see cref="BmailAddress.GetCanonicalForm"/>), so <c>y.smoradi+1@googlemail.com</c>
/// and <c>ysmoradi@gmail.com</c> are one key. Every lookup by email and the unique index on <c>NormalizedEmail</c> use it,
/// while <c>Email</c> keeps what the person typed.
/// </summary>
public sealed class AppLookupNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name?.Normalize().ToUpperInvariant();

    public string? NormalizeEmail(string? email) => BmailAddress.GetCanonicalForm(email)?.ToUpperInvariant();
}
