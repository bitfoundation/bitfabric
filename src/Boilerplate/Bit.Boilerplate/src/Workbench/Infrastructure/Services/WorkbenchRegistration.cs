using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// Lets bit CLI, and bit's VS Code extension through it, find this Workbench without trying ports: once Kestrel holds its
/// port, it writes {port}.json into <see cref="WorkbenchFolders.Registrations"/>, written next to it and moved into place,
/// and deletes it when it stops, unless another process has written it since. Only a Workbench that runs from a git working
/// tree writes one, and a file it can't write or delete never stops it.
/// </summary>
public sealed class WorkbenchRegistration(IServer server, IHostApplicationLifetime lifetime, ILogger<WorkbenchRegistration> logger) : IHostedService
{
    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private (string Path, WorkbenchRegistrationFile File)? written;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        lifetime.ApplicationStarted.Register(Write);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Delete();
        return Task.CompletedTask;
    }

    private void Write()
    {
        if (WorkbenchFolders.WorkingTree is not { } workingTree || WorkbenchFolders.GitCommonDir is not { } gitCommonDir || WorkbenchFolders.Project is not { } project)
            return;

        if (server.Features.Get<IServerAddressesFeature>()?.Addresses is not { Count: > 0 })
            return;

        var address = WorkbenchUrls.LocalBaseAddress(server);
        var file = new WorkbenchRegistrationFile(address.Port,
                                                 $"{address.Scheme}://localhost:{address.Port}",
                                                 Environment.ProcessId,
                                                 DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                                                 WorkbenchFolders.Portable(gitCommonDir),
                                                 WorkbenchFolders.Portable(workingTree),
                                                 WorkbenchFolders.Portable(project));
        var path = Path.Combine(WorkbenchFolders.Registrations, $"{file.Port}.json");
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            Directory.CreateDirectory(WorkbenchFolders.Registrations);
            File.WriteAllText(temporary, JsonSerializer.Serialize(file, jsonOptions));
            File.Move(temporary, path, overwrite: true);
            written = (path, file);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "The Workbench could not write its registration file {Path}, so bit CLI won't list it.", path);

            try
            {
                File.Delete(temporary);
            }
            catch (Exception)
            {
            }
        }
    }

    private void Delete()
    {
        if (written is not { } registration)
            return;

        written = null;

        try
        {
            if (File.Exists(registration.Path) && JsonSerializer.Deserialize<WorkbenchRegistrationFile>(File.ReadAllText(registration.Path), jsonOptions) == registration.File)
            {
                File.Delete(registration.Path);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "The Workbench could not delete its registration file {Path}.", registration.Path);
        }
    }
}
