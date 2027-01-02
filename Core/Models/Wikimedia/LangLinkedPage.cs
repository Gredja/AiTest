namespace Core.Models.Wikimedia;

public class LangLinkedPage
{
    public int PageId { get; set; }
    public string Title { get; set; }
    public List<LangLink> Langlinks { get; set; }
}
