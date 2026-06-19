namespace SadcOrderManagement.Domain.Entities;

public class Customer
{
    /// <summary>
    /// 
    /// </summary>
    public Guid Id { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public string Email { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public string CountryCode { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// 
    /// </summary>
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
