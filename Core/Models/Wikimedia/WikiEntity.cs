namespace Core.Models.Wikimedia;

public class WikiEntity
{
    public string Id { get; set; }
    public string Type { get; set; }
    public string Datatype { get; set; }
    public string Missing { get; set; }
    public long? Lastrevid { get; set; }
    public string Modified { get; set; }
    public Dictionary<string, LanguageLabel> Labels { get; set; }
    public Dictionary<string, LanguageLabel> Descriptions { get; set; }
    public Dictionary<string, object> Claims { get; set; }
}