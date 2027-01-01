namespace Core.Models.Wikimedia;

public class ParseInfo
{
    public string Title { get; set; }
    public int Pageid { get; set; }
    public StarContent Wikitext { get; set; }
}