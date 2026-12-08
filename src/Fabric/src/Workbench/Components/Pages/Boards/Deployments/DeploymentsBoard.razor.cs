namespace Bit.Fabric.Workbench.Components.Pages.Boards.Deployments;

/// <summary>
/// Every deployment of bitfoundation/bitfabric and bitfoundation/bitplatform with its factors (DeploymentsFacts). The factors
/// the reader turns on light up the deployments that have all of them and gray out the rest.
/// </summary>
public partial class DeploymentsBoard
{
    [AutoInject] private DeploymentsBoardStore store = default!;

    private static readonly Deployment[] all = [.. DeploymentsFacts.Groups.SelectMany(group => group.Items)];

    private static readonly Dictionary<string, string> labels = DeploymentsFacts.FactorGroups.SelectMany(group => group.Factors).ToDictionary(factor => factor.Key, factor => factor.Label);

    protected override void OnInitialized()
    {
        Subscribe(store);
    }

    private bool Filtering => store.On.Count > 0;

    // All the picked factors (AND), or any of them (OR) with Match any on. With none picked, every deployment matches.
    private bool Matches(Deployment deployment) => Filtering is false
        || (store.MatchesAny ? store.On.Any(deployment.Factors.Contains) : store.On.All(deployment.Factors.Contains));

    private int MatchCount => all.Count(Matches);

    private static int CountOf(DeployFactor factor) => all.Count(deployment => deployment.Factors.Contains(factor.Key));

    // With "Hide the rest" checked, the deployments that lack a picked factor leave the board instead of turning gray.
    private bool Shows(Deployment deployment) => store.HidesTheRest is false || Matches(deployment);

    private string StateOf(Deployment deployment) => Filtering is false ? "" : Matches(deployment) ? "lit" : "dim";

    private static string UrlOf(Deployment deployment) => deployment.Link ?? $"https://{deployment.Address}";

    private static string LabelOf(string key) => labels.TryGetValue(key, out var label) ? label : key;


    private static readonly BoardNumber[] Headline =
    [
        new($"{all.Length}", "deployments"),
        new($"{all.Where(d => d.Factors.Contains("serverSide") || d.Factors.Contains("clientSide")).Select(d => d.Address).Distinct().Count()}", "web sites"),
        new($"{all.Count(d => d.Factors.Contains("windows") || d.Factors.Contains("linux") || d.Factors.Contains("android") || d.Factors.Contains("ios"))}", "native apps"),
        new($"{all.Count(d => d.Factors.Contains("net11"))}", "on .NET 11"),
    ];

    private string MatchLine => Filtering is false
        ? $"{all.Length} deployments"
        : store.MatchesAny
            ? $"{MatchCount} of {all.Length} have any of the {store.On.Count} picked"
            : $"{MatchCount} of {all.Length} have all {store.On.Count} picked";
}
