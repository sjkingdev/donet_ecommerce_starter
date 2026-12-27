using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Hovian;

// Talks to the Stripe and PayPal REST APIs. Secret keys never leave the server.
public class Payments(IHttpClientFactory clients, IConfiguration config, IWebHostEnvironment env)
{
    public record Started(string Reference, string Url);

    private bool Has(string key) => !string.IsNullOrWhiteSpace(config[key]);

    public bool Stripe => Has("Stripe:SecretKey");
    public bool PayPal => Has("PayPal:ClientId") && Has("PayPal:ClientSecret");
    public bool Demo => env.IsDevelopment() && config.GetValue<bool>("Payments:AllowDemo");

    public bool IsAvailable(string? provider) => provider switch
    {
        "stripe" => Stripe,
        "paypal" => PayPal,
        "demo" => Demo,
        _ => false,
    };

    private string ClientUrl => config["ClientUrl"]!.TrimEnd('/');
    private string ReturnUrl(int orderId) => $"{ClientUrl}/checkout/return?order={orderId}";
    private static long Pence(decimal amount) => (long)Math.Round(amount * 100);
    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    public async Task<Started> StartAsync(Order order) => order.Provider switch
    {
        "stripe" => await StartStripeAsync(order),
        "paypal" => await StartPayPalAsync(order),
        _ => new Started("demo", ReturnUrl(order.Id)),
    };

    // Asks the provider whether the money has really been taken
    public async Task<bool> VerifyAsync(Order order)
    {
        if (order.PaymentRef is null || !IsAvailable(order.Provider)) return false;
        return order.Provider switch
        {
            "stripe" => await VerifyStripeAsync(order),
            "paypal" => await CapturePayPalAsync(order),
            _ => true,
        };
    }

    // ---------- Stripe Checkout ----------

    private async Task<JsonElement> StripeAsync(HttpMethod method, string path, Dictionary<string, string>? form = null)
    {
        var request = new HttpRequestMessage(method, $"https://api.stripe.com/v1/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Stripe:SecretKey"]);
        if (form is not null) request.Content = new FormUrlEncodedContent(form);
        return await SendAsync(request);
    }

    private async Task<Started> StartStripeAsync(Order order)
    {
        var form = new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["success_url"] = ReturnUrl(order.Id),
            ["cancel_url"] = $"{ClientUrl}/basket",
            ["client_reference_id"] = order.Id.ToString(),
        };

        var lines = order.Items.Select(i => (i.Title, i.UnitPrice, i.Quantity)).ToList();
        if (order.Shipping > 0) lines.Add(("Delivery", order.Shipping, 1));

        for (var n = 0; n < lines.Count; n++)
        {
            form[$"line_items[{n}][price_data][currency]"] = "gbp";
            form[$"line_items[{n}][price_data][product_data][name]"] = lines[n].Title;
            form[$"line_items[{n}][price_data][unit_amount]"] = Pence(lines[n].UnitPrice).ToString();
            form[$"line_items[{n}][quantity]"] = lines[n].Quantity.ToString();
        }

        var session = await StripeAsync(HttpMethod.Post, "checkout/sessions", form);
        return new Started(session.GetProperty("id").GetString()!, session.GetProperty("url").GetString()!);
    }

    private async Task<bool> VerifyStripeAsync(Order order)
    {
        var session = await StripeAsync(HttpMethod.Get, $"checkout/sessions/{Uri.EscapeDataString(order.PaymentRef!)}");
        return session.GetProperty("payment_status").GetString() == "paid"
            && session.GetProperty("amount_total").GetInt64() == Pence(order.Total);
    }

    // Checks the Stripe-Signature header on a webhook
    public bool IsFromStripe(string payload, string header)
    {
        var secret = config["Stripe:WebhookSecret"];
        if (string.IsNullOrEmpty(secret)) return false;

        var parts = header.Split(',').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToList();
        var time = parts.FirstOrDefault(p => p[0] == "t")?[1];
        if (!long.TryParse(time, out var seconds)) return false;
        if (Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - seconds) > 300) return false;

        var expected = Encoding.ASCII.GetBytes(Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{payload}"))).ToLowerInvariant());

        return parts.Where(p => p[0] == "v1")
            .Any(p => CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(p[1])));
    }

    // ---------- PayPal Orders v2 ----------

    private string PayPalBase => config["PayPal:BaseUrl"]!.TrimEnd('/');

    private async Task<string> PayPalTokenAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{PayPalBase}/v1/oauth2/token");
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{config["PayPal:ClientId"]}:{config["PayPal:ClientSecret"]}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" });
        return (await SendAsync(request)).GetProperty("access_token").GetString()!;
    }

    private async Task<JsonElement> PayPalAsync(HttpMethod method, string path, object? body = null, string? requestId = null)
    {
        var request = new HttpRequestMessage(method, $"{PayPalBase}{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await PayPalTokenAsync());
        if (requestId is not null) request.Headers.Add("PayPal-Request-Id", requestId);
        if (method == HttpMethod.Post)
            request.Content = new StringContent(body is null ? "{}" : JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return await SendAsync(request);
    }

    private async Task<Started> StartPayPalAsync(Order order)
    {
        var result = await PayPalAsync(HttpMethod.Post, "/v2/checkout/orders", new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    custom_id = order.Id.ToString(),
                    amount = new { currency_code = "GBP", value = Money(order.Total) },
                },
            },
            payment_source = new
            {
                paypal = new
                {
                    experience_context = new
                    {
                        brand_name = "Hovian",
                        user_action = "PAY_NOW",
                        shipping_preference = "NO_SHIPPING",
                        return_url = ReturnUrl(order.Id),
                        cancel_url = $"{ClientUrl}/basket",
                    },
                },
            },
        });

        var link = result.GetProperty("links").EnumerateArray()
            .First(l => l.GetProperty("rel").GetString() is "payer-action" or "approve");
        return new Started(result.GetProperty("id").GetString()!, link.GetProperty("href").GetString()!);
    }

    private async Task<bool> CapturePayPalAsync(Order order)
    {
        var path = $"/v2/checkout/orders/{Uri.EscapeDataString(order.PaymentRef!)}";
        JsonElement result;
        try
        {
            result = await PayPalAsync(HttpMethod.Post, $"{path}/capture", requestId: $"capture-{order.PaymentRef}");
        }
        catch (HttpRequestException)
        {
            // Already captured, or not yet approved: ask for the current state
            result = await PayPalAsync(HttpMethod.Get, path);
        }

        if (result.GetProperty("status").GetString() != "COMPLETED") return false;
        var capture = result.GetProperty("purchase_units")[0].GetProperty("payments").GetProperty("captures")[0];
        return capture.GetProperty("status").GetString() == "COMPLETED"
            && capture.GetProperty("amount").GetProperty("value").GetString() == Money(order.Total);
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request)
    {
        var response = await clients.CreateClient().SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"{request.RequestUri?.Host} returned {(int)response.StatusCode}: {detail}");
        }
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
