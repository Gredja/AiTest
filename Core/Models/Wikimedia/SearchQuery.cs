namespace Core.Models.Wikimedia;

public class SearchQuery
{
    public SearchInfo SearchInfo { get; set; }
    public List<SearchResult> Search { get; set; }
}
