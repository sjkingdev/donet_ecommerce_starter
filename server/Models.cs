namespace Hovian;

public class Product
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string ImageUrl { get; set; } = "";
    public bool IsActive { get; set; }

    public const string Select = """
        SELECT id AS Id, title AS Title, description AS Description, category AS Category,
               price AS Price, stock AS Stock, image_url AS ImageUrl, is_active AS IsActive
        FROM products
        """;
}

public class Order
{
    public int Id { get; set; }
    public string Status { get; set; } = "";
    public decimal Shipping { get; set; }
    public decimal Total { get; set; }
    public string Name { get; set; } = "";
    public string Address1 { get; set; } = "";
    public string Address2 { get; set; } = "";
    public string City { get; set; } = "";
    public string Postcode { get; set; } = "";
    public string Provider { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore] public string? PaymentRef { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OrderItem> Items { get; set; } = [];
}

public class OrderItem
{
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public string Title { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}
