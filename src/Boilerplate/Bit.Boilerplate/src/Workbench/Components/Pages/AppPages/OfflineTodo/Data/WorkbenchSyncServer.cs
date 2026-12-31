using System.Net;
using System.Security.Cryptography;
using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Shared.Features.OfflineSync;

namespace Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo.Data;

/// <summary>
/// The stand-in for the server the app's <c>OfflineDb</c> syncs with: a sample list in the view's memory, one item with
/// a photo. The first sync waits, comes back empty or finds no server as the view's data state says. Anything else the app's
/// code sends goes on to the Workbench.
/// </summary>
public sealed class WorkbenchSyncServer(WorkbenchScenarioState scenarioState, IWebHostEnvironment environment) : DelegatingHandler
{
    /// <summary>The item two devices rename (See <see cref="RenameOnAnotherDevice"/>).</summary>
    public const string RenamedItem = "Call the Model Y buyer back";

    /// <summary>The server takes no item with this title.</summary>
    public const string RefusedItem = "Ask for last year's invoices";

    private const string photoPath = "images/people/emma.svg";

    private static readonly OfflineSyncJsonContext json = OfflineSyncJsonContext.Default;

    private readonly BsyncInMemorySyncServer<OfflineTodoItemDto> todoItems = new(new BsyncInMemorySyncServerOptions<OfflineTodoItemDto>
    {
        Cloner = BsyncDocumentCloner.Json(json.OfflineTodoItemDto),
        Fingerprint = BsyncDocumentCloner.JsonFingerprint(json.OfflineTodoItemDto),
        Validator = (_, operation, _) => operation.Document.Title is RefusedItem ? "refused" : null
    });

    private bool isFilled;

    /// <summary>Whether the device lost its connection.</summary>
    public bool IsOffline { get; set; }

    public Task RenameOnAnotherDevice(string id) => Save(new() { Id = id, Title = "Call the Model Y buyer on Monday", UpdatedAt = HoursAgo(0) });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimStart('/');

        if (path.StartsWith($"{OfflineSyncRoutes.Prefix}/", StringComparison.OrdinalIgnoreCase) is false)
            return await base.SendAsync(request, cancellationToken);

        if (IsOffline)
            throw new TransientException(AppStrings.TransientException);

        if (path.StartsWith(OfflineSyncRoutes.Files, StringComparison.OrdinalIgnoreCase))
        {
            // A photo the user adds stays on the device: the server says it has it already, so nothing is uploaded.
            return Answer(request.Method == HttpMethod.Get ? new ByteArrayContent(await ReadPhoto(cancellationToken)) : JsonContent.Create(new { complete = true }));
        }

        if (path.EndsWith("/pull", StringComparison.OrdinalIgnoreCase))
        {
            await Fill(cancellationToken);

            var pull = await request.Content!.ReadFromJsonAsync(json.BsyncPullRequest, cancellationToken);
            return Answer(JsonContent.Create(todoItems.Pull(pull), json.BsyncPullResultOfflineTodoItemDto));
        }

        if (path.EndsWith("/push", StringComparison.OrdinalIgnoreCase))
        {
            var push = await request.Content!.ReadFromJsonAsync(json.BsyncPushRequestOfflineTodoItemDto, cancellationToken);
            return Answer(JsonContent.Create(todoItems.Push(push!), json.BsyncPushResultOfflineTodoItemDto));
        }

        // No news of other devices' changes: a view has none.
        return new(HttpStatusCode.NotFound) { RequestMessage = request };

        HttpResponseMessage Answer(HttpContent content) => new(HttpStatusCode.OK) { Content = content, RequestMessage = request };
    }

    private async Task Fill(CancellationToken cancellationToken)
    {
        if (isFilled) return;

        try
        {
            await scenarioState.Load("offline-todo", () => true, () => true, cancellationToken);
        }
        catch (WorkbenchSimulatedException exception)
        {
            IsOffline = true; // Only the first load fails, and Bsync tries again by itself.
            throw new TransientException(AppStrings.TransientException, exception);
        }

        isFilled = true;

        var photo = await ReadPhoto(cancellationToken);

        var items = WorkbenchSampleRows.Of(scenarioState.Scenario,
            few:
            [
                Item(1, "Order the new brochures", isDone: false, hoursAgo: 2),
                Item(2, RenamedItem, isDone: false, hoursAgo: 5),
                Item(3, "Send the March invoices", isDone: true, hoursAgo: 26),
                Item(4, "Print Emma's badge", isDone: false, hoursAgo: 49,
                    new(Id: "badge", Sha256: Convert.ToHexStringLower(SHA256.HashData(photo)), Size: photo.Length, ContentType: "image/svg+xml", FileName: "emma.svg")),
                Item(5, "Renew the domain", isDone: true, hoursAgo: 120)
            ],
            more: number => Item(number,
                $"Call customer {number:0000}" + (number % 10 is 0 ? " about the delivery date, the color, the winter tires and the papers that are still missing for the registration" : null),
                isDone: number % 3 is 0,
                hoursAgo: number));

        foreach (var item in items)
        {
            await Save(item);
        }
    }

    private Task<byte[]> ReadPhoto(CancellationToken cancellationToken)
        => File.ReadAllBytesAsync(environment.WebRootFileProvider.GetFileInfo(photoPath).PhysicalPath!, cancellationToken);

    private static OfflineTodoItemDto Item(int number, string title, bool isDone, int hoursAgo, BsyncBlobReference? photo = null) => new()
    {
        Id = new Guid(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 5]).ToString(),
        Title = title,
        IsDone = isDone,
        Photos = photo is null ? [] : [photo],
        UpdatedAt = HoursAgo(hoursAgo)
    };

    private static BsyncHlcTimestamp HoursAgo(int hours) => new(DateTimeOffset.UtcNow.AddHours(-hours).ToUnixTimeMilliseconds(), 0, "other-device");

    private Task Save(OfflineTodoItemDto item) => todoItems.PublishAsync(item, [string.Empty]);
}
