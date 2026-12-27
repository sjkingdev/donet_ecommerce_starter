using System.Security.Claims;
using Dapper;
using MySqlConnector;

namespace Hovian;

public record ProductRequest(string? Title, string? Description, string? Category, decimal Price, int Stock, string? ImageUrl, bool IsActive);

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization();

        // Checked against the database on every request
        admin.AddEndpointFilter(async (context, next) =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<MySqlDataSource>();
            await using (var connection = await db.OpenConnectionAsync())
            {
                var isAdmin = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM users WHERE id = @id AND is_admin = TRUE",
                    new { id = context.HttpContext.User.Id() });
                if (isAdmin == 0) return Results.Json(new { error = "Admins only" }, statusCode: 403);
            }
            return await next(context);
        });

        admin.MapGet("/products", async (MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var products = await connection.QueryAsync<Product>($"{Product.Select} ORDER BY id DESC");
            return Results.Ok(new { products });
        });

        admin.MapPost("/products", async (ProductRequest input, MySqlDataSource db) =>
        {
            if (Validate(input) is { } problem) return problem;
            await using var connection = await db.OpenConnectionAsync();
            await connection.ExecuteAsync(
                """
                INSERT INTO products (title, description, category, price, stock, image_url, is_active)
                VALUES (@Title, @Description, @Category, @Price, @Stock, @ImageUrl, @IsActive)
                """, Clean(input));
            return Results.NoContent();
        });

        admin.MapPut("/products/{id:int}", async (int id, ProductRequest input, MySqlDataSource db) =>
        {
            if (Validate(input) is { } problem) return problem;
            await using var connection = await db.OpenConnectionAsync();
            var args = new DynamicParameters(Clean(input));
            args.Add("id", id);
            var rows = await connection.ExecuteAsync(
                """
                UPDATE products SET title = @Title, description = @Description, category = @Category,
                  price = @Price, stock = @Stock, image_url = @ImageUrl, is_active = @IsActive
                WHERE id = @id
                """, args);
            return rows == 0 ? Results.NotFound(new { error = "Product not found" }) : Results.NoContent();
        });

        admin.MapGet("/orders", async (MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var orders = await Orders.FindAsync(connection, "WHERE status <> 'pending' ORDER BY id DESC");
            return Results.Ok(new { orders });
        });

        admin.MapPatch("/orders/{id:int}/ship", async (int id, MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var rows = await connection.ExecuteAsync(
                "UPDATE orders SET status = 'shipped' WHERE id = @id AND status = 'paid'", new { id });
            return rows == 0 ? Error("Only paid orders can be shipped") : Results.NoContent();
        });
    }

    private static IResult? Validate(ProductRequest p)
    {
        if (string.IsNullOrWhiteSpace(p.Title) || p.Title.Length > 150) return Error("Title is required (max 150 characters)");
        if (string.IsNullOrWhiteSpace(p.Category) || p.Category.Length > 60) return Error("Category is required (max 60 characters)");
        if ((p.Description?.Length ?? 0) > 5000) return Error("Description is too long");
        if (p.Price is < 0.5m or > 100000) return Error("Price must be between £0.50 and £100,000");
        if (p.Stock < 0) return Error("Stock cannot be negative");
        var url = p.ImageUrl?.Trim() ?? "";
        if (url.Length > 500 || (url.Length > 0 && !url.StartsWith("https://"))) return Error("Image must be an https:// address");
        return null;
    }

    private static ProductRequest Clean(ProductRequest p) => p with
    {
        Title = p.Title!.Trim(),
        Category = p.Category!.Trim(),
        Description = p.Description?.Trim() ?? "",
        ImageUrl = p.ImageUrl?.Trim() ?? "",
        Price = Math.Round(p.Price, 2),
    };

    private static IResult Error(string message) => Results.BadRequest(new { error = message });
}
