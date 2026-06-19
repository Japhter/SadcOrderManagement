using System.ComponentModel.DataAnnotations;

namespace SadcOrderManagement.Api.Models.Orders;

public class CreateOrderRequest
{
    [Required]
    public Guid CustomerId { get; set; }

    [Required, StringLength(3, MinimumLength = 3)]
    public string CurrencyCode { get; set; } = string.Empty;

    [Required, MinLength(1)]
    public List<CreateOrderLineItemRequest> LineItems { get; set; } = new();
}

public class CreateOrderLineItemRequest
{
    [Required, MaxLength(100)]
    public string ProductSku { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be > 0")]
    public int Quantity { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "UnitPrice must be >= 0")]
    public decimal UnitPrice { get; set; }
}
