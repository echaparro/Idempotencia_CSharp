namespace Idempotencia.Models;

public class OrderRequest
{
    public string Product { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
}
