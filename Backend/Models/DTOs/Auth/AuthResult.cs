namespace Messaging_App.Models.DTOs.Auth;

public class AuthResult
{
    public bool success { get; set; } = false;
    public string message { get; set; } = string.Empty;
    public string accessToken { get; set; } = string.Empty;
}
