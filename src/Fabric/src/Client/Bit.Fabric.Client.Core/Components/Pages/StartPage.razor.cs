namespace Bit.Fabric.Client.Core.Components.Pages;

/// <summary>
/// The app's address alone leads to the projects of whoever is signed in, and to the sign-in page, which returns there, for
/// anyone else (bitfabric-internal/specs/home-page.md): the native apps start here too.
/// </summary>
public partial class StartPage
{
    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        // A navigation while prerendering throws, and the page would answer 500: the interactive render sends the visitor on.
        if (InPrerenderSession) return;

        if (Routes.TakeStartedByLink()) return;

        var user = (await AuthenticationStateTask).User;
        var projects = CultureInfoManager.GetCurrentCultureUrl(PageUrls.Projects);

        NavigationManager.NavigateTo(user.IsAuthenticated()
            ? projects
            : $"{CultureInfoManager.GetCurrentCultureUrl(PageUrls.SignIn)}?return-url={Uri.EscapeDataString(PageUrls.Projects)}", replace: true);
    }
}
