using SadcOrderManagement.Domain.Entities;

namespace SadcOrderManagement.Api.Models.Orders;

public class OrderResponse
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public List<OrderLineItemResponse> LineItems { get; set; } = new();
}

public class OrderLineItemResponse
{
    public Guid Id { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
}
