namespace Core.Models.Wikimedia;

public class SearchEntitiesModelResponse
{
    public EntitySearchInfo SearchInfo { get; set; }
    public List<SearchEntityResult> Search { get; set; }
}