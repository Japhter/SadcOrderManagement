namespace SadcOrderManagement.Domain.Entities;

public class Order
{
    /// <summary>
    /// 
    /// </summary>
    public Guid Id { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public Guid CustomerId { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    /// <summary>
    /// 
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// 
    /// </summary>
    public string CurrencyCode { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public decimal TotalAmount { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    /// <summary>
    /// 
    /// </summary>

    public Customer Customer { get; set; } = null!;
    /// <summary>
    /// 
    /// </summary>
    public ICollection<OrderLineItem> LineItems { get; set; } = new List<OrderLineItem>();
}
