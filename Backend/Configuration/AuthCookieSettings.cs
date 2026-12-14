using System.ComponentModel.DataAnnotations;

namespace Messaging_App.Configuration;

public class AuthCookieSettings
{
    [Required]
    [RegularExpression("^[A-Za-z0-9_-]+$")]
    public string Name { get; set; } = "beacon_refresh";

    [Required]
    [RegularExpression("^/.*")]
    public string Path { get; set; } = "/auth";
}
