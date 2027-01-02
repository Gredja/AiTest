using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class WikiPageInfo
{
    public int? PageId { get; set; }

    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
    public string Contentmodel { get; set; }
    public string Pagelanguage { get; set; }
    public string Touched { get; set; }
    public long? Lastrevid { get; set; }
    public int? Length { get; set; }
    public string Missing { get; set; }
    public int? Index { get; set; }
}
