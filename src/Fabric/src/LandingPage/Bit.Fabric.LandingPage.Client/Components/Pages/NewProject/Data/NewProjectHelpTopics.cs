using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

/// <summary>The help topics the side panel explains, one per question, plus the install line and the questions before starting.</summary>
public static class NewProjectHelpTopics
{
    public const string Name = "name";
    public const string Goal = "goal";
    public const string Start = "start";
    public const string Customers = "customers";
    public const string Features = "features";
    public const string Offline = "offline";
    public const string Errors = "errors";
    public const string Look = "look";
    public const string Devices = "devices";
    public const string Database = "database";
    public const string GitHub = "github";
    public const string Line = "line";
    public const string General = "general";

    /// <summary>Every topic, in the order the page asks its questions, which the page pre-renders hidden for crawlers.</summary>
    public static readonly string[] All = [Name, Goal, Start, Customers, Features, Offline, Errors, Look, Devices, Database, GitHub, Line, General];
}
