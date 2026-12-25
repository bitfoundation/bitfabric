using System.Text;
using System.Security.Cryptography;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

/// <summary>
/// The sample products' pictures, served at the attachment address the app's pages ask for: the ones in the Workbench's
/// wwwroot (from Unsplash, under its license), and those uploaded on the product form since the Workbench started.
/// </summary>
public static class SampleProductImages
{
    private const string Folder = "images/products";

    private static readonly ConcurrentDictionary<Guid, string> samples = [];
    private static readonly ConcurrentDictionary<Guid, (byte[] Content, string ContentType)> uploaded = [];

    /// <summary>The id of a picture in the Workbench's wwwroot, the same on every run.</summary>
    public static Guid IdOf(string file)
    {
        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(file)).AsSpan(0, 16));
        samples[id] = $"{Folder}/{file}.webp";
        return id;
    }

    public static void Keep(Guid id, byte[] content, string contentType) => uploaded[id] = (content, contentType);

    public static (byte[] Content, string ContentType)? FindUploaded(Guid id) => uploaded.TryGetValue(id, out var picture) ? picture : null;

    /// <summary>The picture's path in the Workbench's wwwroot, or null for an id that is no sample's.</summary>
    public static string? SampleOf(Guid id)
    {
        // A page restored after a restart asks for its pictures before anything has read the products.
        if (samples.ContainsKey(id) is false)
        {
            _ = SampleCatalog.Products();
        }

        return samples.GetValueOrDefault(id);
    }
}
