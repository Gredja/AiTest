using System.Text.Json;
using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

// MediaWiki opensearch returns a heterogeneous JSON array [term, titles, descriptions, urls]
// — a root array cannot map onto a class without an explicit element-wise converter
public class OpensearchResponseConverter : JsonConverter<OpensearchModelResponse>
{
    public override OpensearchModelResponse Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;

        return new OpensearchModelResponse
        {
            Term = root[0].GetString() ?? string.Empty,
            Titles = ReadStringArray(root[1]),
            Descriptions = ReadStringArray(root[2]),
            Urls = ReadStringArray(root[3])
        };
    }

    public override void Write(
        Utf8JsonWriter writer,
        OpensearchModelResponse value,
        JsonSerializerOptions options) =>
        throw new NotSupportedException("Opensearch responses are read-only in this suite");

    private static List<string> ReadStringArray(JsonElement element) =>
        element.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToList();
}