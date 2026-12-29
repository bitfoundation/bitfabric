using System.Collections.Concurrent;

namespace Boilerplate.LandingPage.Tests.Infrastructure;

public sealed class FakeAppStore : HttpMessageHandler
{
    public ConcurrentQueue<Uri> Requests { get; } = new();

    public int RatingCount { get; init; } = 1280;

    public TimeSpan Delay { get; init; }

    public TaskCompletionSource Asked { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request.RequestUri!);
        Asked.TrySetResult();

        await Task.Delay(Delay, cancellationToken);

        var json = $$"""
            {"resultCount":1,"results":[{"trackName":"Sample","averageUserRating":{{(RatingCount is 0 ? "0" : "4.66")}},"userRatingCount":{{RatingCount}},"version":"3.2.0","currentVersionReleaseDate":"2026-10-01T08:00:00Z","fileSizeBytes":"48220160","minimumOsVersion":"16.0","trackViewUrl":"https://apps.apple.com/app/id1"}]}
            """;

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
    }
}
