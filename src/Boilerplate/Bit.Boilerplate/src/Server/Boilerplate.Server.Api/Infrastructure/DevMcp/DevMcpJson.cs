using System.Text.Encodings.Web;

namespace Boilerplate.Server.Api.Infrastructure.DevMcp;

internal static class DevMcpJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Never put into a web page
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(object value) => JsonSerializer.Serialize(value, Options);
}
