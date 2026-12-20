// [mirror] the AI chat's feature switches - keep in sync with:
// - src/Shared/SharedSettings.cs (FeatureSwitches)
namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

/// <summary>
/// Which of the chat's features the app's switches give a visitor, who is never signed in on the site: those whose switch
/// is Everyone, while the AI chat's is too. A switch saved on the App settings page comes from the api; one never saved is
/// at its default, Everyone for each of these, as the app's appsettings.json sets it.
/// </summary>
internal sealed record LandingChatFeatures(bool Images, bool Dictation, bool ReadAloud, bool VoiceCalls)
{
    public static LandingChatFeatures Defaults { get; } = new(Images: true, Dictation: true, ReadAloud: true, VoiceCalls: true);

    /// <summary>From the whole app's saved values, as the api's AppSettings/GetClientValues answers them.</summary>
    public static LandingChatFeatures From(IReadOnlyDictionary<string, string?> saved)
    {
        var values = saved.ToDictionary(StringComparer.OrdinalIgnoreCase);

        bool ForEveryone(string name)
            => values.TryGetValue($"FeatureSwitches:{name}", out var value) is false || value is null || string.Equals(value, "Everyone", StringComparison.OrdinalIgnoreCase);

        var chat = ForEveryone("AiChat");

        return new(Images: chat && ForEveryone("AiChatImages"),
                   Dictation: chat && ForEveryone("AiChatDictation"),
                   ReadAloud: chat && ForEveryone("AiChatReadAloud"),
                   VoiceCalls: chat && ForEveryone("VoiceCalls"));
    }
}
