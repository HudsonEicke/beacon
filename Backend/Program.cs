using Messaging_App.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Messaging_App.Configuration;
using Messaging_App.Services;
using Microsoft.AspNetCore.RateLimiting;
using Messaging_App.Hubs;
using Microsoft.AspNetCore.HttpOverrides;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1_048_576);

JwtSettings jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>() ?? throw new InvalidOperationException("JwtSettings is not configured.");
byte[] secretKey = Encoding.UTF8.GetBytes(jwtSettings.SecretKey);

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
builder.Services.Configure<EncryptionSettings>(builder.Configuration.GetSection("EncryptionSettings"));

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddOptions<CleanupSettings>().Bind(builder.Configuration.GetSection("CleanupSettings")).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<RateLimitSettings>().Bind(builder.Configuration.GetSection("RateLimitSettings")).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<AuthCookieSettings>().Bind(builder.Configuration.GetSection("AuthCookieSettings")).ValidateDataAnnotations().ValidateOnStart();

string[] allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    });
});

builder.Services.AddSignalR();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(secretKey),
        ClockSkew = TimeSpan.Zero
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            string? token = context.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(token) && context.Request.Path.StartsWithSegments("/hubs/chat"))
                context.Token = token;

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext =>
    {
        RateLimitSettings rateLimitSettings = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitSettings>>().Value;

        return RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            partitionKey => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitSettings.AuthPermitLimit,
                Window = TimeSpan.FromMinutes(rateLimitSettings.AuthWindowMinutes)
            });
    });
});

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSingleton<JwtService>();
builder.Services.AddSingleton<EncryptionService>();
builder.Services.AddDbContext<MessagingAppContext>(options => options.UseNpgsql(builder.Configuration.GetConnectionString("MessagingAppContext"), options => {options.MapEnum<ActivityStatus>("activitystatus"); options.MapEnum<ConversationType>("conversationtype"); options.MapEnum<FriendStatus>("friendstatus");}));
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks().AddDbContextCheck<MessagingAppContext>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ReadStateService>();
builder.Services.AddScoped<FriendService>();
builder.Services.AddSingleton<ConnectionTracker>();
builder.Services.AddSingleton<HubGroupService>();
builder.Services.AddSingleton<PresenceService>();
builder.Services.AddHostedService<DatabaseCleanupService>();
builder.Services.AddHostedService<MessageReEncryptionService>();

WebApplication app = builder.Build();

app.MigrateDatabase();

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
if (!app.Environment.IsDevelopment())
{
    app.UseRateLimiter();
}
app.UseCors("frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");
app.MapHealthChecks("/health");
app.Run();

public partial class Program { }
