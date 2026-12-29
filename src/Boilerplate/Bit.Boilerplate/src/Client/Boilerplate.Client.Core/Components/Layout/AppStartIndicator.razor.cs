namespace Boilerplate.Client.Core.Components.Layout;

/// <summary>
/// Says that the app behind a page is still starting, or that it couldn't, until it runs. Server.Web's host page renders it for a page that turns interactive.
/// </summary>
public partial class AppStartIndicator
{
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
}
