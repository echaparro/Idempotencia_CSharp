namespace Idempotencia.Models;

public class OrderResponse
{
    public Guid OrderId { get; set; }
    public string Status { get; set; } = "Processed";
    public string Product { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }
}
