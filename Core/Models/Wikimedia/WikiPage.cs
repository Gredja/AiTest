namespace Core.Models.Wikimedia;

public class WikiPage
{
    public int Ns { get; set; }
    public string Title { get; set; }
    public string Missing { get; set; }
    public List<WikiRevision> Revisions { get; set; }
}
