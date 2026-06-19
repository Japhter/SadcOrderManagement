using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SadcOrderManagement.Api.Models.Common;
using SadcOrderManagement.Api.Models.Customers;
using SadcOrderManagement.Domain.Common;
using SadcOrderManagement.Domain.Entities;
using SadcOrderManagement.Infrastructure.Persistence;

namespace SadcOrderManagement.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Produces("application/json")]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<CustomersController> _logger;

    public CustomersController(AppDbContext db, ILogger<CustomersController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpPost]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCustomer(
        [FromBody] CreateCustomerRequest request,
        CancellationToken ct)
    {
        if (!SadcRegionalValidator.IsValidCountryCode(request.CountryCode))
            return BadRequest(new { error = $"'{request.CountryCode}' is not a recognised SADC country code." });

        var emailExists = await _db.Customers
            .AnyAsync(c => c.Email == request.Email, ct);

        if (emailExists)
            return Conflict(new { error = $"A customer with email '{request.Email}' already exists." });

        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Email = request.Email,
            CountryCode = request.CountryCode.ToUpperInvariant(),
            CreatedAt = DateTime.UtcNow,
        };

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created customer {CustomerId} ({Email})", customer.Id, customer.Email);

        return CreatedAtAction(nameof(GetCustomer), new { id = customer.Id }, MapToResponse(customer));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomer(Guid id, CancellationToken ct)
    {
        var customer = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return customer is null
            ? NotFound(new { error = $"Customer {id} not found." })
            : Ok(MapToResponse(customer));
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CustomerResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCustomers(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        page = Math.Max(page, 1);

        var query = _db.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.Name.ToLower().Contains(term) ||
                c.Email.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => MapToResponse(c))
            .ToListAsync(ct);

        return Ok(new PagedResult<CustomerResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
        });
    }

    private static CustomerResponse MapToResponse(Customer c) => new()
    {
        Id = c.Id,
        Name = c.Name,
        Email = c.Email,
        CountryCode = c.CountryCode,
        CreatedAt = c.CreatedAt,
    };
}
