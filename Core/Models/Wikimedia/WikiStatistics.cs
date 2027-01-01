namespace Core.Models.Wikimedia;

public class WikiStatistics
{
    public int Pages { get; set; }
    public int Articles { get; set; }
    public long Edits { get; set; }
    public int Images { get; set; }
    public int Users { get; set; }
    public int Activeusers { get; set; }
    public int Admins { get; set; }
}