namespace Boilerplate.Client.Maui.Infrastructure.Services;

/// <summary>
/// Android, iOS, macOS and Linux hand downloads to the host app rather than saving them, BlazorWebView wires that up
/// on none of them, and Android cannot read a <c>blob:</c> URL anyway - so the file goes to the share sheet instead,
/// which on Linux opens it in the app the desktop picks for its type.
/// </summary>
public partial class MauiFileSaveService : FileSaveService
{
    // The AutoInject generator writes a constructor for the class that declares the fields, not one that inherits
    // them. A new base dependency breaks this line, which is the point.
    public MauiFileSaveService(Bit.Butil.ObjectUrls objectUrls) : base(objectUrls) { }

    private static readonly string exportsDirectory = Path.Combine(FileSystem.Current.CacheDirectory, "exports");

    /// <summary>Runs as the app starts: an export may hold other people's personal data, and no app is reading the last one any more.</summary>
    public static void DeleteEarlierExports()
    {
        try
        {
            if (Directory.Exists(exportsDirectory))
            {
                Directory.Delete(exportsDirectory, recursive: true);
            }
        }
        catch (Exception exp)
        {
            MauiProgram.LogException(exp, reportedBy: nameof(DeleteEarlierExports));
        }
    }

    public override async Task Save(string fileName, string contentType, byte[] content)
    {
        // App-private. The copy outlives the call: the app shared into may still be reading it -
        // which is also why each export gets its own folder, so a second one cannot overwrite it mid-read.
        var directory = Directory.CreateDirectory(Path.Combine(exportsDirectory, Guid.NewGuid().ToString("N"))).FullName;
        var filePath = Path.Combine(directory, fileName);

        await File.WriteAllBytesAsync(filePath, content);

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = fileName,
            File = new ShareFile(filePath, contentType),
            PresentationSourceBounds = new(App.Current!.Windows[0].Page!.Bounds.Center, Size.Zero) // Where iPad and Mac open the sheet, which would be a corner otherwise.
        });
    }
}
