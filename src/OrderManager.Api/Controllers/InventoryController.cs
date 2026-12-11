using Microsoft.AspNetCore.Mvc;
using OrderManager.Api.Services;

namespace OrderManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly IInventoryClient _inventoryClient;

    public InventoryController(IInventoryClient inventoryClient)
    {
        _inventoryClient = inventoryClient;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(await _inventoryClient.GetAllInventoryAsync(ct));

    [HttpGet("product/{productId}")]
    public async Task<IActionResult> GetByProduct(int productId, CancellationToken ct)
    {
        var item = await _inventoryClient.GetInventoryByProductIdAsync(productId, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost("product/{productId}/restock")]
    public async Task<IActionResult> Restock(int productId, [FromBody] RestockRequest request, CancellationToken ct)
    {
        try
        {
            var item = await _inventoryClient.RestockAsync(productId, request.Quantity, ct);
            return Ok(item);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> GetLowStock(CancellationToken ct) =>
        Ok(await _inventoryClient.GetLowStockItemsAsync(ct));
}

public record RestockRequest(int Quantity);
