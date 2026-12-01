namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The "Star it on GitHub" card: the user stars "bit" with one click, and that is all they see. Behind it, the extension
/// stars bitfoundation/bitplatform and bitfoundation/bitfabric with PUT /user/starred/{owner}/{repo} through the GitHub
/// CLI's sign-in, whose repo scope covers starring, and only when the user presses the button; without one it asks VS
/// Code's own GitHub sign-in for public_repo first. Starred, the card says so, and its X hides it for good.
/// </summary>
public partial class StarCard
{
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
