using System.Text.Json;
using System.Text.Json.Serialization;

namespace Akarui.Shared.Protocol;

/// <summary>How the engine's JSON is read: camelCase names, and the "kind" of a question anywhere in it.</summary>
public static class AkaruiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static JsonElement ToElement(object value)
    {
        return JsonSerializer.SerializeToElement(value, Options);
    }
}

/// <summary>A value to choose and how to call it. Values are text or numbers.</summary>
public sealed record Choice(JsonElement Value, string Label)
{
    public string ValueText => Value.ValueKind == JsonValueKind.String ? Value.GetString()! : Value.GetRawText();
}
