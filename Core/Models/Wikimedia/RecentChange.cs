namespace Core.Models.Wikimedia;

public class RecentChange
{
    public string Type { get; set; }
    public int Ns { get; set; }
    public string Title { get; set; }
    public int Pageid { get; set; }
    public long Revid { get; set; }
    public long Rcid { get; set; }
    public string Timestamp { get; set; }
}