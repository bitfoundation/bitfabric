namespace Bit.Fabric.Shared.Features.Licensing;

/// <summary>
/// The project name a trial or a license names, as bit CLI lets a project have it (bit CLI's ProjectName.Validate): parts
/// joined by dots, each of letters, digits and underscores, starting with a letter or an underscore. The license page puts
/// the name into the prompt the customer gives their own AI, so a name with anything else, such as spaces or punctuation
/// that could carry an instruction, never comes from bit and is refused.
/// </summary>
public static class LicenseProjectName
{
    public static bool IsValid(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        return name.Split('.').All(part => part.Length > 0
            && (char.IsLetter(part[0]) || part[0] is '_')
            && part.All(c => char.IsLetterOrDigit(c) || c is '_'));
    }
}
