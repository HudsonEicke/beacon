namespace Backend.Tests.Helpers;

// one logged-in session: the access token from the response body and the refresh token from its cookie
public class TestSession
{
    public string accessToken { get; set; } = string.Empty;
    public string refreshToken { get; set; } = string.Empty;
}
