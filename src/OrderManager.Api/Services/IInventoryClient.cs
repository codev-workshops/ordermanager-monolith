using OrderManager.Api.Models;

namespace OrderManager.Api.Services;

public interface IInventoryClient
{
    Task<List<InventoryItem>> GetAllInventoryAsync(CancellationToken ct = default);
    Task<InventoryItem?> GetInventoryByProductIdAsync(int productId, CancellationToken ct = default);
    Task<InventoryItem> RestockAsync(int productId, int quantity, CancellationToken ct = default);
    Task<InventoryItem> DeductStockAsync(int productId, int quantity, CancellationToken ct = default);
    Task<List<InventoryItem>> GetLowStockItemsAsync(CancellationToken ct = default);
}
