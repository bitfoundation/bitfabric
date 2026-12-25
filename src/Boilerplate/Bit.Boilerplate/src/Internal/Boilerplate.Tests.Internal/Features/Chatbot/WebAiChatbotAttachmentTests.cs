using Boilerplate.Shared.Features.Products;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Chatbot;

/// <summary>
/// Showing the assistant a picture - one of the deployment's own product photos rather than a fixture, pulled from
/// the same database the answer is checked against, so no binary is committed and what it shows is one this shop sells.
/// <para>
/// The file input is set directly rather than clicking the paperclip, which opens the OS file dialog - not the app's
/// and not Playwright's to drive.
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebAiChatbotAttachmentTests : AppTestBase
{
    private const string Question = "What is in this picture?";

    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task Assistant_Should_DescribeAProductImage_TheUserAttached()
    {
        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        // Unfiltered: the products belong to the deployment's store tenant, and this host carries no tenant of its own.
        var products = await dbContext.Products.IgnoreQueryFilters()
            .Where(product => product.Images.Any())
            .OrderBy(product => product.ShortId)
            .Select(product => new
            {
                product.Id,
                Name = product.Name!,
                Image = product.Images.OrderBy(image => image.Order).Select(image => new ProductImageDto { Id = image.Id, AltText = image.AltText }).First()
            })
            .ToArrayAsync(TestContext.CancellationToken);

        Assert.IsNotEmpty(products, "No product in the deployment's database has a picture, so there is no photo of a real product to show the assistant.");

        // A picture's row outlives a file the storage no longer has, so the photo is the first one that still downloads.
        var product = products[0];
        byte[]? image = null;
        using (var httpClient = new HttpClient())
        {
            foreach (var candidate in products)
            {
                using var response = await httpClient.GetAsync(candidate.Image.GetMediumUrl(new Uri(DeployedApps.Sales)), TestContext.CancellationToken);
                if (response.IsSuccessStatusCode is false)
                    continue;

                product = candidate;
                image = await response.Content.ReadAsByteArrayAsync(TestContext.CancellationToken);
                break;
            }
        }

        Assert.IsNotNull(image, $"None of the {products.Length} products with a picture has one the deployment still serves.");

        var imageFile = Path.Combine(Path.GetTempPath(), $"{product.Id}.webp");
        await File.WriteAllBytesAsync(imageFile, image, TestContext.CancellationToken);

        var page = await OpenApp(App.Sales);

        await WaitUntilInteractive(page);

        // Sending an image uploads it first, and that upload needs an account (See AppAiChat.UploadImage).
        await SignIn(page, WillowUser.Email, WillowUser.Password);

        var panel = await AiChatPanel.Open(page);

        await panel.AttachmentInput.SetInputFilesAsync(imageFile);

        // The file showing in the composer is the panel saying it took it; without it the message goes up as text alone.
        await Expect(panel.PendingAttachment(Path.GetFileName(imageFile))).ToBeVisibleAsync();

        var answer = await panel.Ask(Question);

        await AiAnswerJudge.AssertAnswer(Question,
            $"""
            The assistant describes what it was shown a photograph of, and what it says is consistent with this product:
            "{product.Name}", pictured as "{product.Image.AltText}". It need not name the product exactly - recognising
            what kind of thing it is counts - but it must be talking about what is in the picture. Saying it cannot see
            an image, or describing something else, fails.
            """,
            answer, TestContext.CancellationToken);
    }
}
