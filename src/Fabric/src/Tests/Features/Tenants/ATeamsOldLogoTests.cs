using Bit.Fabric.Server.Api;
using Bit.Fabric.Server.Api.Features.Attachments;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using FluentStorage.Storage;
using Microsoft.AspNetCore.OutputCaching;

namespace Bit.Fabric.Tests.Features.Tenants;

[TestClass]
public class ATeamsOldLogoTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(false, DisplayName = "replaced")]
    [DataRow(true, DisplayName = "removed")]
    public async Task It_Should_StayUntilTheStatusPagesThatShowItArePurged(bool removed)
    {
        var cancellationToken = TestContext.CancellationToken;
        var purges = new WhatThePurgeFinds();

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => services.Replace(ServiceDescriptor.Singleton<IOutputCacheStore>(purges))).Start(cancellationToken);

        await using var client = await SignInWithATeam(server);
        var team = (await client.GetController<ITenantController>().GetCurrentTenant(cancellationToken))!;
        var slug = await AddStatusPage(server, team.Id);

        await UploadLogo();
        var oldLogo = (await client.GetController<ITenantController>().GetCurrentTenant(cancellationToken))!.LogoId!.Value;

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var blobs = scope.ServiceProvider.GetRequiredService<IStore>();
        var path = AttachmentController.GetFilePath(scope.ServiceProvider.GetRequiredService<ServerApiSettings>(), oldLogo, AttachmentKind.TeamLogo);
        Assert.IsTrue(await blobs.ObjectExists(path, cancellationToken), "The control: the logo isn't stored.");

        purges.OnPurge = async tag =>
        {
            if (tag.Contains(slug)) purges.Found.Add(await blobs.ObjectExists(path));
        };

        if (removed)
        {
            await client.GetController<IAttachmentController>().DeleteTeamLogo(cancellationToken);
        }
        else
        {
            await UploadLogo();
        }

        Assert.IsFalse(await blobs.ObjectExists(path, cancellationToken), "The control: the old logo is kept.");
        Assert.AreEqual("True", string.Join(", ", purges.Found), "While the page is still cached, the logo it shows is already gone.");

        async Task UploadLogo()
        {
            var file = new ByteArrayContent(TestImageFactory.Solid(TestImageFactory.Red, 256, 256));
            file.Headers.ContentType = new("image/png");
            using MultipartFormDataContent form = new() { { file, "file", "logo.png" } };
            using var response = await client.HttpClient.PostAsync("api/v1/Attachment/UploadTeamLogo", form, cancellationToken);
            response.EnsureSuccessStatusCode();
        }
    }

    private async Task<AppClient> SignInWithATeam(AppTestServer server)
    {
        var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);

        var team = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}"[..20], Title = "Test team" }, TestContext.CancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(team.Id, TestContext.CancellationToken));

        return client;
    }

    private async Task<string> AddStatusPage(AppTestServer server, Guid tenantId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var slug = $"team-{Guid.NewGuid():N}"[..20];

        Server.Api.Features.Projects.Models.Project project = new() { Id = Guid.CreateVersion7(), TenantId = tenantId, Name = "Customer app", CreatedOn = now };
        ProjectMonitoring monitoring = new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Environment = ProjectMonitoring.Production,
            Address = "https://customer.example",
            ServerAddress = "https://customer.example",
            Name = "Customer app",
            CreatedOn = now,
            LastCheckedAt = now,
            Health = ProjectHealth.Operational,
            ConnectionStatus = ProjectConnectionStatus.Connected
        };
        Bit.Fabric.Server.Api.Features.Monitoring.Models.StatusPage page = new() { Id = Guid.CreateVersion7(), MonitoringId = monitoring.Id, TenantId = tenantId, Slug = slug, IsPublished = true, Languages = ["en-US"] };

        await dbContext.AddRangeAsync(project, monitoring, page);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return slug;
    }

    /// <summary>Stores nothing, and lets the test look around at the moment of each purge.</summary>
    private sealed class WhatThePurgeFinds : IOutputCacheStore
    {
        public Func<string, Task>? OnPurge { get; set; }

        public List<bool> Found { get; } = [];

        public async ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            if (OnPurge is not null) await OnPurge(tag);
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
