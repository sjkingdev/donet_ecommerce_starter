using Dapper;
using MySqlConnector;

namespace Hovian;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this WebApplication app)
    {
        app.MapGet("/api/products", async (string? search, string? category, MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var products = await connection.QueryAsync<Product>(
                $"""
                {Product.Select}
                WHERE is_active = TRUE
                  AND (@search = '' OR LOCATE(@search, title) > 0)
                  AND (@category = '' OR category = @category)
                ORDER BY title
                """,
                new { search = search?.Trim() ?? "", category = category ?? "" });
            return Results.Ok(new { products });
        });

        app.MapGet("/api/products/{id:int}", async (int id, MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var product = await connection.QuerySingleOrDefaultAsync<Product>(
                $"{Product.Select} WHERE id = @id AND is_active = TRUE", new { id });
            return product is null
                ? Results.NotFound(new { error = "Product not found" })
                : Results.Ok(new { product });
        });

        app.MapGet("/api/categories", async (MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var categories = await connection.QueryAsync<string>(
                "SELECT DISTINCT category FROM products WHERE is_active = TRUE ORDER BY category");
            return Results.Ok(new { categories });
        });
    }
}
