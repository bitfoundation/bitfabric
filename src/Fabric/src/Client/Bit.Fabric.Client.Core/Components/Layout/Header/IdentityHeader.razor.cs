namespace Bit.Fabric.Client.Core.Components.Layout.Header;

public partial class IdentityHeader : AppComponentBase
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [AutoInject] private ThemeService themeService = default!;
    [AutoInject] private CultureService cultureService = default!;
    [AutoInject] private ClientCoreSettings clientCoreSettings = default!;


    private BitDropdownItem<string>[] cultures = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            cultures = CultureInfoManager.SupportedCultures
                        .Select(sc => new BitDropdownItem<string> { Value = sc.Culture.Name, Text = sc.DisplayName })
                        .ToArray();
        }
    }


    private async Task ToggleTheme()
    {
        await themeService.ToggleTheme();
    }

    private async Task OnCultureChanged(string? cultureName)
    {
        await cultureService.ChangeCulture(cultureName);
    }
}
