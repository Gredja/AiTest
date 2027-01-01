namespace Core.Models.Wikimedia;

public class LinkedPage
{
    public int Pageid { get; set; }
    public int Ns { get; set; }
    public string Title { get; set; }
    public List<WikiLink> Links { get; set; }
}