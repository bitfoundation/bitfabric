using System.Reflection;
using Bit.Fabric.Server.Api.Features.Attachments;
using Bit.Fabric.Server.Api.Infrastructure.Services;
using Bit.Fabric.Shared.Infrastructure.Attributes;
using Hangfire;

namespace Bit.Fabric.Tests.Features.Caching;

[TestClass, TestCategory("FastTest")]
public class ARefusedPurgeIsRetriedAsLongAsACopyLivesTests
{
    /// <summary>
    /// The CDN keeps a picture for days, the picture of an erased account among them, so a purge it refuses, such as over a
    /// weekend with an expired token, is sent again until no copy is left.
    /// </summary>
    [TestMethod]
    public void ARefusedPurge_Should_BeRetriedAsLongAsACopyLives()
    {
        var retry = typeof(ResponseCacheService).GetMethod(nameof(ResponseCacheService.PurgeCloudflareCache))!.GetCustomAttribute<AutomaticRetryAttribute>()!;
        var picture = typeof(AttachmentController).GetMethod(nameof(AttachmentController.GetAttachment))!.GetCustomAttribute<AppResponseCacheAttribute>()!;

        // Hangfire repeats the last delay.
        var retriedFor = TimeSpan.FromSeconds(Enumerable.Range(0, retry.Attempts).Sum(attempt => (long)retry.DelaysInSeconds[Math.Min(attempt, retry.DelaysInSeconds.Length - 1)]));

        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(Math.Max(picture.MaxAge, picture.SharedMaxAge)), retriedFor, "A refused purge is given up while the CDN still serves the picture.");
    }
}
