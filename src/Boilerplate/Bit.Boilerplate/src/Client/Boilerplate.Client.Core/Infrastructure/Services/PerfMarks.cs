namespace Boilerplate.Client.Core.Infrastructure.Services;

public static class PerfMarks
{
    public static Func<double>? Now;
    public static readonly List<(string Name, double At)> Items = [];

    public static void Mark(string name)
    {
        if (Now is not null) Items.Add((name, Math.Round(Now())));
    }

    public static async Task<string> Report(IJSRuntime js)
    {
        var browser = await js.InvokeAsync<string>("perfReport");
        return string.Join("\n", Items.Select(i => $"{i.Name}: {i.At}")) + "\n" + browser;
    }
}
