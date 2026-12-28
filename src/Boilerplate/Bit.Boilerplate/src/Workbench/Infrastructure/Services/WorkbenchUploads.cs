using System.Diagnostics.CodeAnalysis;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// The pictures uploaded on one kind of sample page since the Workbench started, by what they are for. Anyone who opens the
/// Workbench can upload, through a public link too, so only the newest few are kept.
/// </summary>
public sealed class WorkbenchUploads<TUpload>
{
    public const int MaxKept = 20;

    private readonly Lock gate = new();
    // The one kept last stands at the end.
    private readonly OrderedDictionary<Guid, TUpload> kept = [];

    public TUpload[] All
    {
        get
        {
            lock (gate)
            {
                return [.. kept.Values];
            }
        }
    }

    public bool TryFind(Guid id, [MaybeNullWhen(false)] out TUpload upload)
    {
        lock (gate)
        {
            return kept.TryGetValue(id, out upload);
        }
    }

    public void Keep(Guid id, TUpload upload)
    {
        lock (gate)
        {
            kept.Remove(id);

            if (kept.Count == MaxKept)
            {
                kept.RemoveAt(0);
            }

            kept.Add(id, upload);
        }
    }
}
