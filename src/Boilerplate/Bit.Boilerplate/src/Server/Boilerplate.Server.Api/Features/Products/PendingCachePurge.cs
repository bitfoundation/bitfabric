namespace Boilerplate.Server.Api.Features.Products;

/// <summary>A cache tag to purge, saved with the change that made its cached responses stale (See <see cref="CachePurgeJobRunner"/>).</summary>
public class PendingCachePurge
{
    public Guid Id { get; set; }

    [Required, MaxLength(256)]
    public string? Tag { get; set; }

    /// <summary>The run that took the row, or null until one does.</summary>
    public Guid? RunId { get; set; }
}
