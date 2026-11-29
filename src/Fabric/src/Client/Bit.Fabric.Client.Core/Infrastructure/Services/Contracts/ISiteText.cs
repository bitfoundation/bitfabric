namespace Bit.Fabric.Client.Core.Infrastructure.Services.Contracts;

/// <summary>
/// The whole site as an AI reads it, <c>/llms-full.txt</c>, for the page that shows it to the visitor (See LlmsFullPage).
/// Only the web server has it: it renders that page on its own, without the app, and the apps get null.
/// </summary>
public interface ISiteText
{
    /// <summary><c>/llms-full.txt</c> as this site serves it; null when it can't be made just now.</summary>
    Task<string?> LlmsFull(CancellationToken cancellationToken);
}

/// <summary>The apps' <see cref="ISiteText"/>: the page is only ever rendered on the web server.</summary>
public class NoSiteText : ISiteText
{
    public Task<string?> LlmsFull(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}
