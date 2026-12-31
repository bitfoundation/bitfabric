using Bunit;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Client.Core.Components.Pages.Categories;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Categories;

[TestClass]
public class ANewCategoryTests
{
    /// <summary>Only a name is typed: the cursor is in its field, and the color saved is one that shows in the lists and charts.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ANewCategory_Should_NeedNothingButAName()
    {
        var categoryController = A.Fake<ICategoryController>();

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(categoryController));

        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AddOrEditCategoryModal>());
        await cut.InvokeAsync(() => cut.FindComponent<AddOrEditCategoryModal>().Instance.ShowModal(new()));

        var name = cut.WaitForElement($"input[placeholder='{AppStrings.EnterCategoryName}']");
        Assert.IsTrue(name.HasAttribute("autofocus"));

        await name.InputAsync(new() { Value = "Decor" });
        await cut.Find("form").SubmitAsync();

        A.CallTo(() => categoryController.Create(A<CategoryDto>.That.Matches(category => category.Name == "Decor" && category.Color == "#FFCD56"), A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }
}
