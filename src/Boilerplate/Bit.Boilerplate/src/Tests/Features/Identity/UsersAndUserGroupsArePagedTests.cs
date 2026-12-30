using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>Users, a user group's members and the users who could join it are paged and searched on the server.</summary>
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

        var users = new List<(string Email, Guid Id)>();
        for (var i = 0; i < 3; i++)
        {
            await using var userClient = server.CreateAppClient();
            users.Add(await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken));
        }

        var userManagement = adminClient.GetController<IUserManagementController>();
        var onlyTheseUsers = string.Join(" or ", users.Select(u => $"Id eq {u.Id}"));

        var firstPage = await userManagement.WithQuery(new ODataQuery { Filter = onlyTheseUsers, OrderBy = "Email asc", Top = 2 }.ToString()!).GetUsers(cancellationToken);
        var secondPage = await userManagement.WithQuery(new ODataQuery { Filter = onlyTheseUsers, OrderBy = "Email asc", Top = 2, Skip = 2 }.ToString()!).GetUsers(cancellationToken);

        Assert.AreEqual(3, firstPage.TotalCount);
        Assert.HasCount(2, firstPage.Items);
        Assert.AreEqual(3, secondPage.TotalCount);
        Assert.HasCount(1, secondPage.Items);
        Assert.AreSequenceEqual(users.Select(u => u.Id).Order(), firstPage.Items.Concat(secondPage.Items).Select(u => u.Id).Order());

        var (searchedEmail, searchedId) = users[1];
        var search = UserDto.ListQuery(searchedEmail.ToUpperInvariant(), 0, 30);
        var found = await userManagement.WithQuery(search).GetUsers(cancellationToken);

        Assert.AreEqual(1, found.TotalCount);
        Assert.AreEqual(searchedId, found.Items.Single().Id);

        // ---- However the name is typed: without its accents and half-space, and with the other keyboard's yeh and kaf ----
        // ---- And the phone number: with or without its country code, spaces and signs, and in Persian digits ----
        var number = Random.Shared.Next(10_000_000, 99_999_999).ToString();
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var searchedUser = await dbContext.Users.SingleAsync(user => user.Id == searchedId, cancellationToken);
            searchedUser.FullName = "José Işık علي ملك\u200Cزاده";
            searchedUser.PhoneNumber = $"+316{number}";
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        foreach (var typed in (string[])["jose", "JOSÉ IŞIK", "isik", "علی", "ملکزاده", "ملك\u200Cزاده",
            $"+316{number}", $"06 {number[..4]} {number[4..]}", $"0031 6 {number[..4]}-{number[4..]}", string.Concat($"06{number}".Select(digit => (char)('۰' + (digit - '0'))))])
        {
            var matches = await userManagement.WithQuery(UserDto.ListQuery(typed, 0, 30)).GetUsers(cancellationToken);
            Assert.Contains(searchedId, matches.Items.Select(user => user.Id), $"\"{typed}\" doesn't find the user.");
        }

        Assert.AreEqual(0, (await userManagement.WithQuery(UserDto.ListQuery($"nobody {Guid.NewGuid():N}", 0, 30)).GetUsers(cancellationToken)).TotalCount);

        var seenOn = found.Items.Single().LastSeenOn;
        Assert.IsNotNull(seenOn, "A signed-in user wasn't seen.");
        Assert.IsLessThan(TimeSpan.FromMinutes(5), DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(seenOn.Value));

        await userManagement.RevokeAllUserSessions(searchedId, cancellationToken);
        Assert.IsNull((await userManagement.WithQuery(search).GetUsers(cancellationToken)).Items.Single().LastSeenOn, "A user without a session was still seen.");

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
