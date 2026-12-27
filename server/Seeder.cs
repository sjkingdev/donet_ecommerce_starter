using System.Net.Http.Json;
using Dapper;
using MySqlConnector;

namespace Hovian;

public static class Seeder
{
    private record Feed(List<FeedProduct> Products);
    private record FeedProduct(string Title, string Description, string Category, decimal Price, int Stock, string? Thumbnail, List<string>? Images);

    public static async Task RunAsync(WebApplication app)
    {
        await using var connection = await app.Services.GetRequiredService<MySqlDataSource>().OpenConnectionAsync();
        await SeedAdminAsync(app, connection);
        await SeedProductsAsync(app, connection);
    }

    // Creates the admin account only when both settings are present
    private static async Task SeedAdminAsync(WebApplication app, MySqlConnection connection)
    {
        var email = app.Configuration["Admin:Email"]?.Trim().ToLowerInvariant();
        var password = app.Configuration["Admin:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)) return;

        var exists = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM users WHERE email = @email", new { email });
        if (exists > 0) return;

        await connection.ExecuteAsync(
            "INSERT INTO users (name, email, password_hash, is_admin) VALUES ('Admin', @email, @hash, TRUE)",
            new { email, hash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12) });
    }

    private static async Task SeedProductsAsync(WebApplication app, MySqlConnection connection)
    {
        if (await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM products") > 0) return;

        try
        {
            var http = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient();
            var feed = await http.GetFromJsonAsync<Feed>("https://dummyjson.com/products?limit=100");

            await using var transaction = await connection.BeginTransactionAsync();
            foreach (var p in feed!.Products)
            {
                await connection.ExecuteAsync(
                    """
                    INSERT INTO products (title, description, category, price, stock, image_url)
                    VALUES (@Title, @Description, @Category, @Price, @Stock, @image)
                    """,
                    new { p.Title, p.Description, p.Category, p.Price, p.Stock, image = p.Images?.FirstOrDefault() ?? p.Thumbnail ?? "" },
                    transaction);
            }
            await transaction.CommitAsync();
            app.Logger.LogInformation("Added {Count} demo products", feed.Products.Count);
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning("Could not load demo products, will retry on next start: {Message}", ex.Message);
        }
    }
}
