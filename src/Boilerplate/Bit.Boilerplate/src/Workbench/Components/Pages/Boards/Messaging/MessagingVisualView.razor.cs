namespace Boilerplate.Workbench.Components.Pages.Boards.Messaging;

/// <summary>A visual among the Messaging guide's text (<see cref="MessagingVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class MessagingVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class MessagingVisuals
{
    /// <summary>Every channel a message can come through, all ending in PubSubService.</summary>
    public const string Channels = "channels";

    /// <summary>A push notification from the server's request to the page a tap opens.</summary>
    public const string PushFlow = "push-flow";
}
