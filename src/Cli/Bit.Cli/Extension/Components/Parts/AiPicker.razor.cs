namespace Bit.Cli.Extension.Components.Parts;

public partial class AiPicker
{
    private bool showMore;
    private bool isChanging;

    private IEnumerable<AiOption> Shown => AiCatalog.All.Where(ai => ai.IsMore is false || showMore || Project.PickedAi == ai.Key);

    private void Pick(AiOption ai)
    {
        Actions.Pick(ai);
        isChanging = false;
    }

    private async Task Install(AiOption ai)
    {
        await Actions.InstallAsync(ai);
        isChanging = false;
    }
}
