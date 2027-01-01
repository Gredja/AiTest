namespace Core.Models.Wikimedia;

public class LangLinkedPage
{
    public int Pageid { get; set; }
    public string Title { get; set; }
    public List<LangLink> Langlinks { get; set; }
}