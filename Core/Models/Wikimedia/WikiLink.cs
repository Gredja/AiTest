using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class WikiLink
{
    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
}
