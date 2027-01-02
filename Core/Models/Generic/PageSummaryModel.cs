using System.Text.Json.Serialization;

namespace Core.Models.Generic;

public class PageSummaryModel
{
    [JsonPropertyName(Wikimedia.JsonFields.Pageid)]
    public int PageId { get; set; }

    [JsonPropertyName(Wikimedia.JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
}
