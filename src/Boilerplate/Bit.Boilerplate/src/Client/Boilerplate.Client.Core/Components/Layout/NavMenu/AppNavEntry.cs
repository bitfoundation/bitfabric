namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// What an <see cref="AppNavItem"/> and an <see cref="AppNavGroup"/> share: they render nothing themselves, but tell the
/// <see cref="AppNavMenu"/> they are declared in that they are there, from the moment they render until they are gone, so an
/// entry wrapped in <c>AuthorizeView</c> is in the menu only for someone it lets through.
/// </summary>
public abstract class AppNavEntry : ComponentBase, IDisposable
{
    private object? registeredState;

    [CascadingParameter] public AppNavMenu? Menu { get; set; }

    /// <summary>The group the entry is declared in, if any.</summary>
    [CascadingParameter] public AppNavGroup? Group { get; set; }

    [Parameter, EditorRequired] public string Text { get; set; } = default!;

    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// One line about the page, or for a group what it gives the user, which a menu with room for it shows under the name.
    /// </summary>
    [Parameter] public string? Line { get; set; }

    /// <summary>Tells apart two entries of one menu with the same address, or two groups with the same name.</summary>
    [Parameter] public string? Key { get; set; }

    /// <summary>What identifies the entry in its menu's declaration (See <see cref="AppNavMenu"/>): its key, address or name.</summary>
    internal virtual string Identity => Key ?? Text;

    /// <summary>What the menu draws of the entry, so a render that changes none of it leaves the menu as it is.</summary>
    protected virtual object State => (Text, IconName, Line, Key);

    protected override void OnParametersSet()
    {
        var state = State;

        if (registeredState is null)
        {
            Menu?.Register(this);
        }
        else if (Equals(state, registeredState) is false)
        {
            Menu?.Update();
        }

        registeredState = state;
    }

    public void Dispose()
    {
        Menu?.Unregister(this);
        GC.SuppressFinalize(this);
    }
}
