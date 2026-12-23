namespace Bit.Cli.Projects;

public enum FailureCause
{
    Unknown,
    NoRights,
    InUse
}

public sealed record PathFailure(string Path, string Reason, FailureCause Cause = FailureCause.Unknown);
