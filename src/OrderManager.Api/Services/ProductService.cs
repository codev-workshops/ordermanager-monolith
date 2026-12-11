using Microsoft.EntityFrameworkCore;
using OrderManager.Api.Data;
using OrderManager.Api.Models;

namespace OrderManager.Api.Services;

public class ProductService
{
    private readonly AppDbContext _context;
    private readonly IInventoryClient _inventoryClient;

    public ProductService(AppDbContext context, IInventoryClient inventoryClient)
    {
        _context = context;
        _inventoryClient = inventoryClient;
    }

    public async Task<List<Product>> GetAllProductsAsync()
    {
        var products = await _context.Products.ToListAsync();
        await EnrichWithInventoryAsync(products);
        return products;
    }

    public async Task<Product?> GetProductByIdAsync(int id)
    {
        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
        if (product is not null)
        {
            try
            {
                product.Inventory = await _inventoryClient.GetInventoryByProductIdAsync(product.Id);
            }
            catch (HttpRequestException)
            {
                // Return product without inventory if inventory-service is unavailable.
            }
        }
        return product;
    }

    public async Task<Product> CreateProductAsync(Product product)
    {
        _context.Products.Add(product);
        await _context.SaveChangesAsync();
        return product;
    }

    public async Task<List<Product>> GetProductsByCategoryAsync(string category)
    {
        var products = await _context.Products.Where(p => p.Category == category).ToListAsync();
        await EnrichWithInventoryAsync(products);
        return products;
    }

    private async Task EnrichWithInventoryAsync(List<Product> products)
    {
        if (products.Count == 0) return;
        try
        {
            var inventoryItems = await _inventoryClient.GetAllInventoryAsync();
            var byProductId = inventoryItems.ToDictionary(i => i.ProductId);
            foreach (var product in products)
            {
                if (byProductId.TryGetValue(product.Id, out var inv))
                    product.Inventory = inv;
            }
        }
        catch (HttpRequestException)
        {
            // Return products without inventory if inventory-service is unavailable.
        }
    }
}
