using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

public class LogEvent
{
    public long Logid { get; set; }

    [JsonPropertyName(JsonFields.Ns)]
    public int Namespace { get; set; }

    public string Title { get; set; }
    public string Type { get; set; }
    public string Action { get; set; }
    public string User { get; set; }
    public string Timestamp { get; set; }
}
