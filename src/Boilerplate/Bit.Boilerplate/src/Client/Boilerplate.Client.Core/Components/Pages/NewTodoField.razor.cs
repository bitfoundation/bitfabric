namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>Adds a to-do item. What is typed stays in here until then, so that a letter doesn't render the whole list.</summary>
public partial class NewTodoField
{
    private string title = string.Empty;
    private BitTextField field = default!;

    [Parameter] public bool Disabled { get; set; }

    /// <summary>Gets the title. Not wrapped with WrapHandled: when it throws, the title comes back to the field.</summary>
    [Parameter, EditorRequired] public EventCallback<string> OnAdd { get; set; }

    private async Task Add()
    {
        if (Disabled || string.IsNullOrWhiteSpace(title)) return;

        var addedTitle = title;
        title = ""; // Before it's saved, so a second Enter adds nothing and what is typed next stays.

        try
        {
            await OnAdd.InvokeAsync(addedTitle);
        }
        catch
        {
            if (string.IsNullOrWhiteSpace(title)) title = addedTitle;
            throw;
        }

        CurrentCancellationToken.ThrowIfCancellationRequested(); // The page may be left by now.
        await field.FocusAsync();
    }
}
