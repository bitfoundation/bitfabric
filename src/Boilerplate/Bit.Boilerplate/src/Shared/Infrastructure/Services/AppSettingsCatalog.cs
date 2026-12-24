//+:cnd:noEmit
using System.Reflection;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Boilerplate.Shared.Features.AppSettings.Dtos;

namespace Boilerplate.Shared.Infrastructure.Services;

/// <summary>
/// Finds the settings an admin may change by reflection over the app's own settings classes, through their
/// <see cref="EditableSettingAttribute"/>s, so a new setting is one attribute on the property that already reads it.
/// The server, Server.Web, the clients and the App settings page all describe, convert and validate a value here.
/// </summary>
public static partial class AppSettingsCatalog
{
    /// <summary>A key or a value longer than these is refused, the keys the server can't check included.</summary>
    public const int MaxKeyLength = 256;
    public const int MaxValueLength = 4096;

    /// <summary>The namespaces of the app's own classes, the only ones walked into unless a metadata class names one.</summary>
    private static readonly string appNamespace = typeof(SharedSettings).Namespace![..typeof(SharedSettings).Namespace!.LastIndexOf('.')];

    private static readonly ConcurrentDictionary<Type, EditableSetting[]> cache = new();

    /// <summary>Every editable setting of <paramref name="settingsType"/> and of the classes its properties hold.</summary>
    public static EditableSetting[] Describe([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type settingsType)
    {
        return cache.GetOrAdd(settingsType, type => [.. Walk(type, prefix: null, topLevel: null, metadataType: null, path: [])]);
    }

    public static EditableSetting? Find([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type settingsType, string key)
    {
        return Describe(settingsType).FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<EditableSetting> Walk(Type type, string? prefix, PropertyInfo? topLevel, Type? metadataType, HashSet<Type> path)
    {
        if (path.Add(type) is false)
            yield break;

        var metadataByProperty = type.GetCustomAttributes<EditableSettingsMetadataAttribute>(inherit: true)
                                     .ToDictionary(m => m.PropertyName, m => m.MetadataType);

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        if (metadataType is not null)
        {
            // The page lists a type the app doesn't own in the order its metadata class declares.
            var order = metadataType.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToList();
            properties = [.. properties.OrderBy(p => order.IndexOf(p.Name) is var index and >= 0 ? index : int.MaxValue)];
        }

        foreach (var property in properties)
        {
            if (property.CanRead is false || property.CanWrite is false || property.GetIndexParameters().Length > 0)
                continue;

            // A type the app doesn't own carries no attributes of the app's, so its metadata class's same-named property does.
            var attributeSource = metadataType?.GetProperty(property.Name, BindingFlags.Public | BindingFlags.Instance) ?? (metadataType is null ? property : null);
            var key = prefix is null ? property.Name : $"{prefix}:{property.Name}";

            if (attributeSource?.GetCustomAttribute<EditableSettingAttribute>() is { } editable)
            {
                yield return new EditableSetting(key, property.PropertyType, editable, [.. attributeSource.GetCustomAttributes<ValidationAttribute>()], (topLevel ?? property).DeclaringType!);
                continue;
            }

            var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            metadataByProperty.TryGetValue(property.Name, out var childMetadataType);

            if (propertyType.IsClass is false || propertyType == typeof(string) || typeof(System.Collections.IEnumerable).IsAssignableFrom(propertyType))
                continue;

            if (childMetadataType is null && propertyType.Namespace?.StartsWith(appNamespace, StringComparison.Ordinal) is not true)
                continue;

            foreach (var setting in Walk(propertyType, key, topLevel ?? property, childMetadataType, path))
            {
                yield return setting;
            }
        }

        path.Remove(type);
    }

    /// <summary>
    /// The settings of <paramref name="settingsType"/> as the App settings page shows them. A default is the value of
    /// <paramref name="configuration"/> without any saved value, else the property's own, so it shows what a reset goes
    /// back to.
    /// </summary>
    public static List<EditableSettingDto> ToDtos([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type settingsType,
        IConfiguration configuration)
    {
        var unbound = Activator.CreateInstance(settingsType)!;

        return [.. Describe(settingsType).Select(setting =>
        {
            var range = setting.ValidationAttributes.OfType<RangeAttribute>().FirstOrDefault();
            var length = setting.ValidationAttributes.OfType<StringLengthAttribute>().FirstOrDefault();
            var configured = configuration.GetValueWithoutSavedAppSettings(setting.Key);
            var choices = setting.Kind is AppSettingKind.Choice ? Choices(setting) : null;

            return new EditableSettingDto
            {
                Key = setting.Key,
                Name = setting.Attribute.Name,
                Description = setting.Attribute.Description,
                Group = setting.Attribute.Group,
                //#if (multitenant == true)
                Scope = setting.Attribute.Scope,
                //#endif
                Kind = setting.Kind,
                Choices = choices,
                ChoiceNames = choices is null ? null : [.. choices.Select(name => setting.ValueType.GetField(name)!.GetCustomAttribute<DisplayAttribute>()?.Name ?? name)],
                Minimum = range is null ? null : Format(range.Minimum),
                Maximum = range is null ? null : Format(range.Maximum),
                MinimumLength = length?.MinimumLength is > 0 ? length.MinimumLength : null,
                MaximumLength = length?.MaximumLength,
                Pattern = setting.ValidationAttributes.OfType<RegularExpressionAttribute>().FirstOrDefault()?.Pattern,
                IsRequired = setting.ValidationAttributes.OfType<RequiredAttribute>().Any(),
                DefaultValue = configured is null ? Format(setting.GetValue(unbound))
                             : TryParse(setting, configured, out var parsed) ? Format(parsed) : configured
            };
        })];
    }

    /// <summary>The names of a choice's values, only those its <see cref="AllowedValuesAttribute"/> offers where it has one.</summary>
    private static string[] Choices(EditableSetting setting)
    {
        var allowed = setting.ValidationAttributes.OfType<AllowedValuesAttribute>().FirstOrDefault();

        return [.. Enum.GetNames(setting.ValueType).Where(name => allowed is null || allowed.IsValid(Enum.Parse(setting.ValueType, name)))];
    }

    /// <summary>Writes a value the way configuration writes it, which is how a row stores it.</summary>
    public static string? Format(object? value)
    {
        return value switch
        {
            null => null,
            bool boolean => boolean ? "true" : "false",
            TimeSpan timeSpan => timeSpan.ToString("c", CultureInfo.InvariantCulture),
            Enum @enum => @enum.ToString(),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
    }

    /// <summary>Reads a stored value as the setting's type, or fails for a value configuration couldn't bind either.</summary>
    public static bool TryParse(EditableSetting setting, string? value, out object? result)
    {
        result = null;

        if (string.IsNullOrEmpty(value))
            return setting.ValueType == typeof(string) || setting.IsNullable;

        var type = setting.ValueType;
        var invariant = CultureInfo.InvariantCulture;

        switch (setting.Kind)
        {
            case AppSettingKind.Boolean when bool.TryParse(value, out var boolean):
                result = boolean;
                return true;
            case AppSettingKind.Integer when long.TryParse(value, NumberStyles.Integer, invariant, out var integer):
                try
                {
                    result = Convert.ChangeType(integer, type, invariant);
                    return true;
                }
                catch (OverflowException)
                {
                    return false;
                }
            case AppSettingKind.Number when decimal.TryParse(value, NumberStyles.Float, invariant, out var number):
                result = Convert.ChangeType(number, type, invariant);
                return true;
            case AppSettingKind.Duration when TimeSpan.TryParse(value, invariant, out var duration):
                result = duration;
                return true;
            case AppSettingKind.Choice when Enum.TryParse(type, value, ignoreCase: true, out var choice) && Enum.IsDefined(type, choice!):
                result = choice;
                return true;
            case AppSettingKind.Text when type == typeof(Uri):
                return Uri.TryCreate(value, UriKind.Absolute, out var uri) && (result = uri) is not null;
            case AppSettingKind.Text:
                result = value;
                return true;
            default:
                return false;
        }
    }

    //#if (multitenant == true)
    /// <summary>
    /// Whether a tenant's value turns on a feature the whole app's value keeps off, or opens it to more people. Of the two
    /// the stricter applies, so such a value doesn't count: a tenant only narrows what the whole app opens.
    /// </summary>
    public static bool OpensMore(EditableSetting setting, string? tenantValue, string? wholeAppValue)
    {
        return setting.Attribute.Group is AppSettingGroup.Features
            && TryParse(setting, tenantValue, out var own) && TryParse(setting, wholeAppValue, out var wholeApp)
            && own is IComparable comparable && comparable.CompareTo(wholeApp) > 0;
    }

    //#endif
    /// <summary>
    /// The reasons <paramref name="value"/> can't be saved: a type configuration couldn't bind, or one of the
    /// property's validation attributes, each said in the current culture with the setting's translated name.
    /// </summary>
    public static List<LocalizedString> Validate(EditableSetting setting, string? value, IStringLocalizer localizer)
    {
        var name = localizer[setting.Attribute.Name].Value;

        if (value?.Length > MaxValueLength)
            return [localizer[nameof(AppStrings.MaxLengthAttribute_ValidationError), name, MaxValueLength]];

        if (TryParse(setting, value, out var parsed) is false)
            return [localizer[nameof(AppStrings.AppSettingInvalidValue), name]];

        List<LocalizedString> errors = [];

        foreach (var attribute in setting.ValidationAttributes)
        {
            if (attribute.IsValid(parsed))
                continue;

            errors.Add(attribute switch
            {
                RequiredAttribute => localizer[nameof(AppStrings.RequiredAttribute_ValidationError), name],
                RangeAttribute range => localizer[nameof(AppStrings.RangeAttribute_ValidationError), name, Format(range.Minimum)!, Format(range.Maximum)!],
                StringLengthAttribute length when parsed is string text && text.Length < length.MinimumLength => localizer[nameof(AppStrings.MinLengthAttribute_ValidationError), name, length.MinimumLength],
                StringLengthAttribute length => localizer[nameof(AppStrings.MaxLengthAttribute_ValidationError), name, length.MaximumLength],
                _ => localizer[nameof(AppStrings.AppSettingInvalidValue), name]
            });
        }

        return errors;
    }

    /// <summary>
    /// The values of <paramref name="values"/> that a reader of <paramref name="settingsType"/> may apply: the keys its
    /// classes mark editable, with a value that passes their validation. Any other row is left out, whoever saved it.
    /// </summary>
    public static Dictionary<string, string?> Filter([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type settingsType, IEnumerable<KeyValuePair<string, string?>> values)
    {
        Dictionary<string, string?> result = new(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in values)
        {
            if (Find(settingsType, key) is { } setting && TryParse(setting, value, out var parsed) && setting.ValidationAttributes.All(a => a.IsValid(parsed)))
            {
                result[setting.Key] = value;
            }
        }

        return result;
    }
}

/// <param name="Key">Its configuration path, such as <c>Identity:Password:RequiredLength</c>.</param>
/// <param name="PropertyType">The type of the property, a nullable one included.</param>
/// <param name="Attribute">What the App settings page shows of it.</param>
/// <param name="ValidationAttributes">What a new value is checked against.</param>
/// <param name="DeclaringType">The settings class that declares the top-level property it is under, such as <see cref="SharedSettings"/>.</param>
public partial record EditableSetting(string Key, Type PropertyType, EditableSettingAttribute Attribute, ValidationAttribute[] ValidationAttributes, Type DeclaringType)
{
    public Type ValueType { get; } = Nullable.GetUnderlyingType(PropertyType) ?? PropertyType;

    public bool IsNullable => Nullable.GetUnderlyingType(PropertyType) is not null;

    public AppSettingKind Kind => ValueType switch
    {
        _ when ValueType == typeof(bool) => AppSettingKind.Boolean,
        _ when ValueType == typeof(int) || ValueType == typeof(long) || ValueType == typeof(short) => AppSettingKind.Integer,
        _ when ValueType == typeof(double) || ValueType == typeof(decimal) || ValueType == typeof(float) => AppSettingKind.Number,
        _ when ValueType == typeof(TimeSpan) => AppSettingKind.Duration,
        _ when ValueType.IsEnum => AppSettingKind.Choice,
        _ when ValueType == typeof(string) || ValueType == typeof(Uri) => AppSettingKind.Text,
        _ => throw new InvalidOperationException($"{Key} is a {ValueType.Name}, which the App settings page can't edit.")
    };

    /// <summary>Reads its value from an instance of the settings class it was described from.</summary>
    public object? GetValue(object settings)
    {
        object? current = settings;

        foreach (var name in Key.Split(':'))
        {
            if (current is null)
                return null;

            current = current.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(current);
        }

        return current;
    }
}
