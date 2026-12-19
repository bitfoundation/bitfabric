using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;

namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// The app's menu, declared in razor (MainLayout.razor) as <see cref="AppNavItem"/>s and <see cref="AppNavGroup"/>s, each
/// shown or hidden by wrapping it in <c>AuthorizeView</c> and able to take a template of its own. It draws them as the
/// project's module calls for: the nav panel (AppNavPanel), or with the Sales module a bar at the top (AppTopBar).
/// </summary>
public partial class AppNavMenu
{
    private static readonly AuthenticationState anyone = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly List<AppNavEntry> entries = [];
    private readonly HashSet<string> soughtIdentities = [];
    private Dictionary<string, int> declaredOrder = [];

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>An entry showed up, changed or went: what the menu draws is <see cref="GetEntries"/> again.</summary>
    public event Action? Changed;

    /// <summary>
    /// Below 960px the menu stays closed until it is opened: the nav panel by the header's menu button, the top bar's sections
    /// in the sheet its own button opens. So there its entries, and the nav panel, render right after the page is first painted.
    /// </summary>
    private bool entriesDeferred;

    /// <summary>MainLayout's declaration is the same delegate on each of its renders (See AppShell.GetParametersRenderKey).</summary>
    protected override object? GetParametersRenderKey() => ChildContent;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        entriesDeferred = PerfMarks.Off("defer") is false && JSRuntime.IsNarrowWindow();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        if (entriesDeferred is false) return;

        // A render asked for here would run in the same browser task as the first one, before the browser paints it.
        await Task.Delay(1);
        entriesDeferred = false;
        StateHasChanged();
    }

    /// <summary>
    /// The entries shown, in the order they are declared in: the top level, each group with its own. A group none of whose
    /// entries shows is left out.
    /// </summary>
    public IReadOnlyList<AppNavNode> GetEntries()
    {
        // An entry the declaration was last read without, such as one an @if brought in since: read again, once for each.
        if (entries.Count(entry => declaredOrder.ContainsKey(entry.Identity) is false && soughtIdentities.Add(entry.Identity)) > 0)
        {
            declaredOrder = ReadDeclaredOrder();
        }

        return NodesOf(null);
    }

    internal void Register(AppNavEntry entry)
    {
        entries.Add(entry);
        Changed?.Invoke();
    }

    internal void Unregister(AppNavEntry entry)
    {
        if (entries.Remove(entry))
        {
            Changed?.Invoke();
        }
    }

    internal void Update() => Changed?.Invoke();

    private List<AppNavNode> NodesOf(AppNavGroup? group)
    {
        // OrderBy keeps the order they showed up in for entries the declaration doesn't name, such as one in a template of a component of the app's own.
        return [.. entries.Where(entry => entry.Group == group)
                          .OrderBy(entry => declaredOrder.TryGetValue(entry.Identity, out var position) ? position : int.MaxValue)
                          .Select(entry => new AppNavNode(entry, entry is AppNavGroup child ? NodesOf(child) : []))
                          .Where(node => node.Entry is not AppNavGroup || node.Children.Count > 0)];
    }

    /// <summary>
    /// Where each entry stands in the declaration, whether it shows or not. An entry renders, and so tells this menu it is
    /// there, only once the AuthorizeView around it lets it through, which can be long after the entries around it, so the
    /// order they show up in says nothing about where they are declared. The declaration is read for it instead: run into
    /// a builder of its own, never rendered, and walked depth first, into every AuthorizeView's and every group's content.
    /// </summary>
#pragma warning disable BL0006 // The frames of a builder this method owns and never renders, read for the entries' order alone.
    private Dictionary<string, int> ReadDeclaredOrder()
    {
        Dictionary<string, int> order = [];

        if (ChildContent is not null)
        {
            Read(ChildContent, order);
        }

        return order;
    }

    private static void Read(RenderFragment fragment, Dictionary<string, int> order)
    {
        using var builder = new RenderTreeBuilder();
        fragment(builder);
        var frames = builder.GetFrames();

        for (var i = 0; i < frames.Count; i++)
        {
            var frame = frames.Array[i];

            if (frame.FrameType is RenderTreeFrameType.Component && frame.ComponentType.IsAssignableTo(typeof(AppNavEntry)))
            {
                string? key = null, url = null, text = null;

                for (var j = i + 1; j < i + frame.ComponentSubtreeLength && frames.Array[j].FrameType is RenderTreeFrameType.Attribute; j++)
                {
                    var attribute = frames.Array[j];
                    switch (attribute.AttributeName)
                    {
                        case nameof(AppNavEntry.Key): key = attribute.AttributeValue as string; break;
                        case nameof(AppNavItem.Url): url = attribute.AttributeValue as string; break;
                        case nameof(AppNavEntry.Text): text = attribute.AttributeValue as string; break;
                    }
                }

                var identity = key ?? (frame.ComponentType.IsAssignableTo(typeof(AppNavItem)) ? url : text);
                if (identity is not null)
                {
                    order.TryAdd(identity, order.Count);
                }
            }
            else if (frame.FrameType is RenderTreeFrameType.Attribute)
            {
                switch (frame.AttributeValue)
                {
                    case RenderFragment content:
                        Read(content, order);
                        break;
                    case RenderFragment<AuthenticationState> authorized:
                        Read(authorized(anyone), order);
                        break;
                }
            }
        }
    }
#pragma warning restore BL0006
}

/// <summary>An entry the menu shows, with the entries of a group under it.</summary>
public sealed record AppNavNode(AppNavEntry Entry, IReadOnlyList<AppNavNode> Children);
