namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// What a running Workbench's registration file says (WorkbenchRegistration): its port and address, its process, when it
/// started, in UTC to the second, and the git folder its clone shares, the working tree and the project it runs from, as
/// full paths with / separators.
/// </summary>
public sealed record WorkbenchRegistrationFile(int Port, string Url, int ProcessId, string StartedAt, string GitCommonDir, string WorkingTree, string Project);
