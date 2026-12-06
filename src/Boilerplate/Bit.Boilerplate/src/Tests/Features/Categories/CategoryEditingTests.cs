using Bunit;
using System.Data.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Client.Core.Components.Pages.Categories;

namespace Boilerplate.Tests.Features.Categories;

/// <summary>
/// <c>DoNotParallelize</c>: a product is created through the real <c>ProductController.Create</c>, whose ShortId comes from
/// a coarse clock reading on a provider without its sequence, so two creates close together collide.
/// </summary>
[TestClass, DoNotParallelize, Retry(2)]
public class CategoryEditingTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// An admin who typed a category name and then clicks away, or presses back, keeps the modal and what she typed, even
    /// before the field lost focus. A category that still has products can't be deleted - refused with a reason through
    /// the api, and by the database itself when a product arrives between the api's check and its delete - so deleting it
    /// never takes its products along. And the list shows a category's real product count after an edit, rather than zero,
    /// which invites the delete.
    /// </summary>
    [TestMethod]
    public async Task CategoryEditing()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using (var ctx = server.CreateBunitContext())
        {
            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AddOrEditCategoryModal>());
            var modal = cut.FindComponent<AddOrEditCategoryModal>();

            await cut.InvokeAsync(() => modal.Instance.ShowModal(new CategoryDto { Id = Guid.NewGuid(), Name = "Tesla", Color = "#FFCD56" }));

            var nameInput = cut.WaitForElement($"input[placeholder='{AppStrings.EnterCategoryName}']", TimeSpan.FromSeconds(10));

            // Typed, not yet committed: no change event, which is all a user who types and then presses back has sent.
            await nameInput.InputAsync(new() { Value = "Tesla (edited)" });

            var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
            var before = navigationManager.Uri;

            await cut.InvokeAsync(() => navigationManager.NavigateTo("/"));

            Assert.AreEqual(before, navigationManager.Uri, "Leaving goes through with a typed name unsaved.");
            cut.WaitForAssertion(() => Assert.Contains(AppStrings.EditCategory, cut.Markup, "The modal closes, and the typed name is lost."), timeout: TimeSpan.FromSeconds(10));
            Assert.AreEqual("Tesla (edited)", cut.Find($"input[placeholder='{AppStrings.EnterCategoryName}']").GetAttribute("value"), "The typed name is lost.");
        }

        await using var client = server.CreateAppClient();
        // The seeded store admin of the default store: a privileged session, a selected store and ProductCatalog_Manage.
        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = "store-admin@bitfabric.co", Password = "12345678" }, TestContext.CancellationToken), "The store admin is asked for a second factor.");

        var categories = client.GetController<ICategoryController>();
        var products = client.GetController<IProductController>();

        var category = await categories.Create(new() { Id = Guid.CreateSequentialGuid(), Name = $"category-editing-{Guid.NewGuid():N}", Color = "#123456" }, TestContext.CancellationToken);
        var product = await products.Create(new() { Id = Guid.CreateSequentialGuid(), Name = $"category-editing-product-{Guid.NewGuid():N}", Price = 1_000M, CategoryId = category.Id }, TestContext.CancellationToken);

        try
        {
            var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => categories.Delete(category.Id, category.Version, TestContext.CancellationToken),
                "A category that still has products is deleted.");
            Assert.AreEqual(nameof(AppStrings.CategoryNotEmpty), refused.Key, "The admin isn't told the category still has products.");

            // What the api's check-then-delete leaves when a product arrives in between: the delete reaches the database.
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // Each provider raises its own type for a foreign key violation, and DbException is what they share.
                await Assert.ThrowsAsync<DbException>(() => dbContext.Categories.IgnoreQueryFilters().Where(c => c.Id == category.Id).ExecuteDeleteAsync(TestContext.CancellationToken),
                    "The database deletes a category that still has products.");
                Assert.IsTrue(await dbContext.Products.IgnoreQueryFilters().AnyAsync(p => p.Id == product.Id, TestContext.CancellationToken), "Deleting the category took its product along.");
            }

            var toUpdate = await categories.Get(category.Id, TestContext.CancellationToken);
            toUpdate.Color = "#00FF00";

            var updated = await categories.Update(toUpdate, TestContext.CancellationToken);
            Assert.AreEqual(1, updated.ProductsCount, "After an edit the category shows no products, which invites deleting it.");
        }
        finally
        {
            try
            {
                await products.Delete(product.Id, product.Version, CancellationToken.None);
                var latest = await categories.Get(category.Id, CancellationToken.None);
                await categories.Delete(latest.Id, latest.Version, CancellationToken.None);
            }
            catch (Exception) { }
        }
    }
}
