using Microsoft.EntityFrameworkCore;
using OrderManager.Api.Data;
using OrderManager.Api.Models;
using OrderManager.Api.Services;
using Xunit;

namespace OrderManager.Api.Tests;

public class OrderServiceTests
{
    private sealed class InMemoryCustomerClient : ICustomerClient
    {
        private readonly List<Customer> _customers = new()
        {
            new Customer
            {
                Id = 1,
                Name = "Acme Corp",
                Email = "orders@acme.com",
                Phone = "555-0100",
                Address = "123 Main St",
                City = "Springfield",
                State = "IL",
                ZipCode = "62701"
            }
        };

        public bool ThrowOnRead { get; set; }

        public Task<List<Customer>> GetAllCustomersAsync(string? search = null, CancellationToken cancellationToken = default)
        {
            if (ThrowOnRead) throw new HttpRequestException("CustomerService unavailable");
            return Task.FromResult(_customers.ToList());
        }

        public Task<Customer?> GetCustomerByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            if (ThrowOnRead) throw new HttpRequestException("CustomerService unavailable");
            return Task.FromResult(_customers.FirstOrDefault(c => c.Id == id));
        }

        public Task<Customer> CreateCustomerAsync(Customer customer, CancellationToken cancellationToken = default)
        {
            customer.Id = _customers.Count == 0 ? 1 : _customers.Max(c => c.Id) + 1;
            _customers.Add(customer);
            return Task.FromResult(customer);
        }

        public Task<Customer> UpdateCustomerAsync(int id, Customer customer, CancellationToken cancellationToken = default)
        {
            var existing = _customers.FirstOrDefault(c => c.Id == id)
                ?? throw new KeyNotFoundException($"Customer {id} not found");
            existing.Name = customer.Name;
            existing.Email = customer.Email;
            return Task.FromResult(existing);
        }

        public Task<bool> DeleteCustomerAsync(int id, CancellationToken cancellationToken = default)
        {
            var existing = _customers.FirstOrDefault(c => c.Id == id);
            if (existing is null) return Task.FromResult(false);
            _customers.Remove(existing);
            return Task.FromResult(true);
        }
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var context = new AppDbContext(options);
        SeedData.Initialize(context);
        return context;
    }

    [Fact]
    public async Task GetAllOrders_ReturnsEmptyList_WhenNoOrders()
    {
        using var context = CreateContext();
        var service = new OrderService(context, new InMemoryCustomerClient());
        var orders = await service.GetAllOrdersAsync();
        Assert.Empty(orders);
    }

    [Fact]
    public async Task CreateOrder_DeductsInventory_AndSetsShippingAddressFromCustomerService()
    {
        using var context = CreateContext();
        var service = new OrderService(context, new InMemoryCustomerClient());
        var product = await context.Products.FirstAsync();
        var inventoryBefore = await context.InventoryItems.FirstAsync(i => i.ProductId == product.Id);
        var qtyBefore = inventoryBefore.QuantityOnHand;

        var order = await service.CreateOrderAsync(1, new List<(int, int)> { (product.Id, 5) });

        var inventoryAfter = await context.InventoryItems.FirstAsync(i => i.ProductId == product.Id);
        Assert.Equal(qtyBefore - 5, inventoryAfter.QuantityOnHand);
        Assert.Equal("123 Main St, Springfield, IL 62701", order.ShippingAddress);
        Assert.Equal("Acme Corp", order.Customer?.Name);
    }

    [Fact]
    public async Task CreateOrder_ThrowsOnInsufficientStock()
    {
        using var context = CreateContext();
        var service = new OrderService(context, new InMemoryCustomerClient());
        var product = await context.Products.FirstAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateOrderAsync(1, new List<(int, int)> { (product.Id, 99999) }));
    }

    [Fact]
    public async Task CreateOrder_ThrowsWhenCustomerNotFound()
    {
        using var context = CreateContext();
        var service = new OrderService(context, new InMemoryCustomerClient());
        var product = await context.Products.FirstAsync();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateOrderAsync(999, new List<(int, int)> { (product.Id, 1) }));
    }

    [Fact]
    public async Task GetAllOrders_GracefullyDegrades_WhenCustomerServiceUnavailable()
    {
        using var context = CreateContext();
        var client = new InMemoryCustomerClient();
        var service = new OrderService(context, client);
        var product = await context.Products.FirstAsync();
        await service.CreateOrderAsync(1, new List<(int, int)> { (product.Id, 1) });
        context.ChangeTracker.Clear();

        client.ThrowOnRead = true;
        var orders = await service.GetAllOrdersAsync();

        var order = Assert.Single(orders);
        Assert.Null(order.Customer);
    }
}
