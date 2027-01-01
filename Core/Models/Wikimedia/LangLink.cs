using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class LangLink
{
    public string Lang { get; set; }

    [JsonPropertyName(JsonFields.StarContent)]
    public string Content { get; set; }
}