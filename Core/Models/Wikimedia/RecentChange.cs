using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class RecentChange
{
    public string Type { get; set; }

    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
    public int PageId { get; set; }
    public long Revid { get; set; }
    public long Rcid { get; set; }
    public string Timestamp { get; set; }
}
