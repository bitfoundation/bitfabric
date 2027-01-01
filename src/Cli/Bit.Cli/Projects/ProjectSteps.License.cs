using Bit.Cli.Infrastructure;
using Bit.Cli.Licensing;
using Bit.Cli.Telemetry;

namespace Bit.Cli.Projects;

public sealed partial class ProjectSteps
{
    /// <summary>
    /// Asks bit Fabric for the new project's trial, which names the project's id and its first commit, and commits it in
    /// bit.json. Without one the project goes on unlicensed, and <c>bit license</c> asks again.
    /// </summary>
    public async Task<StepResult> TrialLicenseAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        const string title = "No trial license yet";

        if (BitJsonFile.Read(Path.Combine(project.Directory, ProjectBit.FileName)) is not { ProjectId: { } id } bitJson)
            return StepResult.Skipped("Skipped the trial license", "the project has no bit.json");

        var roots = await Git(["rev-list", "--max-parents=0", "HEAD"], cancellationToken);

        if ((roots.Succeeded ? roots.OutputLines.Select(line => line.Trim()).LastOrDefault(ProjectLicense.IsCommit) : null) is not { } commit)
            return StepResult.Warning(title, "commit it first", InProject("bit license"));

        var telemetry = TelemetryDecision.Resolve(cli.Environment, cli.Settings, BuildInfo.CanSendTelemetry, project.Directory);
        var sharing = telemetry.Level is TelemetryLevel.All;
        var options = sharing ? project.Template?.Choices() ?? bitJson.Options : null;

        var (document, refusal) = await new LicenseServer(cli.License, cli.Log).TrialAsync(id, bitJson.Name, commit, cli.Environment.CiName, bitJson.TemplateVersion, options, cancellationToken);

        if (refusal is not null)
            return StepResult.Warning("No trial license", followUp: InProject("bit license"), hint: refusal);

        if (document is null)
            return StepResult.Warning(title, "bit Fabric didn't give one", InProject("bit license"));

        if (ProjectLicense.Verify(document, cli.License.PublicKeys) is not { } license || license.Project != id || license.Commit != commit)
            return StepResult.Warning(title, "bit Fabric's answer didn't check out", InProject("bit license"));

        bitJson.SetLicense(document);

        // Committed only in the project's own repository, never in one it was created inside.
        var committed = await CommitPathAsync(bitJson.FilePath, "Add the project's trial license", cancellationToken);

        return StepResult.Succeeded("Got a trial license", $"until {new LicenseCheck(cli).Day(license.Expires)}, in bit.json{(committed is null ? "" : $", {committed}")}");
    }
}
