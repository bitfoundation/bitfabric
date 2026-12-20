using Bit.Fabric.LandingPage.Client.Components.Common.Logos;

namespace Bit.Fabric.LandingPage.Client.Components.Common;

/// <summary>
/// The sign-in providers' logos by name, for the home page's film that draws them (<c>AppHomeFilm.Logo</c>). The films'
/// library can't reference the landing page, so whoever plays a film, the landing page or the Workbench, hands it these.
/// </summary>
public static class SignInLogo
{
    public static RenderFragment<string> Fragment { get; } = brand => builder =>
    {
        var icon = brand switch
        {
            "google" => typeof(GoogleIcon),
            "apple" => typeof(AppleIcon),
            "github" => typeof(GitHubIcon),
            "twitter" => typeof(TwitterIcon),
            "facebook" => typeof(FacebookIcon),
            _ => null
        };

        if (icon is null)
            return;

        builder.OpenComponent(0, icon);
        builder.CloseComponent();
    };
}
