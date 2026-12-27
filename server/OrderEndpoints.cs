using System.Security.Claims;
using System.Text.Json;
using Dapper;
using MySqlConnector;

namespace Hovian;

public record BasketLine(int ProductId, int Quantity);
public record CheckoutRequest(List<BasketLine>? Items, string? Name, string? Address1, string? Address2, string? City, string? Postcode, string? Provider);

public static class OrderEndpoints
{
    private const decimal ShippingFee = 4.99m;
    private const decimal FreeShippingFrom = 50m;

    public static void MapOrderEndpoints(this WebApplication app)
    {
        app.MapGet("/api/checkout/providers", (Payments payments) =>
            Results.Ok(new { stripe = payments.Stripe, paypal = payments.PayPal, demo = payments.Demo }));

        app.MapPost("/api/checkout", async (CheckoutRequest input, ClaimsPrincipal user, MySqlDataSource db, Payments payments, ILogger<Payments> logger) =>
        {
            if (!payments.IsAvailable(input.Provider)) return Error("That payment method is not available");

            var name = input.Name?.Trim() ?? "";
            var address1 = input.Address1?.Trim() ?? "";
            var address2 = input.Address2?.Trim() ?? "";
            var city = input.City?.Trim() ?? "";
            var postcode = input.Postcode?.Trim().ToUpperInvariant() ?? "";
            if (name.Length is 0 or > 100 || address1.Length is 0 or > 150 || address2.Length > 150
                || city.Length is 0 or > 80 || postcode.Length is 0 or > 12)
                return Error("Check your delivery address");

            if (input.Items is not { Count: > 0 and <= 50 } || input.Items.Any(i => i is null || i.Quantity is < 1 or > 20))
                return Error("Your basket is not valid");
            var wanted = input.Items.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

            await using var connection = await db.OpenConnectionAsync();
            var products = (await connection.QueryAsync<Product>(
                $"{Product.Select} WHERE id IN @ids AND is_active = TRUE", new { ids = wanted.Keys.ToArray() })).ToList();
            if (products.Count != wanted.Count) return Error("Something in your basket is no longer sold");

            var short_ = products.FirstOrDefault(p => p.Stock < wanted[p.Id]);
            if (short_ is not null) return Error($"Only {short_.Stock} of {short_.Title} left");

            // Prices come from the database, never from the browser
            var items = products.Select(p => new OrderItem
            {
                ProductId = p.Id, Title = p.Title, UnitPrice = p.Price, Quantity = wanted[p.Id],
            }).ToList();
            var subtotal = items.Sum(i => i.UnitPrice * i.Quantity);
            var shipping = subtotal >= FreeShippingFrom ? 0 : ShippingFee;
            var order = new Order { Shipping = shipping, Total = subtotal + shipping, Provider = input.Provider!, Items = items };

            await using (var transaction = await connection.BeginTransactionAsync())
            {
                order.Id = await connection.ExecuteScalarAsync<int>(
                    """
                    INSERT INTO orders (user_id, shipping, total, name, address1, address2, city, postcode, provider)
                    VALUES (@userId, @Shipping, @Total, @name, @address1, @address2, @city, @postcode, @Provider);
                    SELECT LAST_INSERT_ID();
                    """,
                    new { userId = user.Id(), order.Shipping, order.Total, name, address1, address2, city, postcode, order.Provider },
                    transaction);

                foreach (var item in items)
                {
                    item.OrderId = order.Id;
                    await connection.ExecuteAsync(
                        "INSERT INTO order_items (order_id, product_id, title, unit_price, quantity) VALUES (@OrderId, @ProductId, @Title, @UnitPrice, @Quantity)",
                        item, transaction);
                }
                await transaction.CommitAsync();
            }

            try
            {
                var started = await payments.StartAsync(order);
                await connection.ExecuteAsync(
                    "UPDATE orders SET payment_ref = @Reference WHERE id = @Id", new { started.Reference, order.Id });
                return Results.Ok(new { url = started.Url });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not start payment for order {Id}", order.Id);
                await connection.ExecuteAsync("DELETE FROM orders WHERE id = @Id", new { order.Id });
                return Results.Json(new { error = "Could not reach the payment provider. Check the API window." }, statusCode: 502);
            }
        }).RequireAuthorization();

        // Called when the buyer comes back. The server checks with the provider itself.
        app.MapPost("/api/orders/{id:int}/confirm", async (int id, ClaimsPrincipal user, MySqlDataSource db, Payments payments) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            const string mine = "WHERE id = @id AND user_id = @userId";
            var args = new { id, userId = user.Id() };

            var order = (await Orders.FindAsync(connection, mine, args)).FirstOrDefault();
            if (order is null) return Results.NotFound(new { error = "Order not found" });

            if (order.Status == "pending" && await payments.VerifyAsync(order))
            {
                await Orders.MarkPaidAsync(connection, id);
                order = (await Orders.FindAsync(connection, mine, args))[0];
            }
            return Results.Ok(new { order });
        }).RequireAuthorization();

        app.MapGet("/api/orders", async (ClaimsPrincipal user, MySqlDataSource db) =>
        {
            await using var connection = await db.OpenConnectionAsync();
            var orders = await Orders.FindAsync(connection,
                "WHERE user_id = @userId AND status <> 'pending' ORDER BY id DESC", new { userId = user.Id() });
            return Results.Ok(new { orders });
        }).RequireAuthorization();

        // Covers buyers who pay with Stripe and close the tab before returning
        app.MapPost("/api/webhooks/stripe", async (HttpRequest request, MySqlDataSource db, Payments payments) =>
        {
            using var reader = new StreamReader(request.Body);
            var payload = await reader.ReadToEndAsync();
            if (!payments.IsFromStripe(payload, request.Headers["Stripe-Signature"].ToString())) return Results.BadRequest();

            using var json = JsonDocument.Parse(payload);
            var type = json.RootElement.GetProperty("type").GetString();
            if (type is "checkout.session.completed" or "checkout.session.async_payment_succeeded")
            {
                var sessionId = json.RootElement.GetProperty("data").GetProperty("object").GetProperty("id").GetString();
                await using var connection = await db.OpenConnectionAsync();
                var order = (await Orders.FindAsync(connection,
                    "WHERE payment_ref = @sessionId AND provider = 'stripe'", new { sessionId })).FirstOrDefault();
                if (order is { Status: "pending" } && await payments.VerifyAsync(order))
                    await Orders.MarkPaidAsync(connection, order.Id);
            }
            return Results.Ok();
        });
    }

    private static IResult Error(string message) => Results.BadRequest(new { error = message });
}
