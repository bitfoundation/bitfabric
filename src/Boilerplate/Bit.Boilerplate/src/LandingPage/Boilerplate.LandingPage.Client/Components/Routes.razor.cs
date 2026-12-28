using Bit.Butil;

namespace Boilerplate.LandingPage.Client.Components;

public partial class Routes
{
    [AutoInject] private NavigationManager navigationManager = default!;
    [AutoInject] private LocalStorage localStorage = default!;

    private async Task OnNavigateAsync(NavigationContext context)
    {
        if (RendererInfo.IsInteractive is false)
            return;

        var (culture, _) = LandingCultures.Split(navigationManager.ToAbsoluteUri(context.Path).AbsolutePath);

        // WebAssembly started in one culture with only its resources, so a link into the other language reloads the page
        if (culture.Name != CultureInfo.CurrentUICulture.Name)
        {
            // Whoever picks a language isn't offered another one
            await localStorage.SetItem(LanguageSuggestion.DismissedKey, "true");
            navigationManager.NavigateTo(context.Path, forceLoad: true);
        }
    }
}
