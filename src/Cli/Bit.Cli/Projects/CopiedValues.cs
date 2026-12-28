using System.Globalization;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using Bit.Cli.Keys;

namespace Bit.Cli.Projects;

/// <summary>
/// The values a project and its copy must not share, with new ones for the copy: those bit new makes at random, which are the
/// ids of the user secrets, the development web push keys and the ports the apps listen on, and the id browsers know an
/// installed app by. The seeded accounts' password and its salt stay, as the project's migrations hold their hash.
/// </summary>
public sealed partial class CopiedValues
{
    /// <summary>The ports of these thousands that browsers refuse to open.</summary>
    private static readonly int[] blockedPorts = [2049, 4045, 4190, 5060, 5061];

    private readonly Dictionary<string, string> secrets;

    private readonly Dictionary<string, string> webPushKeys = [];

    private readonly Dictionary<string, string> ports;

    private readonly string oldName;

    private readonly string newName;

    public CopiedValues(string project, string oldName, string newName)
    {
        this.oldName = oldName;
        this.newName = newName;

        secrets = Find("*.csproj", UserSecretsId(), "id").Concat(Find("*.props", UserSecretsId(), "id"))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(id => id, _ => Guid.NewGuid().ToString().ToUpperInvariant());

        var sections = Find("appsettings.Development.json", WebPushSection(), "section").ToList();

        if (Keys("PublicKey") is [var publicKey] && Keys("PrivateKey") is [var privateKey])
        {
            var pair = VapidKeys.Create();
            webPushKeys = new() { [publicKey] = pair.PublicKey, [privateKey] = pair.PrivateKey };
        }

        var old = Find("launchSettings.json", Addresses(), "addresses").SelectMany(addresses => Port().Matches(addresses)).Select(port => int.Parse(port.Value, CultureInfo.InvariantCulture)).ToHashSet();
        var taken = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(listener => listener.Port).Concat(blockedPorts).Concat(old).ToHashSet();
        ports = old.ToDictionary(port => port.ToString(CultureInfo.InvariantCulture), port => FreePort(port, taken).ToString(CultureInfo.InvariantCulture));

        IEnumerable<string> Find(string pattern, Regex value, string group) => ProjectContext.FilesUnder(project, pattern).SelectMany(file => value.Matches(ProjectContext.ReadText(file))).Select(match => match.Groups[group].Value);

        List<string> Keys(string name) => [.. sections.SelectMany(section => WebPushKey().Matches(section)).Where(key => key.Groups["name"].Value == name).Select(key => key.Groups["key"].Value).Distinct()];
    }

    /// <summary>Which of them the project has.</summary>
    public IEnumerable<string> Names => new[] { secrets.Count > 0 ? "user secrets" : null, webPushKeys.Count > 0 ? "web push keys" : null, ports.Count > 0 ? "ports" : null }.OfType<string>();

    /// <summary>The file's text with the copy's own values.</summary>
    public string Renew(string path, string text)
    {
        var name = Path.GetFileName(path);
        var isLaunchSettings = name is "launchSettings.json";

        // Never in code: the salt of the seeded password is the same id
        if (isLaunchSettings || Path.GetExtension(name) is ".csproj" or ".props")
        {
            text = secrets.Aggregate(text, (current, id) => current.Replace(id.Key, id.Value, StringComparison.OrdinalIgnoreCase));
        }

        if (name.StartsWith("appsettings", StringComparison.Ordinal))
        {
            text = webPushKeys.Aggregate(text, (current, key) => current.Replace(key.Key, key.Value, StringComparison.Ordinal));
        }

        // Such as bitContoso, which bit rename leaves, as the app's users would have to install it again
        if (name is "manifest.json")
        {
            text = ManifestId().Replace(text, id => Regex.Replace(id.Value, Regex.Escape(oldName), name => name.Value == oldName ? newName : newName.ToLowerInvariant(), RegexOptions.IgnoreCase));
        }

        return isLaunchSettings ? RenewPorts(text) : PortPlaces().Replace(text, place => RenewPorts(place.Value));
    }

    private string RenewPorts(string text) => Port().Replace(text, port => ports.GetValueOrDefault(port.Value, port.Value));

    /// <summary>One of the same thousand, as bit new gives each app a range of its own.</summary>
    private static int FreePort(int port, HashSet<int> taken)
    {
        int free;

        do
        {
            free = (port / 1000 * 1000) + Random.Shared.Next(24, 324);
        }
        while (taken.Add(free) is false);

        return free;
    }

    [GeneratedRegex(@"<UserSecretsId>\s*(?<id>[^<$\s]+)\s*</UserSecretsId>")]
    private static partial Regex UserSecretsId();

    [GeneratedRegex(@"""AdsPushVapid""\s*:\s*\{(?<section>[^}]*)\}")]
    private static partial Regex WebPushSection();

    [GeneratedRegex(@"""(?<name>PublicKey|PrivateKey)""\s*:\s*""(?<key>[\w-]{40,})""")]
    private static partial Regex WebPushKey();

    [GeneratedRegex(@"""(applicationUrl|ASPNETCORE_URLS|(ASPIRE|DOTNET)_\w+_URL)""\s*:\s*""(?<addresses>[^""]*)""")]
    private static partial Regex Addresses();

    [GeneratedRegex(@"(?<![\w-])\d{4,5}(?![\w-])")]
    private static partial Regex Port();

    /// <summary>Where a number is a port of this computer: 10.0.2.2 is the one an Android emulator runs on.</summary>
    [GeneratedRegex(@"((localhost|127\.0\.0\.1|10\.0\.2\.2|0\.0\.0\.0|\[::1?\]|\*):|bit share )\d{4,5}|""forwardPorts""\s*:\s*\[[^\]]*\]")]
    private static partial Regex PortPlaces();

    [GeneratedRegex(@"""id""\s*:\s*""[^""]*""")]
    private static partial Regex ManifestId();
}
