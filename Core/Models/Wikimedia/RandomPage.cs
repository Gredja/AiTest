using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class RandomPage
{
    public int Id { get; set; }

    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
}
