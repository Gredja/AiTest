using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class StarContent
{
    [JsonPropertyName(JsonFields.StarContent)]
    public string Content { get; set; }
}
