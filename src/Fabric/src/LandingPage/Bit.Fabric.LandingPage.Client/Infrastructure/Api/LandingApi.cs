using System.Text.Json.Serialization;

namespace Bit.Fabric.LandingPage.Client.Infrastructure.Api;

/// <summary>
/// bit Fabric's api, which the landing page calls without signing in, on <see cref="LandingAddresses.Api"/>. Its contracts are copied here
/// rather than referenced from Bit.Fabric.Shared, whose assembly is mostly the app's strings.
/// </summary>
public static class LandingApi
{
    /// <summary>The key of the <see cref="HttpClient"/> whose base address is the api's.</summary>
    public const string HttpClientKey = "api";
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ReleaseVersionDto[]))]
[JsonSerializable(typeof(ReleaseNotesDto))]
[JsonSerializable(typeof(ReleaseStoriesDto))]
[JsonSerializable(typeof(StartVoiceCallRequestDto))]
[JsonSerializable(typeof(StartVoiceCallResponseDto))]
[JsonSerializable(typeof(TranscribeSpeechResponseDto))]
[JsonSerializable(typeof(SynthesizeSpeechRequestDto))]
[JsonSerializable(typeof(Dictionary<string, string?>))]
[JsonSerializable(typeof(string))]
public partial class LandingApiJsonContext : JsonSerializerContext
{
}
