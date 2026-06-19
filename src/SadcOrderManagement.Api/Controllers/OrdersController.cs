using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SadcOrderManagement.Api.Models.Common;
using SadcOrderManagement.Api.Models.Orders;
using SadcOrderManagement.Domain.Common;
using SadcOrderManagement.Domain.Entities;
using SadcOrderManagement.Domain.Messaging;
using SadcOrderManagement.Infrastructure.Messaging;
using SadcOrderManagement.Infrastructure.Messaging.Options;
using SadcOrderManagement.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace SadcOrderManagement.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Produces("application/json")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IMessagePublisher _publisher;
    private readonly RabbitMqOptions _rabbitOptions;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(
        AppDbContext db,
        IMessagePublisher publisher,
        IOptions<RabbitMqOptions> rabbitOptions,
        ILogger<OrdersController> logger)
    {
        _db = db;
        _publisher = publisher;
        _rabbitOptions = rabbitOptions.Value;
        _logger = logger;
    }

    [HttpPost]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateOrder(
        [FromBody] CreateOrderRequest request,
        CancellationToken ct)
    {
        var customer = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, ct);

        if (customer is null)
            return NotFound(new { error = $"Customer {request.CustomerId} not found." });

        if (!SadcRegionalValidator.IsValidCurrencyForCountry(customer.CountryCode, request.CurrencyCode))
        {
            var accepted = string.Join(", ", SadcRegionalValidator.GetAcceptedCurrencies(customer.CountryCode));
            return BadRequest(new
            {
                error = $"Currency '{request.CurrencyCode}' is not valid for country '{customer.CountryCode}'. Accepted: {accepted}."
            });
        }

        var lineItems = request.LineItems.Select(li => new OrderLineItem
        {
            Id = Guid.NewGuid(),
            ProductSku = li.ProductSku,
            Quantity = li.Quantity,
            UnitPrice = li.UnitPrice,
        }).ToList();

        var total = lineItems.Sum(li => li.Quantity * li.UnitPrice);

        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = request.CustomerId,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            CurrencyCode = request.CurrencyCode.ToUpperInvariant(),
            TotalAmount = total,
            LineItems = lineItems,
        };

        var @event = new OrderCreatedEvent(order.Id, order.CustomerId, order.CurrencyCode, order.TotalAmount, order.CreatedAt);
        var outbox = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = nameof(OrderCreatedEvent),
            Payload = JsonSerializer.Serialize(@event),
            CreatedAt = DateTime.UtcNow,
        };

        _db.Orders.Add(order);
        _db.OutboxMessages.Add(outbox);
        await _db.SaveChangesAsync(ct);

        try
        {
            await _publisher.PublishAsync(_rabbitOptions.Exchange, _rabbitOptions.OrderCreatedRoutingKey, @event, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Direct publish failed for order {OrderId}; outbox will retry.", order.Id);
        }

        _logger.LogInformation("Order {OrderId} created for customer {CustomerId}", order.Id, order.CustomerId);
        return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, MapToResponse(order));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrder(Guid id, CancellationToken ct)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.LineItems)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        return order is null
            ? NotFound(new { error = $"Order {id} not found." })
            : Ok(MapToResponse(order));
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<OrderResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListOrders(
        [FromQuery] Guid? customerId,
        [FromQuery] OrderStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string sort = "createdAt_desc",
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        page = Math.Max(page, 1);

        var query = _db.Orders.AsNoTracking().Include(o => o.LineItems).AsQueryable();

        if (customerId.HasValue)
            query = query.Where(o => o.CustomerId == customerId.Value);

        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);

        query = sort switch
        {
            "createdAt_asc"    => query.OrderBy(o => o.CreatedAt),
            "totalAmount_desc" => query.OrderByDescending(o => o.TotalAmount),
            "totalAmount_asc"  => query.OrderBy(o => o.TotalAmount),
            _                  => query.OrderByDescending(o => o.CreatedAt),
        };

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Ok(new PagedResult<OrderResponse>
        {
            Items = items.Select(MapToResponse),
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
        });
    }

    [HttpPut("{id:guid}/status")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateOrderStatus(
        Guid id,
        [FromBody] UpdateOrderStatusRequest request,
        CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.LineItems)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
            return NotFound(new { error = $"Order {id} not found." });

        if (!OrderStateMachine.CanTransition(order.Status, request.Status))
        {
            return BadRequest(new
            {
                error = $"Cannot transition from '{order.Status}' to '{request.Status}'.",
                allowedTransitions = OrderStateMachine.AllowedTransitions(order.Status)
            });
        }

        order.Status = request.Status;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "The order was modified by another request. Please retry with the latest RowVersion." });
        }

        _logger.LogInformation("Order {OrderId} transitioned to {Status}", order.Id, order.Status);
        return Ok(MapToResponse(order));
    }

    private static OrderResponse MapToResponse(Order o) => new()
    {
        Id = o.Id,
        CustomerId = o.CustomerId,
        Status = o.Status.ToString(),
        CreatedAt = o.CreatedAt,
        CurrencyCode = o.CurrencyCode,
        TotalAmount = o.TotalAmount,
        RowVersion = Convert.ToBase64String(o.RowVersion),
        LineItems = o.LineItems.Select(li => new OrderLineItemResponse
        {
            Id = li.Id,
            ProductSku = li.ProductSku,
            Quantity = li.Quantity,
            UnitPrice = li.UnitPrice,
        }).ToList(),
    };
}
