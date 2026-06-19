namespace SadcOrderManagement.Domain.Entities;

public class OrderLineItem
{
    /// <summary>
    /// 
    /// </summary>
    public Guid Id { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public Guid OrderId { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public string ProductSku { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public int Quantity { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public decimal UnitPrice { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public Order Order { get; set; } = null!;
}
