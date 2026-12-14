using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Messaging_App.Configuration;
using Messaging_App.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Messaging_App.Services;

public class AuthService
{
    private readonly MessagingAppContext db;
    private readonly JwtService jwtService;
    private readonly JwtSettings jwtSettings;
    private readonly AuthCookieSettings authCookieSettings;

    public AuthService(MessagingAppContext db, JwtService jwtService, IOptions<JwtSettings> jwtSettings, IOptions<AuthCookieSettings> authCookieSettings)
    {
        this.db = db;
        this.jwtService = jwtService;
        this.jwtSettings = jwtSettings.Value;
        this.authCookieSettings = authCookieSettings.Value;
    }

    public async Task<AuthResult> IssueTokens(User user, HttpContext httpContext)
    {
        Claim[] claims = {new Claim(ClaimTypes.Name, user.username), new Claim(ClaimTypes.NameIdentifier, user.id.ToString())};

        string accessToken = jwtService.GenerateAccessToken(claims);
        string refreshToken = jwtService.GenerateRefreshToken();

        RefreshToken newToken = new RefreshToken();
        newToken.userID = user.id;
        newToken.token = HashRefreshToken(refreshToken);
        newToken.expiresDate = DateTimeOffset.UtcNow.AddDays(jwtSettings.RefreshTokenExpirationDays);
        await DeleteExpiredRefreshTokens(user.id);
        await SaveRefreshToken(newToken);

        CookieOptions cookieOptions = CreateRefreshCookieOptions(httpContext);
        cookieOptions.Expires = newToken.expiresDate;
        httpContext.Response.Cookies.Append(authCookieSettings.Name, refreshToken, cookieOptions);

        AuthResult result = new AuthResult();
        result.success = true;
        result.accessToken = accessToken;

        return result;
    }

    public string? ReadRefreshTokenCookie(HttpRequest request)
    {
        return request.Cookies[authCookieSettings.Name];
    }

    public void ClearRefreshTokenCookie(HttpContext httpContext)
    {
        httpContext.Response.Cookies.Delete(authCookieSettings.Name, CreateRefreshCookieOptions(httpContext));
    }

    public async Task<RefreshToken?> GetStoredRefreshToken(string refreshToken)
    {
        string hashedToken = HashRefreshToken(refreshToken);
        RefreshToken? foundToken = await db.RefreshTokens.FirstOrDefaultAsync(token => token.token == hashedToken);
        return foundToken;
    }

    public async Task SaveRefreshToken(RefreshToken refreshToken)
    {
        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync();
    }

    public async Task RevokeRefreshToken(RefreshToken refreshToken)
    {
        refreshToken.revoked = true;
        await db.SaveChangesAsync();
    }

    public async Task DeleteExpiredRefreshTokens(long userID)
    {
        await db.RefreshTokens.Where(token => token.userID == userID && token.expiresDate < DateTimeOffset.UtcNow).ExecuteDeleteAsync();
    }

    private static string HashRefreshToken(string refreshToken)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
    }

    private CookieOptions CreateRefreshCookieOptions(HttpContext httpContext)
    {
        CookieOptions cookieOptions = new CookieOptions();
        cookieOptions.HttpOnly = true;
        cookieOptions.Secure = httpContext.Request.IsHttps;
        cookieOptions.SameSite = SameSiteMode.Strict;
        cookieOptions.Path = authCookieSettings.Path;
        cookieOptions.IsEssential = true;

        return cookieOptions;
    }
}
