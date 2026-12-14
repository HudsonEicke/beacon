using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Backend.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace Backend.Tests.Integration;

public class AuthTests : IntegrationTestBase
{
    public AuthTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    //REGISTER
    [Fact]
    public async Task Register_WithValidRequest_ReturnsOkWithTokens()
    {
        //arrange
        RegisterRequest request = new RegisterRequest
        {
            username = "registertest",
            email = "registertest@email.com",
            password = "Test123!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        AuthResult? result = await response.Content.ReadFromJsonAsync<AuthResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.True(result.success);
        Assert.NotEmpty(result.accessToken);
        Assert.NotEmpty(GetRefreshToken(response));
    }

    [Fact]
    public async Task Register_WithDuplicateUsername_ReturnsConflict()
    {
        //arrange
        RegisterRequest request = new RegisterRequest
        {
            username = "duplicateuser",
            email = "duplicate@email.com",
            password = "Test123!"
        };
        await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        RegisterRequest duplicate = new RegisterRequest
        {
            username = "duplicateuser",
            email = "different@email.com",
            password = "Test123!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", duplicate, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_SameUsernameAtOnce_OneSucceedsAndOneConflicts()
    {
        //arrange
        RegisterRequest first = new RegisterRequest { username = "racereguser", email = "racereg1@email.com", password = "Test123!" };
        RegisterRequest second = new RegisterRequest { username = "racereguser", email = "racereg2@email.com", password = "Test123!" };

        //act
        HttpResponseMessage[] responses = await Task.WhenAll(client.PostAsJsonAsync("/auth/register", first, TestContext.Current.CancellationToken), client.PostAsJsonAsync("/auth/register", second, TestContext.Current.CancellationToken));

        //assert: the loser gets a 409, never a 500
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(response => response.StatusCode).OrderBy(status => status).ToArray());
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_ReturnsConflict()
    {
        //arrange
        RegisterRequest request = new RegisterRequest
        {
            username = "uniqueuser",
            email = "sharedemail@email.com",
            password = "Test123!"
        };
        await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        RegisterRequest duplicate = new RegisterRequest
        {
            username = "differentuser",
            email = "sharedemail@email.com",
            password = "Test123!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", duplicate, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithEmptyFields_ReturnsBadRequest()
    {
        //arrange
        RegisterRequest request = new RegisterRequest
        {
            username = "",
            email = "",
            password = ""
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithReservedUsername_ReturnsBadRequest()
    {
        //arrange
        RegisterRequest request = new RegisterRequest
        {
            username = "Me",
            email = "reservedme@email.com",
            password = "Test123!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    //LOGIN
    [Fact]
    public async Task Login_WithValidCredentials_ReturnsOkWithTokens()
    {
        //arrange
        RegisterRequest registerRequest = new RegisterRequest
        {
            username = "logintest",
            email = "logintest@email.com",
            password = "Test123!"
        };
        await client.PostAsJsonAsync("/auth/register", registerRequest, TestContext.Current.CancellationToken);

        LoginRequest loginRequest = new LoginRequest
        {
            username = "logintest",
            password = "Test123!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", loginRequest, TestContext.Current.CancellationToken);
        AuthResult? result = await response.Content.ReadFromJsonAsync<AuthResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.True(result.success);
        Assert.NotEmpty(result.accessToken);
        Assert.NotEmpty(GetRefreshToken(response));
    }

    [Fact]
    public async Task Login_NeverPutsRefreshTokenInBody()
    {
        //arrange
        await Register("loginnobodytoken");

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", new LoginRequest { username = "loginnobodytoken", password = TestPassword }, TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("refreshToken", body);
        Assert.DoesNotContain(GetRefreshToken(response), body);
    }

    [Fact]
    public async Task Login_SetsHttpOnlyStrictCookieOnAuthPath()
    {
        //arrange
        await Register("logincookieattrs");

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", new LoginRequest { username = "logincookieattrs", password = TestPassword }, TestContext.Current.CancellationToken);
        SetCookieHeaderValue? cookie = FindRefreshCookie(response);

        //assert
        Assert.NotNull(cookie);
        Assert.True(cookie.HttpOnly);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/auth", cookie.Path.Value);
        Assert.False(cookie.Secure);
        Assert.NotNull(cookie.Expires);
        Assert.InRange(cookie.Expires.Value, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));
    }

    [Fact]
    public async Task Login_OverHttps_SetsSecureCookie()
    {
        //arrange
        await Register("logincookiesecure");
        HttpClient httpsClient = CreateClient("https://localhost");

        //act
        HttpResponseMessage response = await httpsClient.PostAsJsonAsync("/auth/login", new LoginRequest { username = "logincookiesecure", password = TestPassword }, TestContext.Current.CancellationToken);
        SetCookieHeaderValue? cookie = FindRefreshCookie(response);

        //assert
        Assert.NotNull(cookie);
        Assert.True(cookie.Secure);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsUnauthorized()
    {
        //arrange
        RegisterRequest registerRequest = new RegisterRequest
        {
            username = "loginwrongpass",
            email = "loginwrongpass@email.com",
            password = "Test123!"
        };
        await client.PostAsJsonAsync("/auth/register", registerRequest, TestContext.Current.CancellationToken);

        LoginRequest loginRequest = new LoginRequest
        {
            username = "loginwrongpass",
            password = "WrongPassword!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", loginRequest, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithNonExistentUser_ReturnsUnauthorized()
    {
        //arrange
        LoginRequest loginRequest = new LoginRequest
        {
            username = "nonexistentuser",
            password = "Test123!"
        };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", loginRequest, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    //REFRESH
    [Fact]
    public async Task Refresh_WithValidCookie_ReturnsNewAccessTokenAndRotatesCookie()
    {
        //arrange
        TestSession session = await Register("refreshtest");

        //act
        HttpResponseMessage response = await PostRefresh(session.refreshToken);
        AuthResult? result = await response.Content.ReadFromJsonAsync<AuthResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.NotEmpty(result.accessToken);
        Assert.NotEqual(session.refreshToken, GetRefreshToken(response));
    }

    [Fact]
    public async Task Refresh_WithoutCookie_ReturnsUnauthorized()
    {
        //act
        HttpResponseMessage response = await client.PostAsync("/auth/refresh", null, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithInvalidToken_ReturnsUnauthorizedAndClearsCookie()
    {
        //act
        HttpResponseMessage response = await PostRefresh("invalid");
        SetCookieHeaderValue? cookie = FindRefreshCookie(response);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotNull(cookie);
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData("/auth/refresh")]
    [InlineData("/auth/logout")]
    public async Task CookieEndpoint_WithoutRequestedWithHeader_ReturnsBadRequestAndKeepsSession(string url)
    {
        //arrange
        TestSession session = await Register(url.EndsWith("refresh") ? "csrfrefresh" : "csrflogout");
        HttpClient clientWithoutHeader = CreateClient(sendRequestedWithHeader: false);

        //act
        HttpResponseMessage response = await clientWithoutHeader.SendAsync(CreateCookieRequest(url, session.refreshToken), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(FindRefreshCookie(response));
        HttpResponseMessage refreshResponse = await PostRefresh(session.refreshToken);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task Login_WithoutRequestedWithHeader_ReturnsBadRequest()
    {
        //arrange
        await Register("csrflogin");
        HttpClient clientWithoutHeader = CreateClient(sendRequestedWithHeader: false);

        //act
        HttpResponseMessage response = await clientWithoutHeader.PostAsJsonAsync("/auth/login", new LoginRequest { username = "csrflogin", password = TestPassword }, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(FindRefreshCookie(response));
    }

    [Fact]
    public async Task Refresh_WithReusedToken_RevokesEverySession()
    {
        //arrange: two sessions, and the first one's refresh token is used once
        TestSession firstSession = await Register("reusetoken");
        TestSession secondSession = await LoginSession("reusetoken");
        HttpResponseMessage rotateResponse = await PostRefresh(firstSession.refreshToken);
        await AssertSuccess(rotateResponse);
        string rotatedRefreshToken = GetRefreshToken(rotateResponse);

        //act: the replaced token is used again, as a thief holding a copy would
        HttpResponseMessage response = await PostRefresh(firstSession.refreshToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        HttpResponseMessage rotatedResponse = await PostRefresh(rotatedRefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, rotatedResponse.StatusCode);
        HttpResponseMessage secondSessionResponse = await PostRefresh(secondSession.refreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, secondSessionResponse.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_ReturnsUnauthorized()
    {
        //arrange
        TestSession session = await Register("expiredtoken");
        string hashedToken = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(session.refreshToken)));
        await WithDatabase(async db => await db.RefreshTokens.Where(token => token.token == hashedToken).ExecuteUpdateAsync(setters => setters.SetProperty(token => token.expiresDate, DateTimeOffset.UtcNow.AddMinutes(-1)), TestContext.Current.CancellationToken));

        //act
        HttpResponseMessage response = await PostRefresh(session.refreshToken);
        AuthResult? result = await response.Content.ReadFromJsonAsync<AuthResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Token has expired", result?.message);
    }

    //LOGOUT
    [Fact]
    public async Task Logout_WithValidCookie_ReturnsOkAndClearsCookie()
    {
        //arrange
        TestSession session = await Register("logouttest");

        //act
        HttpResponseMessage response = await PostLogout(session.refreshToken);
        SetCookieHeaderValue? cookie = FindRefreshCookie(response);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(cookie);
        Assert.Equal("/auth", cookie.Path.Value);
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Logout_WithoutCookie_ReturnsOk()
    {
        //act
        HttpResponseMessage response = await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ThenRefresh_ReturnsUnauthorized()
    {
        //arrange
        TestSession session = await Register("logoutrefreshtest");
        await AssertSuccess(await PostLogout(session.refreshToken));

        //act
        HttpResponseMessage response = await PostRefresh(session.refreshToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithUsernameOverMaxLength_ReturnsBadRequest()
    {
        //arrange
        RegisterRequest request = new RegisterRequest { username = new string('u', 33), email = "lmlongname@email.com", password = "Test123!" };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithPasswordUnderMinLength_ReturnsBadRequest()
    {
        //arrange
        RegisterRequest request = new RegisterRequest { username = "lmshortpass", email = "lmshortpass@email.com", password = "Test123" };

        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
