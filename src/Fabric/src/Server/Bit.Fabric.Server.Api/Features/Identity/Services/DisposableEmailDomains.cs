using System.Collections.Frozen;

namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// The domains of throwaway email services, which bit Fabric doesn't take for an account (bitfabric-internal/specs/accounts.md,
/// "No throwaway addresses"). The list is disposable-email-domains' <c>disposable_email_blocklist.conf</c>
/// (github.com/disposable-email-domains/disposable-email-domains, CC0, commit 41ba78282d3e of 2026-11-30), embedded as it
/// is and refreshed with the dependency updates. A subdomain of a listed domain counts as listed.
/// </summary>
public static class DisposableEmailDomains
{
    private static readonly Lazy<FrozenSet<string>> domains = new(Load);

    public static bool IsDisposable(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var at = email.LastIndexOf('@');
        if (at < 0 || at == email.Length - 1)
            return false;

        var domain = email[(at + 1)..].Trim().TrimEnd('.').ToLowerInvariant();

        // The domain itself, then each parent: mail.example.com, then example.com, but never the bare top-level domain
        while (domain.Contains('.', StringComparison.Ordinal))
        {
            if (domains.Value.Contains(domain))
                return true;

            domain = domain[(domain.IndexOf('.', StringComparison.Ordinal) + 1)..];
        }

        return false;
    }

    private static FrozenSet<string> Load()
    {
        using var stream = typeof(DisposableEmailDomains).Assembly.GetManifestResourceStream("DisposableEmailDomains.txt")
            ?? throw new InvalidOperationException("The disposable email domains resource is missing.");
        using var reader = new StreamReader(stream);

        var list = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length > 0 && line.StartsWith('#') is false)
            {
                list.Add(line.ToLowerInvariant());
            }
        }

        return list.ToFrozenSet(StringComparer.Ordinal);
    }
}
