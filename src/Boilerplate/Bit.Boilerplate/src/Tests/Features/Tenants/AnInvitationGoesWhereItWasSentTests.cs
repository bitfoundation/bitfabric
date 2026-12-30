using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class AnInvitationGoesWhereItWasSentTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>Someone found by her email isn't texted too, whether the inviter typed no number or one that isn't hers.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AnInvitationByEmail_Should_NotBeTextedToo(bool typesAnotherNumber)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var inviteeClient = server.CreateAppClient();
        var (inviteeEmail, inviteeId) = await TestAccountUtils.CreateAndSignIn(inviteeClient, cancellationToken);
        var phoneNumber = $"+1{Random.Shared.Next(200, 1000)}{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 9000)}";
        var typedNumber = typesAnotherNumber ? $"+1{Random.Shared.Next(200, 1000)}{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 9000)}" : null;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == inviteeId)
                .ExecuteUpdateAsync(user => user.SetProperty(u => u.PhoneNumber, phoneNumber), cancellationToken);
        }

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, _) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        var tenants = adminClient.GetController<ITenantController>();
        var tenant = await tenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        await tenants.InviteUser(new() { Email = inviteeEmail, PhoneNumber = typedNumber }, cancellationToken);

        await server.WaitForCapturedEmail(inviteeEmail, email => email.Kind is CapturedEmailKind.TenantInvitation, cancellationToken);
        Assert.IsEmpty(server.ApiApp.Services.GetRequiredService<SmsCaptureStore>().Captured.Where(sms => sms.PhoneNumber == phoneNumber || sms.PhoneNumber == typedNumber));
    }

    /// <summary>
    /// An address typed wrong leaves a stranger able to enter, so the admin sees each open invitation and can take it back.
    /// Someone who left can come back the same way, until their invitation is taken back too.
    /// </summary>
    [TestMethod]
    public async Task AnOpenInvitation_Should_BeListedAndTakenBack()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var inviteeClient = server.CreateAppClient();
        var (inviteeEmail, inviteeId) = await TestAccountUtils.CreateAndSignIn(inviteeClient, cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, _) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        var tenants = adminClient.GetController<ITenantController>();
        var other = await tenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        var tenant = await tenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);

        await Enter(other.Id);
        Assert.IsEmpty(await tenants.GetInvitations(cancellationToken));
        await Enter(tenant.Id);

        await tenants.InviteUser(new() { Email = inviteeEmail }, cancellationToken);
        var invitation = (await tenants.GetInvitations(cancellationToken)).Single();
        Assert.AreEqual(inviteeId, invitation.UserId);
        Assert.IsFalse(invitation.HasLeft);

        await Enter(other.Id);
        Assert.IsEmpty(await tenants.GetInvitations(cancellationToken), "A tenant's admin sees who another tenant invited.");
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => tenants.TakeInvitationBack(inviteeId, cancellationToken));
        await Enter(tenant.Id);

        await tenants.TakeInvitationBack(inviteeId, cancellationToken);
        Assert.IsEmpty(await tenants.GetInvitations(cancellationToken));
        Assert.DoesNotContain(tenant.Id, await TenantsOfInvitee(), "An invitation taken back still lets them in.");

        await tenants.InviteUser(new() { Email = inviteeEmail }, cancellationToken);
        Assert.IsTrue(await inviteeClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));
        Assert.IsEmpty(await tenants.GetInvitations(cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => tenants.TakeInvitationBack(inviteeId, cancellationToken), "A member was removed as an invitation.");

        await TestAccountUtils.Elevate(inviteeClient, inviteeEmail, cancellationToken);
        await inviteeClient.GetController<IUserController>().LeaveTenant(tenant.Id, cancellationToken);
        Assert.IsTrue((await tenants.GetInvitations(cancellationToken)).Single().HasLeft);

        await tenants.TakeInvitationBack(inviteeId, cancellationToken);
        Assert.DoesNotContain(tenant.Id, await TenantsOfInvitee(), "Someone who left can still come back.");

        async Task Enter(Guid tenantId)
        {
            Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenantId, cancellationToken));
            await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        }

        async Task<IEnumerable<Guid>> TenantsOfInvitee()
            => (await inviteeClient.GetController<IUserController>().GetTenants(cancellationToken)).Select(t => t.Id);
    }

    /// <summary>The list and the log show the address the inviter typed, never the name of an account that hasn't joined.</summary>
    [TestMethod]
    public async Task AnInvitation_Should_NameItsInviteeOnlyOnceTheyJoin()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var inviteeClient = server.CreateAppClient();
        var (inviteeEmail, inviteeId) = await TestAccountUtils.CreateAndSignIn(inviteeClient, cancellationToken);
        var newEmail = $"{Guid.NewGuid():N}@example.com";

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == inviteeId)
                .ExecuteUpdateAsync(user => user.SetProperty(u => u.FullName, "Sara Private"), cancellationToken);
        }

        await using var adminClient = server.CreateAppClient();
        var (tenants, tenantId, adminId) = await EnterOwnTenant(adminClient, cancellationToken);

        await tenants.InviteUser(new() { Email = inviteeEmail }, cancellationToken);
        await tenants.InviteUser(new() { Email = newEmail }, cancellationToken);

        var invitations = await tenants.GetInvitations(cancellationToken);
        Assert.AreSequenceEqual(new[] { inviteeEmail, newEmail }, invitations.Select(invitation => invitation.DisplayName), SequenceOrder.InAnyOrder);
        var newUserId = invitations.Single(invitation => invitation.InvitedAs == newEmail).UserId;

        Assert.AreSequenceEqual(new[] { $"Invited Tenant {adminId}: Email  > {inviteeEmail}" }, await RowsAbout(inviteeId));
        Assert.AreSequenceEqual(new[] { $"Invited Tenant {adminId}: Email  > {newEmail}" }, await RowsAbout(newUserId), "The account an invitation makes has rows besides the invitation's.");

        // ---- Sent again, it is the same invitation ----
        await tenants.InviteUser(new() { Email = inviteeEmail }, cancellationToken);
        Assert.HasCount(2, await tenants.GetInvitations(cancellationToken));
        Assert.HasCount(2, await RowsAbout(inviteeId));
        await server.WaitForBackgroundJobsToComplete(cancellationToken);
        Assert.HasCount(2, server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Where(email => email.Kind is CapturedEmailKind.TenantInvitation && email.IsTo(inviteeEmail)));

        await tenants.TakeInvitationBack(newUserId, cancellationToken);
        Assert.AreEqual($"InvitationTakenBack Tenant {adminId}: Email {newEmail} > ", (await RowsAbout(newUserId)).Last());
        Assert.HasCount(2, await RowsAbout(newUserId));

        // ---- Joining and leaving are the invitee's own ----
        Assert.IsTrue(await inviteeClient.AuthManager.SwitchTenant(tenantId, cancellationToken));
        Assert.AreEqual($"MemberAdded Tenant {inviteeId}: Member  > Sara Private", (await RowsAbout(inviteeId)).Last());
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => tenants.InviteUser(new() { Email = inviteeEmail }, cancellationToken), "A member was invited.");

        await TestAccountUtils.Elevate(inviteeClient, inviteeEmail, cancellationToken);
        await inviteeClient.GetController<IUserController>().LeaveTenant(tenantId, cancellationToken);
        Assert.AreEqual($"MemberRemoved Tenant {inviteeId}: Member Sara Private > ", (await RowsAbout(inviteeId)).Last());

        // ---- Someone who left can be invited back ----
        Assert.IsNull((await tenants.GetInvitations(cancellationToken)).Single().InvitedAs);
        await tenants.InviteUser(new() { Email = inviteeEmail }, cancellationToken);
        var again = (await tenants.GetInvitations(cancellationToken)).Single();
        Assert.IsTrue(again.HasLeft);
        Assert.AreEqual(inviteeEmail, again.InvitedAs);

        async Task<string[]> RowsAbout(Guid userId)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries
                .Where(row => row.AboutUserId == userId && (row.TenantId == tenantId || row.UserId == adminId))
                .OrderBy(row => row.At).ToListAsync(cancellationToken);

            return [.. rows.Where(row => row.Action is not AuditAction.SignedIn)
                .Select(row => $"{row.Action} {row.ItemType} {row.UserId}: {string.Join(", ", row.Changes.Select(change => $"{change.Field} {change.Before} > {change.After}"))}")];
        }
    }

    /// <summary>Each invitation is an email or a text to whomever its sender names, so one person sends only so many in 24 hours, those sent again included.</summary>
    [TestMethod]
    public async Task InvitationsPastTheDaysNumber_Should_BeRefused()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["Identity:MaxInvitationsPerDay"] = "2").Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (tenants, tenantId, adminId) = await EnterOwnTenant(adminClient, cancellationToken);
        var (first, second) = ($"{Guid.NewGuid():N}@example.com", $"{Guid.NewGuid():N}@example.com");

        await tenants.InviteUser(new() { Email = first }, cancellationToken);
        await tenants.InviteUser(new() { Email = first }, cancellationToken);

        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => tenants.InviteUser(new() { Email = second }, cancellationToken));
        Assert.AreEqual(nameof(AppStrings.MaxInvitationsReached), refused.Key);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.IsFalse(await dbContext.Users.AnyAsync(user => user.Email == second, cancellationToken), "A refused invitation made an account.");

            var dayAgo = DateTimeOffset.UtcNow.AddDays(-1).AddMinutes(-1);
            await dbContext.AuditEntries.Where(row => row.UserId == adminId && row.Action == AuditAction.Invited)
                .ExecuteUpdateAsync(row => row.SetProperty(r => r.At, dayAgo), cancellationToken);
        }

        await tenants.InviteUser(new() { Email = second }, cancellationToken);
        Assert.HasCount(2, await tenants.GetInvitations(cancellationToken));
    }

    private static async Task<(ITenantController Tenants, Guid TenantId, Guid AdminId)> EnterOwnTenant(AppClient adminClient, CancellationToken cancellationToken)
    {
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        var tenants = adminClient.GetController<ITenantController>();
        var tenant = await tenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        return (tenants, tenant.Id, adminId);
    }
}
