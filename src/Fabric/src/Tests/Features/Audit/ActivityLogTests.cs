using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;

namespace Bit.Fabric.Tests.Features.Audit;

/// <summary>The activity log's sign-in rows and the New sign-in message (See bitfabric-internal/specs/audit-log.md), through the app's own clients.</summary>
[TestClass]
public class ActivityLogTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task SignInsAndFailedSignInsReachTheAccountsOwnerOnly()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var other = await TestUser.Create(server, cancellationToken);

        await using (var stranger = server.CreateAppClient())
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => stranger.AuthManager.SignIn(new() { Email = user.Email, Password = $"wrong-{user.Password}" }, cancellationToken));
        }

        await using var owner = server.CreateAppClient();
        Assert.IsFalse(await owner.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken), "The user is asked for a second factor.");

        var mine = (await owner.GetController<IAuditController>().WithQuery(new ODataQuery { OrderBy = "At desc" }.ToString()!).GetMine(cancellationToken)).Items!;

        var signIn = mine.First(row => row.Action is AuditAction.SignedIn);
        Assert.AreEqual("Password", Change(signIn, "Method").After, "The sign-in row doesn't say a password was used.");
        Assert.AreEqual(user.Id, signIn.UserId);

        var failed = mine.Single(row => row.Action is AuditAction.SignInFailed);
        Assert.AreEqual("WrongPassword", Change(failed, "Reason").After, "The failed sign-in doesn't say why it failed.");
        Assert.IsNull(failed.UserId, "A failed sign-in is credited to someone.");
        Assert.AreEqual(user.Id, failed.AboutUserId);
        Assert.IsNotNull(failed.Ip, "The owner doesn't see where a failed sign-in on their account came from.");

        Assert.IsTrue(mine.All(row => row.UserId == user.Id || row.AboutUserId == user.Id), "The user sees a row about someone else.");
        Assert.DoesNotContain(row => row.AboutUserId == other.Id, mine, "The user sees another user's activity.");
    }

    [TestMethod]
    public async Task ASignInFromANewIpSendsOneNewSignInMessage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);

        // The account's earlier sign-ins came from elsewhere.
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries
                .Where(e => e.UserId == user.Id && e.Action == AuditAction.SignedIn)
                .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Ip, "203.0.113.7"), cancellationToken);
        }

        await using (var client = server.CreateAppClient())
        {
            await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);
        }

        await server.WaitForCapturedEmail(user.Email, captured => captured.Kind is CapturedEmailKind.NewSignIn, cancellationToken);

        await using (var client = server.CreateAppClient())
        {
            await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);

            var signIns = (await client.GetController<IAuditController>().WithQuery(new ODataQuery { OrderBy = "At desc" }.ToString()!).GetMine(cancellationToken)).Items!
                .Where(row => row.Action is AuditAction.SignedIn).ToArray();

            Assert.IsFalse(signIns[0].Alerted, "Signing in again from the same IP sent another New sign-in message.");
            Assert.IsTrue(signIns[1].Alerted, "The sign-in from the new IP doesn't say it sent a New sign-in message.");
        }

        var alerts = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Count(captured => captured.Kind is CapturedEmailKind.NewSignIn && captured.IsTo(user.Email));
        Assert.AreEqual(1, alerts, "A sign-in from a new IP sends one New sign-in email, and the next one from it none.");
    }

    private static AuditChangeDto Change(AuditEntryDto row, string field) => row.Changes.Single(change => change.Field == field);
}
