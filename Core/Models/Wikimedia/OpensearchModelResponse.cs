using System.Text.Json.Serialization;

namespace Core.Models.Wikimedia;

[JsonConverter(typeof(OpensearchResponseConverter))]
public class OpensearchModelResponse
{
    public string Term { get; set; }
    public List<string> Titles { get; set; }
    public List<string> Descriptions { get; set; }
    public List<string> Urls { get; set; }
}