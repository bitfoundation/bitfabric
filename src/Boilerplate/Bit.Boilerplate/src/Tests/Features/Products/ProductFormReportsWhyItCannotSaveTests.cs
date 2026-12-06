//+:cnd:noEmit
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Client.Core.Components.Pages.Products;

namespace Boilerplate.Tests.Features.Products;

[TestClass, Retry(2)]
public class ProductFormReportsWhyItCannotSaveTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The product form says why it can't save: a field it refuses shows a message naming the limit, rather than Save
    /// silently doing nothing; and a product it failed to load shows an error, never an editable form over a product that
    /// doesn't exist, whose every save then fails. Rendered in memory, the api answered by the test server.
    /// </summary>
    [TestMethod]
    public async Task ProductFormReportsWhyItCannotSave()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using (var ctx = server.CreateBunitContext())
        {
            await SignIn(ctx);

            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AddOrEditProductPage>());
            cut.WaitForAssertion(() => Assert.IsNotEmpty(cut.FindComponents<EditForm>()), timeout: TimeSpan.FromSeconds(30));

            var editContext = cut.FindComponent<EditForm>().Instance.EditContext!;
            var product = (ProductDto)editContext.Model;

            // Through the model: the rich text editor is JavaScript, and has nothing to do with what is checked.
            product.Name = new string('x', 5000);
            product.DescriptionHTML = new string('x', 5000);

            Assert.IsFalse(await cut.InvokeAsync(editContext.Validate), "An over-long name and description pass validation, so nothing here is checked.");

            foreach (var field in new[] { nameof(ProductDto.Name), nameof(ProductDto.DescriptionHTML) })
            {
                var message = editContext.GetValidationMessages(editContext.Field(field)).FirstOrDefault();
                Assert.IsNotNull(message, $"An over-long {field} is refused without a message.");

                cut.WaitForAssertion(() => Assert.Contains(message, cut.Markup, $"Save does nothing, and the form doesn't say why: the message about {field} isn't shown."), timeout: TimeSpan.FromSeconds(10));
            }

            var nameLimit = typeof(ProductDto).GetProperty(nameof(ProductDto.Name))!.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.MaxLengthAttribute), inherit: true)
                .Cast<System.ComponentModel.DataAnnotations.MaxLengthAttribute>().Single().Length;
            Assert.Contains($"{nameLimit}", editContext.GetValidationMessages(editContext.Field(nameof(ProductDto.Name))).First(), "The message about a name that is too long doesn't say how long it may be.");
        }

        await using (var ctx = server.CreateBunitContext())
        {
            await SignIn(ctx);

            // An id that names no product fails the load the way a transient error does.
            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AddOrEditProductPage>(page => page.Add(x => x.Id, Guid.NewGuid())));

            cut.WaitForAssertion(() => Assert.Contains("could not be loaded", cut.Markup), timeout: TimeSpan.FromSeconds(30));
            Assert.IsEmpty(cut.FindComponents<EditForm>(), "A product that failed to load is shown as an editable form, whose every save fails.");
        }
    }

    private async Task SignIn(BunitContext ctx)
    {
        string email = TestData.DefaultTestEmail, password = TestData.DefaultTestPassword;
        //#if (multitenant == true)
        // The seeded store admin of the default store: a privileged session, a selected store and ProductCatalog_Manage.
        (email, password) = ("store-admin@bitfabric.co", "12345678");
        //#endif

        var requiresTwoFactor = await ctx.Services.GetRequiredService<AuthManager>().SignIn(new() { Email = email, Password = password }, TestContext.CancellationToken);

        Assert.IsFalse(requiresTwoFactor, "The admin is asked for a second factor.");
    }
}
