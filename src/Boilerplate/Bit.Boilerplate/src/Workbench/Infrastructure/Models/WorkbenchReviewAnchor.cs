using System.Text.Json.Serialization;

namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// Where a comment is pinned: the element's CSS selector, component name and text, and the spot on it as fractions of its box.
/// </summary>
public sealed record WorkbenchReviewAnchor(string Selector, string? Component, string? Text, double X, double Y)
{
    /// <summary>What names the comment for its readers: the text it was left on, and the component only where there is none.</summary>
    [JsonIgnore] public string? Title => string.IsNullOrWhiteSpace(Text) ? Component : $"“{Text}”";
}
