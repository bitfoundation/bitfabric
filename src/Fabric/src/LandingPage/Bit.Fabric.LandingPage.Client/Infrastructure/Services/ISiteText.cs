namespace Bit.Fabric.LandingPage.Client.Infrastructure.Services;

/// <summary>
/// The whole site as an AI reads it, <c>/llms-full.txt</c>, for the page that shows it to the visitor (See LlmsFullPage).
/// Only the landing server has it: it renders that page on its own, and the browser gets null.
/// </summary>
public interface ISiteText
{
    /// <summary><c>/llms-full.txt</c> as this site serves it; null when it can't be made just now.</summary>
    Task<string?> LlmsFull(CancellationToken cancellationToken);
}

/// <summary>The browser's <see cref="ISiteText"/>: the page is only ever rendered on the landing server.</summary>
public class NoSiteText : ISiteText
{
    public Task<string?> LlmsFull(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}
