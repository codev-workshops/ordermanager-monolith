using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OrderManager.Api.Data;
using OrderManager.Api.Models;
using OrderManager.Api.Services;
using Xunit;

namespace OrderManager.Api.Tests;

public class OrderServiceTests
{
    private sealed class InMemoryInventoryClient : IInventoryClient
    {
        private readonly Dictionary<int, InventoryItem> _items;

        public InMemoryInventoryClient(IEnumerable<Product> products)
        {
            _items = products.Select((p, i) => new InventoryItem
            {
                Id = i + 1,
                ProductId = p.Id,
                ProductName = p.Name,
                ProductSku = p.Sku,
                QuantityOnHand = (i + 1) * 50,
                ReorderLevel = 10,
                WarehouseLocation = $"A-{i + 1:D2}"
            }).ToDictionary(i => i.ProductId);
        }

        public Task<List<InventoryItem>> GetAllInventoryAsync(CancellationToken ct = default) =>
            Task.FromResult(_items.Values.ToList());

        public Task<InventoryItem?> GetInventoryByProductIdAsync(int productId, CancellationToken ct = default) =>
            Task.FromResult(_items.TryGetValue(productId, out var item) ? item : null);

        public Task<InventoryItem> RestockAsync(int productId, int quantity, CancellationToken ct = default)
        {
            if (!_items.TryGetValue(productId, out var item))
                throw new KeyNotFoundException($"No inventory record for product {productId}");
            item.QuantityOnHand += quantity;
            return Task.FromResult(item);
        }

        public Task<InventoryItem> DeductStockAsync(int productId, int quantity, CancellationToken ct = default)
        {
            if (!_items.TryGetValue(productId, out var item))
                throw new InvalidOperationException($"No inventory record for product {productId}");
            if (item.QuantityOnHand < quantity)
                throw new InvalidOperationException($"Insufficient stock for {item.ProductName}. Available: {item.QuantityOnHand}");
            item.QuantityOnHand -= quantity;
            return Task.FromResult(item);
        }

        public Task<List<InventoryItem>> GetLowStockItemsAsync(CancellationToken ct = default) =>
            Task.FromResult(_items.Values.Where(i => i.QuantityOnHand <= i.ReorderLevel).ToList());
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_handler(request));
    }

    private (AppDbContext Context, InMemoryInventoryClient InventoryClient) CreateFixture()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var context = new AppDbContext(options);
        SeedData.Initialize(context);
        var inventoryClient = new InMemoryInventoryClient(context.Products.ToList());
        return (context, inventoryClient);
    }

    [Fact]
    public async Task GetAllOrders_ReturnsEmptyList_WhenNoOrders()
    {
        var (context, inventoryClient) = CreateFixture();
        using var _ = context;
        var service = new OrderService(context, inventoryClient);
        var orders = await service.GetAllOrdersAsync();
        Assert.Empty(orders);
    }

    [Fact]
    public async Task CreateOrder_DeductsInventory()
    {
        var (context, inventoryClient) = CreateFixture();
        using var _ = context;
        var service = new OrderService(context, inventoryClient);
        var product = await context.Products.FirstAsync();
        var customer = await context.Customers.FirstAsync();
        var inventoryBefore = await inventoryClient.GetInventoryByProductIdAsync(product.Id);
        var qtyBefore = inventoryBefore!.QuantityOnHand;

        await service.CreateOrderAsync(customer.Id, new List<(int, int)> { (product.Id, 5) });

        var inventoryAfter = await inventoryClient.GetInventoryByProductIdAsync(product.Id);
        Assert.Equal(qtyBefore - 5, inventoryAfter!.QuantityOnHand);
    }

    [Fact]
    public async Task CreateOrder_ThrowsOnInsufficientStock()
    {
        var (context, inventoryClient) = CreateFixture();
        using var _ = context;
        var service = new OrderService(context, inventoryClient);
        var product = await context.Products.FirstAsync();
        var customer = await context.Customers.FirstAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateOrderAsync(customer.Id, new List<(int, int)> { (product.Id, 99999) }));
    }

    [Fact]
    public async Task InventoryHttpClient_MapsConflictToInvalidOperationException()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = JsonContent.Create(new { error = "Insufficient stock for Widget A. Available: 2" })
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://inventory-service/") };
        var client = new InventoryHttpClient(httpClient);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => client.DeductStockAsync(1, 50));
        Assert.Contains("Insufficient stock", ex.Message);
    }

    [Fact]
    public async Task InventoryHttpClient_ReturnsNullOnNotFound()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://inventory-service/") };
        var client = new InventoryHttpClient(httpClient);

        var item = await client.GetInventoryByProductIdAsync(999);
        Assert.Null(item);
    }
}
