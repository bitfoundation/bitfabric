//+:cnd:noEmit
namespace Boilerplate.Shared.Infrastructure.Attributes;

/// <summary>
/// A business setting an admin changes on the App settings page, without a deployment (See <see cref="AppSettingsCatalog"/>).
/// The property's own <see cref="RangeAttribute"/>, <see cref="StringLengthAttribute"/>, <see cref="RegularExpressionAttribute"/>,
/// <see cref="AllowedValuesAttribute"/> and <see cref="RequiredAttribute"/> validate a new value, on the page and on the server.
/// Only a setting a customer who isn't a developer understands earns it: a technical one stays in appsettings.json and
/// the deployment's secrets and variables.
/// </summary>
/// <param name="name">The <see cref="AppStrings"/> key of the setting's name.</param>
/// <param name="group">The section of the page the setting is listed in.</param>
[AttributeUsage(AttributeTargets.Property)]
public partial class EditableSettingAttribute(string name, AppSettingGroup group) : Attribute
{
    public string Name { get; } = name;

    public AppSettingGroup Group { get; } = group;

    /// <summary>The <see cref="AppStrings"/> key of what the setting does, when its name doesn't say it all.</summary>
    public string? Description { get; init; }

    //#if (multitenant == true)
    /// <summary>
    /// Whether a tenant may have a value of its own. A <see cref="AppSettingScope.Global"/> setting is seen and changed by
    /// global admins alone. Of a <see cref="AppSettingScope.Tenant"/> one, the server's code reads the value per request, and
    /// the clients from TenantProfileDto, so only a setting of ServerApiSettings itself or of a class that profile carries may
    /// have this scope: everywhere else Server.Web and the clients read the whole app's value.
    /// </summary>
    public AppSettingScope Scope { get; init; } = AppSettingScope.Global;
    //#endif
}

/// <summary>
/// Declares the settings of a property whose type the app doesn't own, such as ASP.NET Core Identity's
/// <c>PasswordOptions</c>: <paramref name="metadataType"/> has a property of the same name for each, with its
/// <see cref="EditableSettingAttribute"/> and its validation attributes.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public partial class EditableSettingsMetadataAttribute(string propertyName, Type metadataType) : Attribute
{
    public string PropertyName { get; } = propertyName;

    public Type MetadataType { get; } = metadataType;
}

public enum AppSettingGroup
{
    //#if (multitenant == true || signalR == true)
    Brand = 0,
    //#endif
    General = 1,
    Features = 2,
    Security = 3,
    //#if (signalR == true)
    AI = 4,
    //#endif
    Advanced = 5
}

//#if (multitenant == true)
public enum AppSettingScope
{
    /// <summary>The whole app has one value, which only global admins see and change.</summary>
    Global = 0,

    /// <summary>The whole app has a value, and each tenant may have its own on top.</summary>
    Tenant = 1
}
//#endif
