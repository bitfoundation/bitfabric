using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Shared.Features.OfflineSync;

/// <summary>
/// The JSON of what the devices and the server sync. Apart from <see cref="AppJsonContext"/>, which the web app reads as it
/// starts, before it has downloaded bit Bsync.
/// </summary>
[JsonSourceGenerationOptions(AllowTrailingCommas = true, PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(OfflineTodoItemDto))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<OfflineTodoItemDto>))]
[JsonSerializable(typeof(BsyncPushRequest<OfflineTodoItemDto>))]
[JsonSerializable(typeof(BsyncPushResult<OfflineTodoItemDto>))]
public partial class OfflineSyncJsonContext : JsonSerializerContext
{
}
