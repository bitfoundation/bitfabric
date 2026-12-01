namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The "Star us" card. The extension stars bitfoundation/bitplatform and bitfoundation/bitfabric with
/// PUT /user/starred/{owner}/{repo} through the GitHub CLI's sign-in, whose repo scope covers starring, and only when the
/// user presses the button; without one it asks VS Code's own GitHub sign-in for public_repo first. Starred, the card says
/// so, and its X hides it for good.
/// </summary>
public partial class StarCard
{
    /// <summary>Starred already before this view, as GET /user/starred/{owner}/{repo} would tell.</summary>
    [Parameter] public bool WasStarred { get; set; }

    /// <summary>Whether the GitHub CLI is signed in to github.com, as bit CLI's setup leaves it.</summary>
    [Parameter] public bool HasGitHub { get; set; }

    private static readonly string[] Repositories = ["bitfoundation/bitplatform", "bitfoundation/bitfabric"];

    private bool isStarring;

    private bool IsStarred => WasStarred || Store.IsStarred;

    private async Task Star()
    {
        isStarring = true;

        try
        {
            await ScenarioState.Save(CurrentCancellationToken);
            await Task.Delay(HasGitHub ? 500 : 1200, CurrentCancellationToken);
            Store.Star();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            isStarring = false;
        }
    }
}
