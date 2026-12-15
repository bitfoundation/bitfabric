using System.Diagnostics.CodeAnalysis;
using Boilerplate.Shared.Features.AppSettings.Dtos;

namespace Boilerplate.Shared.Infrastructure.Services;

/// <summary>
/// The whole app's values saved on the App settings page, as a configuration source added after the others, so they
/// override appsettings.json and the deployment's variables, and <see cref="IConfiguration"/> and <c>IOptionsMonitor</c>
/// see them. The server fills it from its database, Server.Web from the api, and a client from what it stored at its
/// last start. Only the keys the process's settings classes mark editable get through (See <see cref="Accept{T}"/>), so
/// a saved row can't reach a connection string, a key or any other technical setting.
/// </summary>
public partial class AppSettingsConfigurationProvider : ConfigurationProvider, IConfigurationSource
{
    private const DynamicallyAccessedMemberTypes SettingsMembers = DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

    private readonly List<IAcceptedSettings> accepted = [];

    private IReadOnlyCollection<KeyValuePair<string, string?>> lastValues = [];

    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    /// <summary>Lets the editable settings of <typeparamref name="T"/> through.</summary>
    public void Accept<[DynamicallyAccessedMembers(SettingsMembers)] T>()
    {
        lock (accepted)
        {
            accepted.Add(new AcceptedSettings<T>());
        }

        Set(lastValues);
    }

    /// <summary>The editable settings of the classes this process reads, each once, as the App settings page shows them.</summary>
    public List<EditableSettingDto> Describe(IConfiguration configuration)
    {
        lock (accepted)
        {
            return [.. accepted.SelectMany(settings => settings.Describe(configuration)).DistinctBy(setting => setting.Key, StringComparer.OrdinalIgnoreCase)];
        }
    }

    /// <summary>The setting of <paramref name="key"/>, when a class this process reads declares it.</summary>
    public EditableSetting? Find(string key)
    {
        lock (accepted)
        {
            return accepted.Select(settings => settings.Find(key)).FirstOrDefault(setting => setting is not null);
        }
    }

    /// <summary>The values last set that <typeparamref name="T"/> reads, whether or not this process reads that class.</summary>
    public Dictionary<string, string?> ValuesOf<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>()
    {
        lock (accepted)
        {
            return AppSettingsCatalog.Filter(typeof(T), lastValues);
        }
    }

    /// <summary>Replaces every value, and tells the configuration's readers only when one changed.</summary>
    public void Set(IEnumerable<KeyValuePair<string, string?>> values)
    {
        lock (accepted)
        {
            lastValues = [.. values];

            Dictionary<string, string?> data = new(StringComparer.OrdinalIgnoreCase);

            foreach (var settings in accepted)
            {
                foreach (var (key, value) in settings.Filter(lastValues))
                {
                    data[key] = value;
                }
            }

            if (data.Count == Data.Count && data.All(value => Data.TryGetValue(value.Key, out var current) && current == value.Value))
                return;

            Data = data;
        }

        OnReload();
    }

    private interface IAcceptedSettings
    {
        Dictionary<string, string?> Filter(IEnumerable<KeyValuePair<string, string?>> values);

        List<EditableSettingDto> Describe(IConfiguration configuration);

        EditableSetting? Find(string key);
    }

    private class AcceptedSettings<[DynamicallyAccessedMembers(SettingsMembers)] T> : IAcceptedSettings
    {
        public Dictionary<string, string?> Filter(IEnumerable<KeyValuePair<string, string?>> values) => AppSettingsCatalog.Filter(typeof(T), values);

        public List<EditableSettingDto> Describe(IConfiguration configuration) => AppSettingsCatalog.ToDtos(typeof(T), configuration);

        public EditableSetting? Find(string key) => AppSettingsCatalog.Find(typeof(T), key);
    }
}

public static partial class AppSettingsConfigurationExtensions
{
    extension(IConfigurationBuilder builder)
    {
        /// <summary>
        /// Adds the values saved on the App settings page as a source, once, and lets the editable settings of
        /// <typeparamref name="T"/> through it. Call it after the process's other sources, so the saved values win.
        /// </summary>
        public AppSettingsConfigurationProvider AddSavedAppSettings<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>()
        {
            var provider = builder.Sources.OfType<AppSettingsConfigurationProvider>().FirstOrDefault();

            if (provider is null)
            {
                provider = new();
                builder.Add(provider);
            }

            provider.Accept<T>();

            return provider;
        }
    }

    extension(IConfiguration configuration)
    {
        /// <summary>The source <c>AddSavedAppSettings</c> added, when this configuration has one.</summary>
        public AppSettingsConfigurationProvider? SavedAppSettings => (configuration as IConfigurationRoot)?.Providers.OfType<AppSettingsConfigurationProvider>().FirstOrDefault();

        /// <summary>
        /// The value of <paramref name="key"/> without the values saved on the App settings page: what a setting goes
        /// back to once it is reset. Read provider by provider, since reloading them into a configuration of their own
        /// would fail for the clients' stream-based ones.
        /// </summary>
        public string? GetValueWithoutSavedAppSettings(string key)
        {
            if (configuration is not IConfigurationRoot root)
                return configuration[key];

            foreach (var provider in root.Providers.Reverse())
            {
                if (provider is not AppSettingsConfigurationProvider && provider.TryGet(key, out var value))
                    return value;
            }

            return null;
        }
    }
}
