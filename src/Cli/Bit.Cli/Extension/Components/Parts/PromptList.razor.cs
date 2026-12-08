namespace Bit.Cli.Extension.Components.Parts;

public partial class PromptList
{
    private const string All = "All";

    private string selected = All;

    private IEnumerable<string> Groups => new[] { All }.Concat(Project.Prompts.Select(p => p.Group.ToString()).Distinct());

    private IEnumerable<Prompt> Shown => selected is All ? Project.Prompts : Project.Prompts.Where(p => p.Group.ToString() == selected);
}
