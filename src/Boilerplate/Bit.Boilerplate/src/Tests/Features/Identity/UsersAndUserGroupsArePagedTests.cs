using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The Users and User groups pages read their rows a page at a time: the server returns one page with how many rows match,
/// searches every row, not only the ones loaded, and tells when each user was last seen; a user group's members, and the
/// users who could join it, are paged the same way.
/// </summary>
[TestClass]
public class UsersAndUserGroupsArePagedTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task UsersAndUserGroupsArePaged()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        // Three users of this test's own, each signed in on a device of their own.
        var users = new List<(string Email, Guid Id)>();
        for (var i = 0; i < 3; i++)
        {
            await using var userClient = server.CreateAppClient();
            users.Add(await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken));
        }

        var userManagement = adminClient.GetController<IUserManagementController>();
        var onlyTheseUsers = string.Join(" or ", users.Select(u => $"Id eq {u.Id}"));

        // Two pages of two: each with the total, and together every user once.
        var firstPage = await userManagement.WithQuery(new ODataQuery { Filter = onlyTheseUsers, OrderBy = "Email asc", Top = 2 }.ToString()!).GetUsers(cancellationToken);
        var secondPage = await userManagement.WithQuery(new ODataQuery { Filter = onlyTheseUsers, OrderBy = "Email asc", Top = 2, Skip = 2 }.ToString()!).GetUsers(cancellationToken);

        Assert.AreEqual(3, firstPage.TotalCount);
        Assert.HasCount(2, firstPage.Items);
        Assert.AreEqual(3, secondPage.TotalCount);
        Assert.HasCount(1, secondPage.Items);
        Assert.AreSequenceEqual(users.Select(u => u.Id).Order(), firstPage.Items.Concat(secondPage.Items).Select(u => u.Id).Order());

        // The search box's query, as the list sends it: any of the fields, whatever the case.
        var (searchedEmail, searchedId) = users[1];
        var search = new AppPagedListRequest(searchedEmail.ToUpperInvariant(), 0, 30, cancellationToken)
            .ToODataQuery($"{nameof(UserDto.FullName)} asc", nameof(UserDto.FullName), nameof(UserDto.Email), nameof(UserDto.PhoneNumber), nameof(UserDto.UserName));
        var found = await userManagement.WithQuery(search).GetUsers(cancellationToken);

        Assert.AreEqual(1, found.TotalCount);
        Assert.AreEqual(searchedId, found.Items.Single().Id);

        // Signed in a moment ago, so seen a moment ago; with every session revoked, not seen at all.
        var seenOn = found.Items.Single().LastSeenOn;
        Assert.IsNotNull(seenOn, "A signed-in user wasn't seen.");
        Assert.IsLessThan(TimeSpan.FromMinutes(5), DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(seenOn.Value));

        await userManagement.RevokeAllUserSessions(searchedId, cancellationToken);
        Assert.IsNull((await userManagement.WithQuery(search).GetUsers(cancellationToken)).Items.Single().LastSeenOn, "A user without a session was still seen.");

        // A new user group has no members; one joins, and is then a member and no longer one who could join.
        var roles = adminClient.GetController<IRoleManagementController>();
        var role = await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"paged-{Guid.NewGuid():N}" }, cancellationToken);

        try
        {
            var everyone = new ODataQuery { Top = 30 }.ToString()!;
            var (memberEmail, memberId) = users[0];
            var theMember = new ODataQuery { Filter = $"Id eq {memberId}" }.ToString()!;

            Assert.AreEqual(0, (await roles.WithQuery(everyone).GetMembers(role.Id, cancellationToken)).TotalCount);
            Assert.AreEqual(1, (await roles.WithQuery(theMember).GetNonMembers(role.Id, cancellationToken)).TotalCount);

            await roles.ToggleUserRole(new() { RoleId = role.Id, UserId = memberId }, cancellationToken);

            var members = await roles.WithQuery(everyone).GetMembers(role.Id, cancellationToken);
            Assert.AreEqual(1, members.TotalCount);
            Assert.AreEqual(memberEmail, members.Items.Single().Email);
            Assert.IsNotNull(members.Items.Single().LastSeenOn, "A member's presence is missing from the group's list.");
            Assert.AreEqual(0, (await roles.WithQuery(theMember).GetNonMembers(role.Id, cancellationToken)).TotalCount);
        }
        finally
        {
            await roles.Delete(role.Id, CancellationToken.None);
        }
    }
}
