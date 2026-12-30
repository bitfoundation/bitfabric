using Boilerplate.Shared.Features.Categories;
using Microsoft.AspNetCore.Components.Forms;

namespace Boilerplate.Client.Core.Components.Pages.Categories;

public partial class AddOrEditCategoryModal
{
    [AutoInject] ICategoryController categoryController = default!;

    [Parameter] public EventCallback OnSave { get; set; }

    private bool isOpen;
    private bool isSaving;
    private bool isColorPickerOpen;
    private static readonly string[] presetColors = ["#FFCD56", "#FF6384", "#4BC0C0", "#FF9124", "#2B88D8", "#C7E0F4"];
    private CategoryDto category = new();
    private EditForm editForm = default!;
    private AppDataAnnotationsValidator validatorRef = default!;

    private bool isChanged => editForm?.EditContext?.IsModified() is true;

    public async Task ShowModal(CategoryDto categoryToShow)
    {
        await InvokeAsync(async () =>
        {
            isOpen = true;
            categoryToShow.Patch(category);
            StateHasChanged();
        });
    }

    private async Task Save()
    {
        if (isSaving) return;

        isSaving = true;

        try
        {
            if (category.Id == default)
            {
                await categoryController.Create(category, CurrentCancellationToken);
            }
            else
            {
                await categoryController.Update(category, CurrentCancellationToken);
            }

            await OnSave.InvokeAsync();
            isOpen = false;
        }
        catch (ResourceValidationException e)
        {
            validatorRef.DisplayErrors(e);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);

            // Somebody else changed or deleted it: the list behind the dialog shows it as it is now.
            if (e is ConflictException or ResourceNotFoundException) await OnSave.InvokeAsync();
        }
        finally
        {
            isSaving = false;
        }
    }
}
