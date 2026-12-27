//+:cnd:noEmit
using System.Text;
using System.IO.Compression;
using Bit.Bcrdt;
using Microsoft.Extensions.Localization;
using Boilerplate.Shared.Features.Attachments;
//#if (signalR == true)
using Boilerplate.Shared.Features.Chatbot;
//#endif
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;
//#endif

namespace Boilerplate.Workbench.Infrastructure.Extensions;

/// <summary>
/// Maps the Workbench's HTTP endpoints: screenshots, thumbnails, review sheets, checks, the review API the agent uses, and
/// what the app's own pages fetch from their server by address.
/// </summary>
public static class IWorkbenchEndpointRouteBuilderExtensions
{
    private const int MaxScreenshotsPerArchive = 24;

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>
        /// What the browser fetches or sends by address for the app's settings page, rather than its code through a controller:
        /// the demo users' profile images and an upload of a new one. Who uploads comes from the view's access token, which the
        /// page sends as it would to its server. The personal data export, which the page's code asks for, is answered in the
        /// view (See WorkbenchExportHandler).
        /// </summary>
        public void MapSettingsSampleEndpoints()
        {
            foreach (var kind in (AttachmentKind[])[AttachmentKind.UserProfileImageSmall, AttachmentKind.UserProfileImageOriginal])
            {
                endpoints.MapGet($"api/v1/Attachment/GetAttachment/{{id:guid}}/{kind}", (Guid id, IWebHostEnvironment environment) =>
                    WorkbenchProfileImages.Find(id) is { } uploaded ? Results.File(uploaded.Content, uploaded.ContentType)
                    : WorkbenchProfileImages.SampleOf(id) is { } photo ? Results.File(environment.WebRootFileProvider.GetFileInfo(photo).CreateReadStream(), "image/svg+xml")
                    : Results.NotFound());
            }

            // The page posts the picture itself: the image editor's result as a form, or BitFileUpload's file as the body.
            endpoints.MapPost("api/v1/Attachment/UploadUserProfileImage", async (HttpRequest request, IStringLocalizer<AppStrings> appLocalizer, CancellationToken cancellationToken) =>
            {
                if (WorkbenchClaims.UserOf(request.Headers.Authorization.ToString(), elevated: false) is not { } userId)
                    return Results.Unauthorized();

                var (content, imageType, problem) = await ReadImage(request, appLocalizer, cancellationToken);
                if (problem is not null)
                    return problem;

                WorkbenchProfileImages.Keep(userId, content, imageType);
                return Results.Ok();
            });
        }
        //#if (signalR == true)

        /// <summary>What the AI chat sends besides its questions: the pictures attached to them (See WorkbenchUploads), and a dictated question.</summary>
        public void MapChatSampleEndpoints()
        {
            // Whatever was said, one of the chat's own suggestions was heard.
            endpoints.MapPost("api/v1/Chatbot/TranscribeSpeech", (IStringLocalizer<WorkbenchStrings> localizer) =>
                Results.Json(new TranscribeSpeechResponseDto { Text = localizer[nameof(WorkbenchStrings.AiChatAskPerson)] }));

            var images = new WorkbenchUploads<(byte[] Content, string ContentType)>();

            endpoints.MapGet($"api/v1/Attachment/GetAttachment/{{id:guid}}/{AttachmentKind.AiChatImage}", (Guid id) =>
                images.TryFind(id, out var image) ? Results.File(image.Content, image.ContentType) : Results.NotFound());

            endpoints.MapPost("api/v1/Attachment/UploadAiChatImage", async (HttpRequest request, IStringLocalizer<AppStrings> appLocalizer, CancellationToken cancellationToken) =>
            {
                if (WorkbenchClaims.UserOf(request.Headers.Authorization.ToString(), elevated: false) is null)
                    return Results.Unauthorized();

                var (content, imageType, problem) = await ReadImage(request, appLocalizer, cancellationToken);
                if (problem is not null)
                    return problem;

                var id = Guid.NewGuid();
                images.Keep(id, (content, imageType));
                return Results.Ok(id.ToString());
            });
        }
        //#endif
        //#if (module == "Admin" || module == "Sales")

        /// <summary>The sample products' pictures (See SampleProductImages), and the upload of one on the product form.</summary>
        public void MapProductSampleEndpoints()
        {
            foreach (var kind in (AttachmentKind[])[AttachmentKind.ProductImageMedium, AttachmentKind.ProductImageOriginal])
            {
                endpoints.MapGet($"api/v1/Attachment/GetAttachment/{{id:guid}}/{kind}", (Guid id, IWebHostEnvironment environment) =>
                    SampleProductImages.FindUploaded(id) is { } uploaded ? Results.File(uploaded.Content, uploaded.ContentType)
                    : SampleProductImages.SampleOf(id) is { } photo ? Results.File(environment.WebRootFileProvider.GetFileInfo(photo).CreateReadStream(), "image/webp")
                    : Results.NotFound());
            }

            endpoints.MapPost("api/v1/Attachment/UploadProductImage/{id:guid}", async (Guid id, HttpRequest request, IStringLocalizer<AppStrings> appLocalizer, CancellationToken cancellationToken) =>
            {
                if (WorkbenchClaims.UserOf(request.Headers.Authorization.ToString(), elevated: false) is null)
                    return Results.Unauthorized();

                var (content, imageType, problem) = await ReadImage(request, appLocalizer, cancellationToken);
                if (problem is not null)
                    return problem;

                SampleProductImages.Keep(id, content, imageType);
                return Results.Ok();
            });
        }
        //#endif

        //#if (multitenant == true)
        /// <summary>The sample tenants' logos (See WorkbenchTenantLogos), and the upload of one on App settings.</summary>
        public void MapTenantSampleEndpoints()
        {
            endpoints.MapGet($"api/v1/Attachment/GetAttachment/{{id:guid}}/{AttachmentKind.TenantLogo}", (Guid id, IWebHostEnvironment environment) =>
                WorkbenchTenantLogos.Find(id) is { } uploaded ? Results.File(uploaded.Content, uploaded.ContentType)
                : id == WorkbenchTenantLogos.BrandedTenantId ? Results.File(environment.WebRootFileProvider.GetFileInfo(WorkbenchTenantLogos.SampleFile).CreateReadStream(), "image/svg+xml")
                : Results.NotFound());

            endpoints.MapPost("api/v1/Attachment/UploadTenantLogo", async (HttpRequest request, IStringLocalizer<AppStrings> appLocalizer, CancellationToken cancellationToken) =>
            {
                if (WorkbenchClaims.TenantOf(request.Headers.Authorization.ToString()) is not { } tenantId)
                    return Results.Unauthorized();

                var (content, imageType, problem) = await ReadImage(request, appLocalizer, cancellationToken);
                if (problem is not null)
                    return problem;

                WorkbenchTenantLogos.Keep(tenantId, content, imageType);
                return Results.Ok();
            });
        }

        //#endif
        public void MapWorkbenchEndpoints()
        {
            endpoints.MapSettingsSampleEndpoints();
            //#if (signalR == true)
            endpoints.MapChatSampleEndpoints();
            //#endif
            //#if (multitenant == true)
            endpoints.MapTenantSampleEndpoints();
            //#endif
            //#if (module == "Admin" || module == "Sales")
            endpoints.MapProductSampleEndpoints();
            //#endif

            // The views listed in shots, as one zip of PNGs.
            endpoints.MapGet("api/screenshots/zip", async (string? shots, HttpContext context, WorkbenchScreenshotService screenshotService, WorkbenchScreenshotLimiter limiter, CancellationToken cancellationToken) =>
            {
                var entries = WorkbenchUrls.DecodeShots(shots)
                    .Select(shot => (Page: WorkbenchPageCatalog.Find(shot.PageKey), shot.Query))
                    .ToArray();

                if (entries.Length is 0 or > MaxScreenshotsPerArchive || entries.Any(entry => entry.Page is null))
                    return Results.BadRequest();

                if (limiter.TryAcquire(context, entries.Length) is false)
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);

                var captures = await CaptureAll(entries, (entry, token) => screenshotService.CapturePage(entry.Page!, entry.Query, token), cancellationToken);

                using var archiveStream = new MemoryStream();

                using (var archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    var index = 0;

                    foreach (var (png, fileName) in captures)
                    {
                        var entry = archive.CreateEntry($"{++index:00}-{fileName}", CompressionLevel.NoCompression);

                        await using var entryStream = await entry.OpenAsync(cancellationToken);
                        await entryStream.WriteAsync(png, cancellationToken);
                    }
                }

                var archiveName = entries.Select(entry => entry.Page!.Key).Distinct().Count() is 1 ? $"{entries[0].Page!.Key}-screenshots.zip" : "screenshots.zip";

                return Results.File(archiveStream.ToArray(), "application/zip", archiveName);
            });

            // One view as a PNG at the device's real pixel size.
            endpoints.MapGet("api/screenshots/{pageKey}", async (string pageKey, HttpContext context, WorkbenchScreenshotService screenshotService, WorkbenchScreenshotLimiter limiter, CancellationToken cancellationToken) =>
            {
                var page = WorkbenchPageCatalog.Find(pageKey);

                if (page is null)
                    return Results.NotFound();

                if (limiter.TryAcquire(context) is false)
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);

                var (png, fileName) = await screenshotService.CapturePage(page, context.Request.QueryString.Value, cancellationToken);

                return Results.File(png, "image/png", fileName);
            });

            // The home page's thumbnails, captured once per page, device kind and theme.
            endpoints.MapGet("api/thumbnails/{pageKey}", async (string pageKey, bool? phone, WorkbenchThemeMode? theme, HttpContext context, WorkbenchScreenshotService screenshotService) =>
            {
                var page = WorkbenchPageCatalog.Find(pageKey);

                if (page is null)
                    return Results.NotFound();

                var png = await screenshotService.GetThumbnail(page.Key, phone is true, theme is WorkbenchThemeMode.Dark ? WorkbenchThemeMode.Dark : WorkbenchThemeMode.Light);

                // Revalidated every time, so the home page shows a design change once the Workbench restarts.
                context.Response.Headers.CacheControl = "no-cache";

                return Results.File(png, "image/png");
            });

            // The views listed in shots and the page's comments, in one HTML or PDF file.
            endpoints.MapGet("api/review-sheet/{pageKey}", async (string pageKey,
                                                                 string? shots,
                                                                 string? format,
                                                                 HttpContext context,
                                                                 WorkbenchReviewAgent agent,
                                                                 WorkbenchScreenshotService screenshotService,
                                                                 WorkbenchScreenshotLimiter limiter,
                                                                 IStringLocalizer<WorkbenchStrings> localizer,
                                                                 CancellationToken cancellationToken) =>
            {
                var page = WorkbenchPageCatalog.Find(pageKey);
                var entries = WorkbenchUrls.DecodeShots(shots).Where(entry => entry.PageKey == page?.Key).ToArray();

                if (page is null || entries.Length is 0 or > MaxScreenshotsPerArchive)
                    return Results.BadRequest();

                if (limiter.TryAcquire(context, entries.Length) is false)
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);

                var views = await CaptureAll(entries, async (entry, token) => (WorkbenchScenario.Parse(entry.Query), (await screenshotService.CapturePage(page, entry.Query, token)).Png), cancellationToken);

                var threads = (await agent.GetThreads(cancellationToken)).Where(t => t.PageKey == page.Key).ToList();
                var review = (await agent.GetPages(cancellationToken)).GetValueOrDefault(page.Key);

                var html = WorkbenchReviewSheet.Build(page, views, threads, review, localizer);

                return format is "pdf"
                    ? Results.File(await screenshotService.RenderPdf(html, cancellationToken), "application/pdf", $"{page.Key}-review.pdf")
                    : Results.File(Encoding.UTF8.GetBytes(html), "text/html", $"{page.Key}-review.html");
            });

            // The accessibility and theme-color checks of one view, as JSON.
            endpoints.MapGet("api/checks/{pageKey}", async (string pageKey, HttpContext context, WorkbenchScreenshotService screenshotService, WorkbenchScreenshotLimiter limiter, CancellationToken cancellationToken) =>
            {
                var page = WorkbenchPageCatalog.Find(pageKey);

                if (page is null)
                    return Results.NotFound();

                if (limiter.TryAcquire(context) is false)
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);

                return Results.Text(await screenshotService.RunChecks(page, context.Request.QueryString.Value, cancellationToken), "application/json");
            });

            endpoints.MapReviewEndpoints();
            endpoints.MapCatalogEndpoints();
        }

        /// <summary>
        /// Maps the boards and the pages as bit CLI lists them for bit's VS Code extension, in the request's language. Like the
        /// review's, they answer only local requests in dev mode (see Program.Middlewares).
        /// </summary>
        private void MapCatalogEndpoints()
        {
            endpoints.MapGet("api/boards", (IStringLocalizer<WorkbenchStrings> localizer) => Results.Json(WorkbenchBoardCatalog.Groups.SelectMany(group => group.Boards).Select(board => new
            {
                board.Id,
                Page = WorkbenchUrls.Board(board.Id),
                Title = localizer[board.TitleKey].Value,
                Summary = localizer[board.SummaryKey].Value,
                Kind = board.Kind.ToString().ToLowerInvariant(),
                Group = localizer[WorkbenchBoardCatalog.TitleKeyOf(board.Kind)].Value,
                board.IconName,
                Date = board.Updated,
                Version = board.Version is { } version ? new { version.Number, version.At, Note = localizer[version.NoteKey].Value } : null
            }).ToArray()));

            // Each page's review status, or null for a page nobody has set one on.
            endpoints.MapGet("api/pages", async (IStringLocalizer<WorkbenchStrings> localizer, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                var reviews = await agent.GetPages(cancellationToken);

                return Results.Json(WorkbenchPageCatalog.Pages.Select(page => new
                {
                    page.Key,
                    Page = WorkbenchUrls.Page(page.Key),
                    Title = localizer[page.TitleKey].Value,
                    Group = localizer[page.CategoryKey].Value,
                    Status = reviews.GetValueOrDefault(page.Key)?.Status.ToString().ToLowerInvariant()
                }).ToArray());
            });
        }

        /// <summary>
        /// Maps the review document's relay and the HTTP review API. The relay takes only the Workbench's own
        /// connections; the API answers only local requests (see Program.Middlewares).
        /// </summary>
        private void MapReviewEndpoints()
        {
            // The circuits' copies of the review document sync with the server's copy here, proven by the relay's secret header.
            endpoints.MapBitBcrdtWebSocket(WorkbenchReviewRelay.Route,
                                           (context, documentId) => ValueTask.FromResult(WorkbenchReviewRelay.IsTrusted(context, documentId)),
                                           new() { DocumentHost = endpoints.ServiceProvider.GetRequiredService<BcrdtDocumentHost>() });

            var review = endpoints.MapGroup("api/review");

            // The query string that turns a link to this Workbench, like a tunnel's, into an invite whose comments reach the agent.
            review.MapGet("invite", () => Results.Json(new { query = $"{WorkbenchReviewers.QueryName}={WorkbenchReviewers.Key}" }));

            // The comments of the pages named in pages (keys separated by commas), or of every page; several chats each read their own.
            review.MapGet("", async (bool? includeDone, string? pages, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                return Results.Json(await agent.DescribeReview(includeDone is true, PageKeys(pages), cancellationToken));
            });

            // A long poll: answers once a reviewer adds, answers, resolves or reopens a comment on one of the pages, or the user asks for
            // the Workbench's public link or stops it, or with nothing within a minute.
            review.MapGet("wait", async (long? cursor, string? agent, string? pages, WorkbenchReviewAgent reviewAgent, CancellationToken cancellationToken) =>
            {
                var (next, threads, share) = await reviewAgent.Wait(AgentName(agent), cursor ?? 0, WorkbenchReviewSignal.MaxWait, cancellationToken, PageKeys(pages));

                return Results.Json(WorkbenchReviewJson.Describe(threads, null, next, share));
            });

            review.MapPost("{id}/reply", async (string id, WorkbenchReviewReplyRequest request, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Trim().Length > WorkbenchReviewDocument.MaxTextLength)
                    return Results.BadRequest($"A reply has a text of up to {WorkbenchReviewDocument.MaxTextLength} characters.");

                if (WorkbenchLostLetters.Check([request.Text]) is { } lost)
                    return Results.BadRequest(lost);

                return await agent.Reply(AgentName(request.Agent), id, request.Text, cancellationToken) ? Results.NoContent() : Results.NotFound();
            });

            review.MapPost("{id}/status", async (string id, WorkbenchReviewStatusRequest request, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                if (Enum.TryParse<WorkbenchReviewStatus>(request.Status, ignoreCase: true, out var status) is false)
                    return Results.BadRequest("A comment's status is open, working or done.");

                return await agent.SetStatus(AgentName(request.Agent), id, status, cancellationToken) ? Results.NoContent() : Results.NotFound();
            });

            review.MapPut("{id}/tasks", async (string id, WorkbenchReviewTasksRequest request, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                if (request.Tasks is not { Length: <= WorkbenchReviewDocument.MaxTasks } tasks || tasks.Any(t => string.IsNullOrWhiteSpace(t.Text) || t.Text.Trim().Length > WorkbenchReviewDocument.MaxTaskLength))
                    return Results.BadRequest($"Send the whole checklist as tasks: up to {WorkbenchReviewDocument.MaxTasks}, each with a text of up to {WorkbenchReviewDocument.MaxTaskLength} characters, or none to clear it.");

                if (WorkbenchLostLetters.Check([.. tasks.Select(t => t.Text)]) is { } lost)
                    return Results.BadRequest(lost);

                return await agent.SetTasks(AgentName(request.Agent), id, tasks, cancellationToken) ? Results.NoContent() : Results.NotFound();
            });

            review.MapPost("pages/{pageKey}/status", async (string pageKey, WorkbenchReviewStatusRequest request, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                if (Enum.TryParse<WorkbenchPageStatus>(request.Status, ignoreCase: true, out var status) is false)
                    return Results.BadRequest("A page's status is draft, inreview, approved or built.");

                return await agent.SetPageStatus(AgentName(request.Agent), pageKey, status, cancellationToken) ? Results.NoContent() : Results.NotFound();
            });

            review.MapGet("{id}/screenshot", async (string id, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                return await agent.Screenshot(id, cancellationToken) is { } shot ? Results.File(shot.Png, "image/png", shot.FileName) : Results.NotFound();
            });

            endpoints.MapProgressEndpoints();
            endpoints.MapShareEndpoints();
        }

        /// <summary>
        /// Maps what the agent does with the Workbench's public link, which it finds in the answers of its waits on the review
        /// and on its Progress task: take the request, send the link or what went wrong, and say the link has stopped. Like the
        /// review's, they answer only local requests in dev mode (see Program.Middlewares).
        /// </summary>
        private void MapShareEndpoints()
        {
            var share = endpoints.MapGroup("api/share");

            // Taken before bit share starts, so of several agents waiting only one makes the link; 409 when it's taken or gone.
            share.MapPost("{id}/claim", async (string id, WorkbenchShareRequest request, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                return await agent.ClaimShare(AgentName(request.Agent), id, cancellationToken) ? Results.NoContent() : Results.Conflict();
            });

            // The link bit share printed, or what went wrong; 409 when the request isn't this agent's to answer any more, as when the user stopped it.
            share.MapPost("{id}", async (string id, WorkbenchShareRequest request, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                var url = string.IsNullOrWhiteSpace(request.Url) ? null : request.Url.Trim();

                if (url is null ? string.IsNullOrWhiteSpace(request.Error) : IsPublicLink(url) is false)
                    return Results.BadRequest();

                return await agent.CompleteShare(AgentName(request.Agent), id, url, request.Error, cancellationToken) ? Results.NoContent() : Results.Conflict();
            });

            // The link's bit share stopped, as the user asked or on its own.
            share.MapDelete("{id}", async (string id, WorkbenchReviewAgent agent, CancellationToken cancellationToken) =>
            {
                return await agent.RemoveShare(id, cancellationToken) ? Results.NoContent() : Results.NotFound();
            });
        }

        /// <summary>
        /// Maps the agents' tasks of the Progress page: start, change, read, wait for the user and remove. Like the review's,
        /// they answer only local requests in dev mode (see Program.Middlewares).
        /// </summary>
        private void MapProgressEndpoints()
        {
            // Which copy of the project this Workbench runs from, as a chat in another worktree asks before it uses or restarts it,
            // and where it keeps the review and the picks made on the boards.
            endpoints.MapGet("api/workbench", () => Results.Json(new
            {
                WorkingTree = WorkbenchFolders.WorkingTree,
                WorkbenchFolders.Project,
                WorkbenchFolders.Branch,
                Data = WorkbenchFolders.Reviews,
                Boards = WorkbenchFolders.Boards,
                ProcessId = Environment.ProcessId,
                StartedAt = startedAt
            }));

            var progress = endpoints.MapGroup("api/progress");

            progress.MapGet("", async (WorkbenchProgressAgent agent, CancellationToken cancellationToken) =>
            {
                return Results.Json(WorkbenchProgressJson.DescribeList(await agent.GetTasks(cancellationToken)));
            });

            progress.MapPost("", async (WorkbenchProgressUpdate update, WorkbenchProgressAgent agent, CancellationToken cancellationToken) =>
            {
                var (id, problem) = await agent.Create(AgentName(update.Agent), update, cancellationToken);

                return id is null ? Results.BadRequest(problem) : Results.Created(WorkbenchUrls.ProgressTask(id), new { Id = id, Page = WorkbenchUrls.ProgressTask(id) });
            });

            progress.MapGet("{id}", async (string id, WorkbenchProgressAgent agent, CancellationToken cancellationToken) =>
            {
                return await agent.GetTask(id, cancellationToken) is { } task ? Results.Json(WorkbenchProgressJson.Describe(task)) : Results.NotFound(TaskIsGone);
            });

            progress.MapPatch("{id}", async (string id, WorkbenchProgressUpdate update, WorkbenchProgressAgent agent, CancellationToken cancellationToken) =>
            {
                var (found, problem) = await agent.Update(update.Agent, id, update, cancellationToken);

                return found is false ? Results.NotFound(TaskIsGone) : problem is null ? Results.NoContent() : Results.BadRequest(problem);
            });

            // A long poll: answers once the user answers, finishes a step of theirs or writes to the agent, or asks for the Workbench's
            // public link or stops it, or with nothing within a minute.
            progress.MapGet("{id}/wait", async (string id, long? cursor, string? agent, WorkbenchProgressAgent progressAgent, CancellationToken cancellationToken) =>
            {
                return await progressAgent.Wait(agent, id, cursor ?? 0, WorkbenchReviewSignal.MaxWait, cancellationToken) is { } result
                    ? Results.Json(WorkbenchProgressJson.DescribeWait(result.Cursor, result.Task, result.Events, result.Share))
                    : Results.NotFound(TaskIsGone);
            });

            progress.MapDelete("{id}", async (string id, WorkbenchProgressAgent agent, CancellationToken cancellationToken) =>
            {
                return await agent.Delete(id, cancellationToken) ? Results.NoContent() : Results.NotFound();
            });
        }
    }

    private static readonly DateTimeOffset startedAt = DateTimeOffset.UtcNow;

    private const string TaskIsGone = "This Workbench has no such task. The user may have deleted it, so ask them before you start it again.";

    /// <summary>
    /// The picture an app's page posts, as the image editor's result in a form or as BitFileUpload's file in the body, with its
    /// type; or what the server would answer when it isn't one it takes.
    /// </summary>
    private static async Task<(byte[] Content, string ImageType, IResult? Problem)> ReadImage(HttpRequest request, IStringLocalizer<AppStrings> appLocalizer, CancellationToken cancellationToken)
    {
        if (request.ContentLength > WorkbenchProfileImages.MaxBytes)
            return ([], string.Empty, Results.StatusCode(StatusCodes.Status413PayloadTooLarge));

        using var stream = new MemoryStream();

        if (request.HasFormContentType)
        {
            var file = (await request.ReadFormAsync(cancellationToken)).Files.FirstOrDefault();
            if (file is null)
                return ([], string.Empty, Results.BadRequest());

            await file.CopyToAsync(stream, cancellationToken);
        }
        else
        {
            await request.Body.CopyToAsync(stream, cancellationToken);
        }

        var content = stream.ToArray();

        if (content.Length is 0 || content.Length > WorkbenchProfileImages.MaxBytes)
            return ([], string.Empty, Results.BadRequest());

        // Only the images the app's page accepts, told by their bytes as the server tells them, and served as that type:
        // the picture's address answers anyone, so a page or a script sent as one would run on the Workbench's origin.
        // What the upload says it is counts for nothing, as BitFileUpload sends a slice of the file, which has no type.
        return WorkbenchProfileImages.ImageTypeOf(content) is { } imageType
            ? (content, imageType, null)
            : ([], string.Empty, Results.BadRequest(appLocalizer[nameof(AppStrings.UnsupportedImageFormat)].ToString()));
    }

    /// <summary>The page keys of a comma-separated list, or null for every page.</summary>
    private static HashSet<string>? PageKeys(string? pages)
    {
        return string.IsNullOrWhiteSpace(pages) ? null : [.. pages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }

    /// <summary>An https address the Workbench can show as a link and a QR code, short enough to keep.</summary>
    private static bool IsPublicLink(string url) => url.Length <= WorkbenchShareDocument.MaxUrlLength && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>The name the review shows the agent's changes under.</summary>
    private static string AgentName(string? agent) => string.IsNullOrWhiteSpace(agent) ? "Agent" : agent.Trim();

    /// <summary>Captures every entry at once, and stops the others as soon as one fails.</summary>
    private static async Task<TResult[]> CaptureAll<TEntry, TResult>(IEnumerable<TEntry> entries, Func<TEntry, CancellationToken, Task<TResult>> capture, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        return await Task.WhenAll(entries.Select(async entry =>
        {
            try
            {
                return await capture(entry, stop.Token);
            }
            catch
            {
                stop.Cancel();
                throw;
            }
        }));
    }
}
