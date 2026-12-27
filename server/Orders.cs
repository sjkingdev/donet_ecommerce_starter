using Dapper;
using MySqlConnector;

namespace Hovian;

public static class Orders
{
    private const string Select = """
        SELECT id AS Id, status AS Status, shipping AS Shipping, total AS Total, name AS Name,
               address1 AS Address1, address2 AS Address2, city AS City, postcode AS Postcode,
               provider AS Provider, payment_ref AS PaymentRef,
               CONVERT_TZ(created_at, @@session.time_zone, '+00:00') AS CreatedAt
        FROM orders
        """;

    // "where" is always a constant from this code base, never user input
    public static async Task<List<Order>> FindAsync(MySqlConnection connection, string where, object? args = null)
    {
        var orders = (await connection.QueryAsync<Order>($"{Select} {where}", args)).ToList();
        if (orders.Count == 0) return orders;

        var items = (await connection.QueryAsync<OrderItem>(
            """
            SELECT order_id AS OrderId, product_id AS ProductId, title AS Title,
                   unit_price AS UnitPrice, quantity AS Quantity
            FROM order_items WHERE order_id IN @ids
            """, new { ids = orders.Select(o => o.Id).ToArray() })).ToLookup(i => i.OrderId);

        foreach (var order in orders) order.Items = items[order.Id].ToList();
        return orders;
    }

    // Safe to call twice: only the first call changes the order and the stock
    public static async Task MarkPaidAsync(MySqlConnection connection, int orderId)
    {
        await using var transaction = await connection.BeginTransactionAsync();
        var changed = await connection.ExecuteAsync(
            "UPDATE orders SET status = 'paid' WHERE id = @orderId AND status = 'pending'", new { orderId }, transaction);
        if (changed == 1)
        {
            await connection.ExecuteAsync(
                """
                UPDATE products p
                JOIN order_items i ON i.product_id = p.id
                SET p.stock = GREATEST(p.stock - i.quantity, 0)
                WHERE i.order_id = @orderId
                """, new { orderId }, transaction);
        }
        await transaction.CommitAsync();
    }
}
