using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SadcOrderManagement.Api.Models.Customers;
using SadcOrderManagement.Api.Models.Orders;
using SadcOrderManagement.Domain.Entities;
using SadcOrderManagement.Infrastructure.Messaging;
using SadcOrderManagement.Infrastructure.Persistence;
using Xunit;

namespace SadcOrderManagement.Tests.Api;

public class OrdersControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public OrdersControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClient()
    {
        var mockPublisher = new Mock<IMessagePublisher>();
        mockPublisher
            .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var dbName = "TestDb_Orders_" + Guid.NewGuid();

        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Remove all EF Core DbContext-related registrations
                var toRemove = services
                    .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                             || d.ServiceType == typeof(AppDbContext))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase(dbName));

                // Replace RabbitMQ publisher with no-op mock
                var publisherDescriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(IMessagePublisher));
                if (publisherDescriptor != null) services.Remove(publisherDescriptor);
                services.AddSingleton(mockPublisher.Object);
            });
        }).CreateClient();
    }

    private async Task<Guid> CreateCustomerAsync(HttpClient client, string countryCode = "ZA")
    {
        var request = new CreateCustomerRequest
        {
            Name = "Test Customer",
            Email = $"test-{Guid.NewGuid()}@example.com",
            CountryCode = countryCode,
        };
        var response = await client.PostAsJsonAsync("/api/customers", request);
        response.EnsureSuccessStatusCode();
        var customer = await response.Content.ReadFromJsonAsync<JsonElement>();
        return customer.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task POST_Orders_ValidRequest_Returns201()
    {
        var client = CreateClient();
        var customerId = await CreateCustomerAsync(client, "ZA");

        var request = new CreateOrderRequest
        {
            CustomerId = customerId,
            CurrencyCode = "ZAR",
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "SKU-001", Quantity = 2, UnitPrice = 100.00m },
                new() { ProductSku = "SKU-002", Quantity = 1, UnitPrice = 50.00m },
            }
        };

        var response = await client.PostAsJsonAsync("/api/orders", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await response.Content.ReadFromJsonAsync<OrderResponse>();
        order!.TotalAmount.Should().Be(250.00m); // (2×100) + (1×50)
        order.Status.Should().Be("Pending");
        order.LineItems.Should().HaveCount(2);
    }

    [Fact]
    public async Task POST_Orders_InvalidCurrencyForCountry_Returns400()
    {
        var client = CreateClient();
        var customerId = await CreateCustomerAsync(client, "ZA"); // ZA only accepts ZAR

        var request = new CreateOrderRequest
        {
            CustomerId = customerId,
            CurrencyCode = "USD", // invalid for ZA
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "SKU-001", Quantity = 1, UnitPrice = 10m }
            }
        };

        var response = await client.PostAsJsonAsync("/api/orders", request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task POST_Orders_UnknownCustomer_Returns404()
    {
        var client = CreateClient();
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            CurrencyCode = "ZAR",
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "SKU-001", Quantity = 1, UnitPrice = 10m }
            }
        };

        var response = await client.PostAsJsonAsync("/api/orders", request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PUT_OrderStatus_ValidTransition_Returns200()
    {
        var client = CreateClient();
        var customerId = await CreateCustomerAsync(client);

        // Create order
        var createResponse = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerId = customerId,
            CurrencyCode = "ZAR",
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "SKU-X", Quantity = 1, UnitPrice = 99m }
            }
        });
        var order = await createResponse.Content.ReadFromJsonAsync<OrderResponse>();

        // Transition Pending -> Paid
        var statusResponse = await client.PutAsJsonAsync(
            $"/api/orders/{order!.Id}/status",
            new UpdateOrderStatusRequest { Status = OrderStatus.Paid });

        statusResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await statusResponse.Content.ReadFromJsonAsync<OrderResponse>();
        updated!.Status.Should().Be("Paid");
    }

    [Fact]
    public async Task PUT_OrderStatus_InvalidTransition_Returns400()
    {
        var client = CreateClient();
        var customerId = await CreateCustomerAsync(client);

        var createResponse = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerId = customerId,
            CurrencyCode = "ZAR",
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "SKU-Y", Quantity = 1, UnitPrice = 10m }
            }
        });
        var order = await createResponse.Content.ReadFromJsonAsync<OrderResponse>();

        // Pending -> Fulfilled is invalid
        var response = await client.PutAsJsonAsync(
            $"/api/orders/{order!.Id}/status",
            new UpdateOrderStatusRequest { Status = OrderStatus.Fulfilled });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task POST_Orders_ZeroQuantity_Returns400()
    {
        var client = CreateClient();
        var customerId = await CreateCustomerAsync(client);

        var request = new CreateOrderRequest
        {
            CustomerId = customerId,
            CurrencyCode = "ZAR",
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "SKU-BAD", Quantity = 0, UnitPrice = 10m } // invalid
            }
        };

        var response = await client.PostAsJsonAsync("/api/orders", request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task POST_Orders_TotalAmount_IsCalculatedServerSide()
    {
        var client = CreateClient();
        var customerId = await CreateCustomerAsync(client);

        var response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerId = customerId,
            CurrencyCode = "ZAR",
            LineItems = new List<CreateOrderLineItemRequest>
            {
                new() { ProductSku = "A", Quantity = 3, UnitPrice = 50m },
                new() { ProductSku = "B", Quantity = 2, UnitPrice = 25m },
            }
        });

        var order = await response.Content.ReadFromJsonAsync<OrderResponse>();
        order!.TotalAmount.Should().Be(200m); // (3×50) + (2×25) = 200
    }
}
