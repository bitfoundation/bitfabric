using Bit.Fabric.Shared.Features.Monitoring;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>
/// One value of an app's settings as its Deployments tab shows it (See ProjectSettingsJson), from the JSON the app sent:
/// its name says nothing of its type, so the value's own shape decides how it reads.
/// </summary>
public partial class ProjectSettingValue
{
    /// <summary>Where the value is in the settings, which tells a time, a render mode and a template option apart.</summary>
    [Parameter] public string? Path { get; set; }

    /// <summary>The value as JSON; null when the settings don't have it.</summary>
    [Parameter] public string? Json { get; set; }

    private enum ValueShape { Text, On, Off, NotSet, List }

    private ValueShape Shape;
    private string[] items = [];
    private string? text;

    /// <summary>Written as the app wrote it, such as a version, an id or a header: left to right and in Latin digits.</summary>
    private bool isCode;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        (Shape, items, text, isCode) = (ValueShape.Text, [], null, false);

        if (ProjectSettingWords.SwitchOf(Path, Json) is { } on)
        {
            Shape = on ? ValueShape.On : ValueShape.Off;
            return;
        }

        if (Json is null or "null")
        {
            Shape = ValueShape.NotSet;
            return;
        }

        using var document = JsonDocument.Parse(Json);
        var value = document.RootElement;

        switch (value.ValueKind)
        {
            case JsonValueKind.Array:
                Shape = ValueShape.List;
                items = [.. value.EnumerateArray().Select(item => item.ValueKind is JsonValueKind.String ? item.GetString() ?? "" : item.GetRawText())];
                break;

            case JsonValueKind.String when string.IsNullOrWhiteSpace(value.GetString()):
                Shape = ValueShape.NotSet;
                break;

            case JsonValueKind.String when string.Equals(Path, ProjectSettingsJson.StartedAtPath, StringComparison.OrdinalIgnoreCase) && value.TryGetDateTimeOffset(out var at):
                text = TimeZoneService.ToLocalTime(at).ToString("g", CultureInfo.CurrentUICulture);
                break;

            case JsonValueKind.String when string.Equals(Path, "rendering.blazorMode", StringComparison.OrdinalIgnoreCase):
                (text, isCode) = (ProjectSettingWords.BlazorModeName(value.GetString()!), true);
                break;

            case JsonValueKind.String:
                (text, isCode) = (value.GetString(), true);
                break;

            case JsonValueKind.Number when string.Equals(Path, "telemetry.samplingRatio", StringComparison.OrdinalIgnoreCase) && value.TryGetDouble(out var ratio):
                text = ratio.ToString("P0", CultureInfo.CurrentUICulture);
                break;

            case JsonValueKind.Number when value.TryGetInt64(out var whole):
                text = whole.ToString("N0", CultureInfo.CurrentUICulture);
                break;

            case JsonValueKind.Number:
                text = value.GetDouble().ToString(CultureInfo.CurrentUICulture);
                break;

            default:
                (text, isCode) = (value.GetRawText(), true);
                break;
        }
    }
}
