using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SadcOrderManagement.Domain.Entities;
using SadcOrderManagement.Infrastructure.FX;
using SadcOrderManagement.Infrastructure.Persistence;

namespace SadcOrderManagement.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Produces("application/json")]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IFxProvider _fx;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(AppDbContext db, IFxProvider fx, ILogger<ReportsController> logger)
    {
        _db = db;
        _fx = fx;
        _logger = logger;
    }

    [HttpGet("orders/zar")]
    [ProducesResponseType(typeof(IEnumerable<OrderZarReportItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrdersInZar(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        page = Math.Max(page, 1);

        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Status != OrderStatus.Cancelled)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var results = new List<OrderZarReportItem>();
        foreach (var order in orders)
        {
            var rate = await _fx.GetRateToZarAsync(order.CurrencyCode, ct);
            var zarAmount = Math.Round(order.TotalAmount * rate, 2, MidpointRounding.AwayFromZero);

            results.Add(new OrderZarReportItem
            {
                OrderId = order.Id,
                CustomerId = order.CustomerId,
                OriginalCurrency = order.CurrencyCode,
                OriginalAmount = order.TotalAmount,
                ZarAmount = zarAmount,
                ExchangeRate = rate,
                CreatedAt = order.CreatedAt,
            });
        }

        return Ok(results);
    }

    [HttpGet("customers/top-spenders")]
    [ProducesResponseType(typeof(IEnumerable<TopSpenderItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTopSpenders(
        [FromQuery] int top = 10,
        CancellationToken ct = default)
    {
        top = Math.Min(top, 100);
        var since = DateTime.UtcNow.AddDays(-90);

        var rawData = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => new { o.CustomerId, o.Customer.Name, o.Customer.Email, o.CurrencyCode })
            .Select(g => new
            {
                g.Key.CustomerId,
                g.Key.Name,
                g.Key.Email,
                g.Key.CurrencyCode,
                Total = g.Sum(o => o.TotalAmount),
            })
            .ToListAsync(ct);

        var zarTotals = new Dictionary<Guid, decimal>();
        foreach (var row in rawData)
        {
            var rate = await _fx.GetRateToZarAsync(row.CurrencyCode, ct);
            var zarAmount = Math.Round(row.Total * rate, 2, MidpointRounding.AwayFromZero);
            zarTotals.TryAdd(row.CustomerId, 0);
            zarTotals[row.CustomerId] += zarAmount;
        }

        var result = zarTotals
            .Join(rawData.DistinctBy(r => r.CustomerId),
                  t => t.Key,
                  r => r.CustomerId,
                  (t, r) => new TopSpenderItem
                  {
                      CustomerId = r.CustomerId,
                      CustomerName = r.Name,
                      Email = r.Email,
                      TotalZar = t.Value,
                  })
            .OrderByDescending(x => x.TotalZar)
            .Take(top);

        return Ok(result);
    }
}

public class OrderZarReportItem
{
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public string OriginalCurrency { get; set; } = string.Empty;
    public decimal OriginalAmount { get; set; }
    public decimal ZarAmount { get; set; }
    public decimal ExchangeRate { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class TopSpenderItem
{
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public decimal TotalZar { get; set; }
}
