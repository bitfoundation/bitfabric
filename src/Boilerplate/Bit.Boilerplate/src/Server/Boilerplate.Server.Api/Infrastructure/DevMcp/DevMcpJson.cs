namespace Boilerplate.Server.Api.Infrastructure.DevMcp;

internal static class DevMcpJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(object value) => JsonSerializer.Serialize(value, Options);
}
