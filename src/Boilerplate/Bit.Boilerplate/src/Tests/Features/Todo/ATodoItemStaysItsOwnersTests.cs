using Boilerplate.Shared.Features.Todo;
using Boilerplate.Server.Api.Features.Identity.Models;

namespace Boilerplate.Tests.Features.Todo;

[TestClass]
public class ATodoItemStaysItsOwnersTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>Someone who knows the id of another user's item can't read, change or delete it, and is told no more than for an id that doesn't exist.</summary>
    [TestMethod]
    public async Task AnotherUsersItem_Should_NotBeFound()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        await using var otherClient = server.CreateAppClient();
        var ownersItems = await SignInWithTodos(server, ownerClient, cancellationToken);
        var othersItems = await SignInWithTodos(server, otherClient, cancellationToken);

        var item = await ownersItems.Create(new() { Id = Guid.CreateVersion7().ToString(), Title = "Mine" }, cancellationToken);

        Assert.IsEmpty(await othersItems.Get(cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => othersItems.Get(item.Id!, cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => othersItems.Update(new() { Id = item.Id, Title = "Yours" }, cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => othersItems.Delete(item.Id!, cancellationToken));

        Assert.AreEqual("Mine", (await ownersItems.Get(item.Id!, cancellationToken)).Title);
    }

    private static async Task<ITodoItemController> SignInWithTodos(AppTestServer server, AppClient client, CancellationToken cancellationToken)
    {
        var user = await TestUser.Create(server, cancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.AddAsync(new UserClaim { UserId = user.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Todo.Todo_Manage_Self }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);

        return client.GetController<ITodoItemController>();
    }
}
