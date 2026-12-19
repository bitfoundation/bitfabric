// [mirror] the top of every page - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/Header/Header.razor.cs
namespace Bit.Fabric.LandingPage.Client.Components.Layout.Header;

/// <summary>The top of every page: the top bar (LandingTopBar), then the page's title.</summary>
public partial class LandingHeader
{
    [AutoInject] private LandingAddresses addresses = default!;

    private LandingMenuSection[] sections = [];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        sections = LandingMenuSections.Create(Localizer, addresses);
    }
}
