using Boilerplate.Server.Api.Features.Identity.Configurations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Admins change and delete the rights the seeded user groups start with, so a migration that adds one must not touch the
/// others. EF Core tells the seeded rows apart by their ids.
/// </summary>
[TestClass]
public class SeededRightsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ASeededRightsIdDependsOnNoOtherRow()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var seededRows = scope.ServiceProvider.GetRequiredService<AppDbContext>().GetService<IDesignTimeModel>().Model.FindEntityType(typeof(RoleClaim))!.GetSeedData().ToList();

        Assert.IsNotEmpty(seededRows);

        foreach (var row in seededRows)
        {
            var (type, value) = ((string)row[nameof(RoleClaim.ClaimType)]!, (string)row[nameof(RoleClaim.ClaimValue)]!);

            Assert.AreEqual(RoleClaimConfiguration.GetSeedId((Guid)row[nameof(RoleClaim.RoleId)]!, type, value), (int)row[nameof(RoleClaim.Id)]!, $"{type}={value}");
        }

        // Databases hold rows with these ids, so the way an id is made can't change either.
        var membersRoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8");
        Assert.AreEqual(-1436897786, RoleClaimConfiguration.GetSeedId(membersRoleId, AppClaimTypes.FEATURES, AppFeatures.Todo.Todo_Manage_Self));
        Assert.AreEqual(RoleClaimConfiguration.GetSeedId(membersRoleId, AppClaimTypes.MAX_PRIVILEGED_SESSIONS, "5"), RoleClaimConfiguration.GetSeedId(membersRoleId, AppClaimTypes.MAX_PRIVILEGED_SESSIONS, "9"), "A quota's new number is the same row.");
    }
}
