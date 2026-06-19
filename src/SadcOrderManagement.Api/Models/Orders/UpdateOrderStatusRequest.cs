using System.ComponentModel.DataAnnotations;
using SadcOrderManagement.Domain.Entities;

namespace SadcOrderManagement.Api.Models.Orders;

public class UpdateOrderStatusRequest
{
    [Required]
    public OrderStatus Status { get; set; }
}
