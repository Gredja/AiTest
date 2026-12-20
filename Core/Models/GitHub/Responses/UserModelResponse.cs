using Core.Attributes;
using Core.Models.Generic;
using System.Text.Json.Serialization;

namespace Core.Models.GitHub;

public class UserModelResponse : IdModel<long>
{
    [RequiredField]
    public string Login { get; set; }

    public string Name { get; set; }

    public string Email { get; set; }

    [JsonPropertyName(JsonFields.AvatarUrl)]
    public string AvatarUrl { get; set; }

    public string Bio { get; set; }

    [JsonPropertyName(JsonFields.PublicRepos)]
    public int? PublicRepos { get; set; }

    public int? Followers { get; set; }

    public int? Following { get; set; }

    [JsonPropertyName(JsonFields.HtmlUrl)]
    public string HtmlUrl { get; set; }
}
