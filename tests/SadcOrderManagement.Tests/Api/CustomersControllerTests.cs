using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SadcOrderManagement.Api.Models.Customers;
using SadcOrderManagement.Infrastructure.Persistence;
using Xunit;

namespace SadcOrderManagement.Tests.Api;

public class CustomersControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public CustomersControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>Each test gets its own isolated in-memory DB.</summary>
    private HttpClient CreateClient(string? dbName = null)
    {
        var name = dbName ?? "TestDb_Cust_" + Guid.NewGuid();
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var toRemove = services
                    .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                             || d.ServiceType == typeof(AppDbContext)
                             || (d.ServiceType.IsGenericType &&
                                 d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>)))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);
                services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name));
            });
        }).CreateClient();
    }

    [Fact]
    public async Task POST_Customers_ValidRequest_Returns201()
    {
        var client = CreateClient();
        var request = new CreateCustomerRequest
        {
            Name = "Thabo Nkosi",
            Email = "thabo@example.co.za",
            CountryCode = "ZA",
        };

        var response = await client.PostAsJsonAsync("/api/customers", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        body!.Name.Should().Be("Thabo Nkosi");
        body.CountryCode.Should().Be("ZA");
        body.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task POST_Customers_InvalidCountryCode_Returns400()
    {
        var client = CreateClient();
        var request = new CreateCustomerRequest
        {
            Name = "John",
            Email = "john@test.com",
            CountryCode = "US", // not a SADC country
        };

        var response = await client.PostAsJsonAsync("/api/customers", request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task POST_Customers_DuplicateEmail_Returns409()
    {
        // Each test has its own isolated DB, so we create + duplicate within this test
        var client = CreateClient();
        var uniqueEmail = $"duplicate-{Guid.NewGuid()}@example.com";
        var request = new CreateCustomerRequest
        {
            Name = "Amara Diallo",
            Email = uniqueEmail,
            CountryCode = "ZA",
        };

        var first = await client.PostAsJsonAsync("/api/customers", request);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsJsonAsync("/api/customers", request);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GET_Customer_NotFound_Returns404()
    {
        var client = CreateClient();
        var response = await client.GetAsync($"/api/customers/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GET_Customers_List_ReturnsPaged()
    {
        var client = CreateClient();
        await client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest
        {
            Name = "Sipho Mthembu",
            Email = "sipho@example.com",
            CountryCode = "ZA",
        });

        var response = await client.GetAsync("/api/customers?page=1&pageSize=10");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("items");
        json.Should().Contain("totalCount");
    }
}
