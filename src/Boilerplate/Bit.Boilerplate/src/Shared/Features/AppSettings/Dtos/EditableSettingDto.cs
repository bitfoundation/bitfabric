//+:cnd:noEmit
namespace Boilerplate.Shared.Features.AppSettings.Dtos;

/// <summary>
/// A setting of <see cref="AppSettingsCatalog"/>: what the App settings page needs to show, edit and validate it.
/// </summary>
public partial class EditableSettingDto
{
    /// <summary>Its configuration path, such as <c>Identity:Password:RequiredLength</c>, which its rows are stored under.</summary>
    public string Key { get; set; } = default!;

    /// <inheritdoc cref="EditableSettingAttribute.Name"/>
    public string Name { get; set; } = default!;

    /// <inheritdoc cref="EditableSettingAttribute.Description"/>
    public string? Description { get; set; }

    public AppSettingGroup Group { get; set; }

    //#if (multitenant == true)
    public AppSettingScope Scope { get; set; }
    //#endif

    public AppSettingKind Kind { get; set; }

    /// <summary>The names of an enum's members, for <see cref="AppSettingKind.Choice"/>.</summary>
    public string[]? Choices { get; set; }

    /// <summary>The <see cref="AppStrings"/> keys of <see cref="Choices"/>' names, from their <see cref="DisplayAttribute"/>, else the names themselves.</summary>
    public string[]? ChoiceNames { get; set; }

    /// <summary>The bounds of its <see cref="RangeAttribute"/>, written the way configuration writes them.</summary>
    public string? Minimum { get; set; }

    /// <inheritdoc cref="Minimum"/>
    public string? Maximum { get; set; }

    public int? MinimumLength { get; set; }

    public int? MaximumLength { get; set; }

    public string? Pattern { get; set; }

    public bool IsRequired { get; set; }

    /// <summary>What it is without any row: the value of appsettings.json and the deployment's variables.</summary>
    public string? DefaultValue { get; set; }

    //#if (multitenant == true)
    /// <summary>The whole app's value, its row's or else <see cref="DefaultValue"/>: what a tenant's value falls back to.</summary>
    public string? WholeAppValue { get; set; }
    //#endif
}

public enum AppSettingKind
{
    Boolean = 0,
    Integer = 1,
    Number = 2,
    Text = 3,
    Duration = 4,
    Choice = 5
}
