using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class WikiPage
{
    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
    public string Missing { get; set; }
    public List<WikiRevision> Revisions { get; set; }
}
