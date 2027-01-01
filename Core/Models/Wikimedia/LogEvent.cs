namespace Core.Models.Wikimedia;

public class LogEvent
{
    public long Logid { get; set; }
    public int Ns { get; set; }
    public string Title { get; set; }
    public string Type { get; set; }
    public string Action { get; set; }
    public string User { get; set; }
    public string Timestamp { get; set; }
}