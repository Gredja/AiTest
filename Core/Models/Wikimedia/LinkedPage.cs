using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class LinkedPage
{
    public int PageId { get; set; }

    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
    public List<WikiLink> Links { get; set; }
}
