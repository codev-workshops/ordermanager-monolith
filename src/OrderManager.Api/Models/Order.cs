using System.ComponentModel.DataAnnotations.Schema;

namespace OrderManager.Api.Models;

public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    [NotMapped]
    public Customer? Customer { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Pending";
    public decimal TotalAmount { get; set; }
    public string ShippingAddress { get; set; } = string.Empty;
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}
