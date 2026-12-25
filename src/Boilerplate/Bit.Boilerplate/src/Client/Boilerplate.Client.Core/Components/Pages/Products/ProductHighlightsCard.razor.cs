namespace Boilerplate.Client.Core.Components.Pages.Products;

/// <summary>The short points a product's page lists under its name, in the order they are here.</summary>
public partial class ProductHighlightsCard
{
    /// <summary>Changed in place, the empty ones too: the form leaves those out as it saves.</summary>
    [Parameter, EditorRequired] public List<string> Highlights { get; set; } = default!;

    private List<Row> rows = [];
    private List<string>? shownHighlights;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (Highlights == shownHighlights) return;

        shownHighlights = Highlights;
        rows = [.. Highlights.Select(text => new Row { Text = text })];
    }

    private void Add() => rows.Add(new() { IsNew = true });

    private void Change(Row row, string? text)
    {
        row.Text = text;
        Report();
    }

    private void Remove(Row row)
    {
        rows.Remove(row);
        Report();
    }

    private void Report()
    {
        Highlights.Clear();
        Highlights.AddRange(rows.Select(row => row.Text ?? string.Empty));
    }

    /// <summary>A point of its own, as two of them may say the same while they are typed.</summary>
    private sealed class Row
    {
        public string? Text { get; set; }

        public bool IsNew { get; init; }
    }
}
