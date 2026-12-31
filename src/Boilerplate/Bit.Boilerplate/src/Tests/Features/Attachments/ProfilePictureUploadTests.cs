using Bit.Bmage;
using System.IO.Pipelines;
using System.Net.Http.Headers;
using Microsoft.JSInterop;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Server.Api.Features.Attachments;

namespace Boilerplate.Tests.Features.Attachments;

[TestClass]
public class ProfilePictureUploadTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A user uploads a profile picture in any format the page offers. <c>GetAttachment</c> serves it to anyone holding the
    /// user's id, so it is stored without the photo's location and camera data, upright and with its colors, and served
    /// small. A new picture replaces the old one. A picture that is too small, can't be decoded, or is in another format -
    /// an svg can carry script - is refused with a reason, and the picture the user had stays exactly as it was.
    /// </summary>
    [TestMethod]
    public async Task ProfilePictureUpload()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        var httpClient = client.HttpClient;

        try
        {
            var exif = new BmageExifData(
                primary: new BmageExifDirectory().With(BmageExifTag.Software, BmageExifValue.FromString("boilerplate-test")),
                gps: new BmageExifDirectory().With(BmageExifTag.GpsLatitudeRef, BmageExifValue.FromString("N")));
            var photoWithLocation = TestImageFactory.Solid(TestImageFactory.Teal, 512, 512, BmageImageFormat.Jpeg, new BmageImageMetadata(exif));
            Assert.IsNotNull((await TestImageFactory.ReadMetadata(photoWithLocation))?.Exif, "The photo carries no EXIF, so this step proves nothing.");

            await Upload(httpClient, photoWithLocation);

            foreach (var kind in new[] { AttachmentKind.UserProfileImageSmall, AttachmentKind.UserProfileImageOriginal })
            {
                Assert.IsNull((await TestImageFactory.ReadMetadata(await Download(httpClient, userId, kind)))?.Exif, $"The {kind} is public with the photo's GPS location in it.");
            }

            // A phone stores its pixels sideways with a tag that says how to turn them, which goes with the rest of the EXIF.
            var sidewaysPhoto = TestImageFactory.Asset("sideways-600x300.jpg");
            Assert.AreEqual(BmageOrientation.Rotate90, TestImageFactory.Identify(sidewaysPhoto).Orientation, "The photo isn't sideways, so this step proves nothing.");

            await Upload(httpClient, sidewaysPhoto);

            var uprightOriginal = await Download(httpClient, userId, AttachmentKind.UserProfileImageOriginal);
            var uprightInfo = TestImageFactory.Identify(uprightOriginal);
            Assert.AreEqual((300, 600), (uprightInfo.Width, uprightInfo.Height), "The phone photo is shown lying on its side.");
            Assert.IsFalse((await TestImageFactory.ReadMetadata(uprightOriginal))?.IccProfile.IsEmpty ?? true, "The photo lost its color profile, and a wide-gamut photo looks washed out.");

            foreach (var format in AttachmentController.AllowedImageFormats)
            {
                var image = format is BmageImageFormat.Avif or BmageImageFormat.Gif
                    ? TestImageFactory.Asset($"teal-512.{format.ToString().ToLowerInvariant()}")
                    : TestImageFactory.Solid(TestImageFactory.Teal, 512, 512, format);

                await Upload(httpClient, image);

                var original = TestImageFactory.Identify(await Download(httpClient, userId, AttachmentKind.UserProfileImageOriginal));
                Assert.AreEqual((512, 512), (original.Width, original.Height), $"A {format} picture isn't kept at its full size.");

                var small = TestImageFactory.Identify(await Download(httpClient, userId, AttachmentKind.UserProfileImageSmall));
                Assert.IsLessThan(original.Width, small.Width, $"The {format} picture served beside a name is the full-size one.");
            }

            // A new picture replaces the old one in place, rather than a second one being added or the old one still served.
            await Upload(httpClient, TestImageFactory.Solid(TestImageFactory.Red, 512, 512));
            var red = await Download(httpClient, userId, AttachmentKind.UserProfileImageSmall);

            await Upload(httpClient, TestImageFactory.Solid(TestImageFactory.Blue, 512, 512));
            var current = await Download(httpClient, userId, AttachmentKind.UserProfileImageSmall);

            Assert.AreNotSequenceEqual(red, current, "The old picture is still served after a new one was uploaded.");
            Assert.AreEqual(2, await CountAttachments(server, userId), "A new picture is added beside the old one rather than replacing it.");

            var garbage = new byte[1024];
            Array.Fill(garbage, (byte)'x');

            foreach (var (what, bytes) in new (string, byte[])[]
            {
                ("a picture too small to show", TestImageFactory.Solid(TestImageFactory.Green, 100, 100)),
                ("bytes that are no picture", garbage),
                ("an svg", """<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512"><rect width="512" height="512" fill="red"/></svg>"""u8.ToArray()),
                ("a PostScript file", "%!PS-Adobe-3.0\n%%BoundingBox: 0 0 512 512\nnewpath 0 0 moveto 512 512 lineto stroke showpage\n"u8.ToArray()),
                ("a TIFF", [0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]),
            })
            {
                var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => Upload(httpClient, bytes), $"Uploading {what} isn't refused as bad input.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(refused.Message), $"The user isn't told why {what} was refused.");

                Assert.AreSequenceEqual(current, await Download(httpClient, userId, AttachmentKind.UserProfileImageSmall), $"Refusing {what} changed the picture the user had.");
            }

            Assert.AreEqual(2, await CountAttachments(server, userId), "A refused upload removed the picture the user had.");
            Assert.IsTrue(await HasProfileImage(server, userId), "A refused upload left the profile pointing at a picture that isn't there.");
        }
        finally
        {
            try
            {
                using var _ = await httpClient.DeleteAsync("api/v1/Attachment/DeleteUserProfileImage", CancellationToken.None);
            }
            catch (Exception) { }
        }
    }

    /// <summary>A picked file can be read once, so an upload renews an expired token first rather than after a 401.</summary>
    [TestMethod]
    public async Task AnUploadAfterTheTokenExpired_Should_Succeed()
    {
        var accessTokenLifetime = TimeSpan.FromSeconds(5);

        await using var server = new AppTestServer();
        await server.Build(
            // A device's app, whose JavaScript runs: without it the app never refreshes a token (See AuthDelegatingHandler).
            configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Scoped(_ => A.Fake<IJSRuntime>())),
            configureTestConfiguration: configuration => configuration["Identity:BearerTokenExpiration"] = accessTokenLifetime.ToString())
            .Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);

        await Task.Delay(accessTokenLifetime + TimeSpan.FromSeconds(1), TestContext.CancellationToken);

        await using var picked = PipeReader.Create(new MemoryStream(TestImageFactory.Solid(TestImageFactory.Teal, 512, 512))).AsStream();
        using var fileContent = new StreamContent(picked);
        await Upload(client.HttpClient, fileContent);

        Assert.IsTrue(await HasProfileImage(server, userId));
    }

    private async Task Upload(HttpClient httpClient, byte[] imageBytes)
    {
        using var fileContent = new ByteArrayContent(imageBytes);
        await Upload(httpClient, fileContent);
    }

    private async Task Upload(HttpClient httpClient, HttpContent fileContent)
    {
        using var form = new MultipartFormDataContent();
        // What the caller says the file is; the server judges its content.
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", "picture.png");

        using var response = await httpClient.PostAsync("api/v1/Attachment/UploadUserProfileImage", form, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<byte[]> Download(HttpClient httpClient, Guid userId, AttachmentKind kind)
    {
        return await httpClient.GetByteArrayAsync($"api/v1/Attachment/GetAttachment/{userId}/{kind}", TestContext.CancellationToken);
    }

    private async Task<int> CountAttachments(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attachments.CountAsync(attachment => attachment.Id == userId, TestContext.CancellationToken);
    }

    private async Task<bool> HasProfileImage(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<User>().Where(user => user.Id == userId).Select(user => user.HasProfileImage).SingleAsync(TestContext.CancellationToken);
    }
}
