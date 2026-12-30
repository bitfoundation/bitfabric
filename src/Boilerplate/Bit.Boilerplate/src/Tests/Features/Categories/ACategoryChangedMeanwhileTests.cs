using Bunit;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Client.Core.Components.Pages.Categories;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Categories;

[TestClass]
public class ACategoryChangedMeanwhileTests
{
    /// <summary>Somebody else changed the category since the list was read: the list is read again, so opening it once more saves.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ASaveThatIsRefused_Should_ReadTheListAgain()
    {
        var readAgain = 0;
        var categoryController = A.Fake<ICategoryController>();
        A.CallTo(() => categoryController.Update(A<CategoryDto>._, A<CancellationToken>._)).Throws(new ConflictException());

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(categoryController));

        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AddOrEditCategoryModal>(modal => modal.Add(x => x.OnSave, () => readAgain++)));
        await cut.InvokeAsync(() => cut.FindComponent<AddOrEditCategoryModal>().Instance.ShowModal(new() { Id = Guid.NewGuid(), Name = "Lighting", Color = "#FFCD56", Version = 1 }));

        await cut.WaitForElement("form").SubmitAsync();

        Assert.AreEqual(1, readAgain);
        Assert.HasCount(1, cut.FindAll("form"), "The dialog closes as if the category was saved.");
    }
}
