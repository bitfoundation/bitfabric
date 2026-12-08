namespace Boilerplate.Client.Maui;

public partial class ClientMauiSettings
{
    public LinuxUpdateOptions? LinuxUpdate { get; set; }
}

public partial class LinuxUpdateOptions
{
    public bool AutoReload { get; set; }

    public string? FilesUrl { get; set; }
}
