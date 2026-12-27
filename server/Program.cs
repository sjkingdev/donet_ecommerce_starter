using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Hovian;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Hovian")
    ?? throw new InvalidOperationException("Missing connection string 'Hovian'");

var secret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrEmpty(secret) && builder.Environment.IsDevelopment())
{
    // Development only: create a random secret once and keep it in a git-ignored file
    var path = Path.Combine(builder.Environment.ContentRootPath, ".jwtsecret");
    if (!File.Exists(path))
        File.WriteAllText(path, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    secret = File.ReadAllText(path).Trim();
}
if (secret is null || secret.Length < 32)
    throw new InvalidOperationException("Set Jwt:Secret (at least 32 characters)");

var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

builder.Services.AddSingleton(new MySqlDataSource(connectionString));
builder.Services.AddHttpClient();
builder.Services.AddSingleton<Payments>();
builder.Services.AddSingleton(new Tokens(key, secure: !builder.Environment.IsDevelopment()));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = false,
            ValidateAudience = false,
        };
        options.Events = new JwtBearerEvents
        {
            // The token travels in an httpOnly cookie, not the Authorization header
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies[Tokens.Cookie];
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return context.Response.WriteAsJsonAsync(new { error = "Please log in" });
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Too many attempts, try again later" }, token);
    };
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(15) }));
});

var app = builder.Build();

app.UseExceptionHandler(handler => handler.Run(context =>
    context.Response.WriteAsJsonAsync(new { error = "Something went wrong" })));
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAuthEndpoints();
app.MapProductEndpoints();
app.MapOrderEndpoints();
app.MapAdminEndpoints();

await CreateDatabaseAsync(app, connectionString);
await Seeder.RunAsync(app);
app.Run();

// Creates the database and tables if needed
static async Task CreateDatabaseAsync(WebApplication app, string connectionString)
{
    var server = new MySqlConnectionStringBuilder(connectionString);
    var name = server.Database.Replace("`", "``");
    server.Database = "";

    await using (var connection = new MySqlConnection(server.ConnectionString))
        await connection.ExecuteAsync($"CREATE DATABASE IF NOT EXISTS `{name}` CHARACTER SET utf8mb4");

    var db = app.Services.GetRequiredService<MySqlDataSource>();
    await using var tables = await db.OpenConnectionAsync();
    await tables.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql")));
}
