//+:cnd:noEmit
using Bunit;
using Boilerplate.Client.Core.Components.Layout.Header;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Todo;

/// <summary>Each user of a device has offline data of their own on it, which goes to the server as theirs alone.</summary>
[TestClass]
public class OfflineTodoAccountsTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>The server saves what a request brings for the user its token names.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ASyncRequest_Should_LeaveOnlyWithTheTokenOfItsAccount()
    {
        Guid ownerId = Guid.NewGuid(), otherId = Guid.NewGuid();
        var signedInId = ownerId;

        var tokenProvider = A.Fake<IAuthTokenProvider>();
        A.CallTo(() => tokenProvider.GetAccessToken()).ReturnsLazily(() => AccessToken(signedInId));

        SentRequests sent = new();
        using HttpClient httpClient = new(new OfflineSyncHttpHandler(ownerId, new HttpClient(sent), tokenProvider
            //#if (multitenant == true)
            , new TestStorageService()
            //#endif
            ));

        using (var response = await httpClient.GetAsync("http://localhost/sync", TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        }

        signedInId = otherId;

        using (var response = await httpClient.GetAsync("http://localhost/sync", TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        Assert.AreEqual(AccessToken(ownerId), Assert.ContainsSingle(sent.Tokens));
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SigningOut_Should_TellOfChangesThatWait(bool hasUnsentChanges)
    {
        var userId = Guid.NewGuid();
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });
        var storage = ctx.Services.GetRequiredService<IStorageService>();
        await storage.SetItem("access_token", AccessToken(userId));
        if (hasUnsentChanges) await storage.SetItem($"offline_changes_{userId}", "true");

        var dialog = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignOutConfirmDialog>(dialog => dialog.Add(d => d.IsOpen, true)));

        dialog.WaitForAssertion(() => Assert.Contains(AppStrings.SignOutPrompt, dialog.Markup));
        Assert.AreEqual(hasUnsentChanges, dialog.Markup.Contains(AppStrings.SignOutKeepsUnsentChanges, StringComparison.Ordinal));
    }

    private static string AccessToken(Guid userId)
    {
        var claims = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["nameid"] = userId, ["exp"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds() / 60 * 60 });

        return $"e30.{Convert.ToBase64String(claims).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.";
    }

    private sealed class SentRequests : HttpMessageHandler
    {
        public List<string?> Tokens { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Tokens.Add(request.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
