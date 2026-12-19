using System.Text.Json.Serialization;

namespace Core.Models.GitHub;

public class CommitAuthor
{
    public string Name { get; set; }

    public string Email { get; set; }

    [JsonPropertyName(JsonFields.Date)]
    public DateTime Date { get; set; }
}
