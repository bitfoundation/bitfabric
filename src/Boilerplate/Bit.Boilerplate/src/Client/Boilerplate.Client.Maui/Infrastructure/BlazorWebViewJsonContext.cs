// [mirror] the types BlazorWebView serializes - keep in sync with:
// - src/Client/Boilerplate.Client.Windows/Infrastructure/WebView/BlazorWebViewJsonContext.cs
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

namespace Boilerplate.Client.Maui.Infrastructure;

/// <summary>
/// BlazorWebView serializes its own messages to the WebView with reflection, and a Native AOT app has no code for these
/// types unless something references them, so the WebView fails before any page renders. <see cref="Include"/> makes
/// the compiler build it.
/// </summary>
[JsonSerializable(typeof(JsonElement[]))]
[JsonSerializable(typeof(object[]))]
[JsonSerializable(typeof(JSCallResultType))]
[JsonSerializable(typeof(JSCallType))]
internal partial class BlazorWebViewJsonContext : JsonSerializerContext
{
    public static void Include() => Default.GetTypeInfo(typeof(object[]));
}
