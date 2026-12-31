using System.Security.Cryptography;
using FluentStorage;
using Boilerplate.Server.Api.Features.OfflineSync;

namespace Boilerplate.Tests.Features.Todo;

// DoNotParallelize: it changes the environment, which is one for the whole process.
[TestClass, DoNotParallelize]
public class OfflineTodoFilesStayWithTheirEnvironmentTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The daily clean-up deletes the stored files its own database doesn't know, so where Test and Production share a
    /// storage, neither lists the photos of the other's to-do items.
    /// </summary>
    [TestMethod]
    public async Task SyncedFiles_Should_StayWithTheirEnvironment()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var environment = AppEnvironment.Current;

        try
        {
            var store = new SyncedFilesStore(StorageFactory.Disk(Path.Combine(folder, "storage")), Path.Combine(folder, "uploads"));
            byte[] photo = [1, 2, 3];
            var sha256 = Convert.ToHexStringLower(SHA256.HashData(photo));

            AppEnvironment.Set("Test");
            await store.AppendAsync("upload", offset: 0, new MemoryStream(photo), limit: photo.Length, TestContext.CancellationToken);
            Assert.IsTrue(await store.CompleteAsync("upload", sha256, TestContext.CancellationToken));
            Assert.HasCount(1, await store.ListAsync(TestContext.CancellationToken).ToArrayAsync(TestContext.CancellationToken));

            AppEnvironment.Set("Production");
            Assert.IsEmpty(await store.ListAsync(TestContext.CancellationToken).ToArrayAsync(TestContext.CancellationToken));
        }
        finally
        {
            AppEnvironment.Set(environment);
            Directory.Delete(folder, recursive: true);
        }
    }
}
