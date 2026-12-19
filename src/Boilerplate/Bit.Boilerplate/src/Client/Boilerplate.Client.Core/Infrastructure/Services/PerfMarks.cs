namespace Boilerplate.Client.Core.Infrastructure.Services;

public static class PerfMarks
{
    public static Func<string, double>? Now;
    public static string Search = "";
    public static bool Off(string name) => Search.Contains("no=") && Search[(Search.IndexOf("no=") + 3)..].Split('&')[0].Split(',').Contains(name);
    public static readonly List<(string Name, double At)> Items = [];

    public static void Mark(string name)
    {
        if (Now is not null) Items.Add((name, Math.Round(Now(name))));
    }

    public static void MarkOnce(string name)
    {
        if (Items.Any(i => i.Name == name) is false) Mark(name);
    }

    public static async Task<string> Report(IJSRuntime js)
    {
        var paint = js.InvokeAsync<double>("perfPaint");
        var browser = await js.InvokeAsync<string>("perfReport");
        var painted = await paint;
        var start = Items.FirstOrDefault(i => i.Name == "rerender-start");
        var end = Items.LastOrDefault(i => i.Name == "page-rendered");
        if (start.Name is not null && end.Name is not null) return $"RE-RENDER TOOK: {end.At - start.At}, PAINTED {painted - start.At}\n" + string.Join("\n", Items.Select(i => $"{i.Name}: {i.At - start.At}"));
        return $"PAINTED AT: {painted}\n" + string.Join("\n", Items.Select(i => $"{i.Name}: {i.At}")) + "\n" + browser;
    }
}
