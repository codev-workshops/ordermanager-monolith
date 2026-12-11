using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OrderManager.Api.Models;

namespace OrderManager.Api.Services;

public class InventoryHttpClient : IInventoryClient
{
    private readonly HttpClient _httpClient;

    public InventoryHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<InventoryItem>> GetAllInventoryAsync(CancellationToken ct = default)
    {
        return await _httpClient.GetFromJsonAsync<List<InventoryItem>>("api/inventory", ct)
            ?? new List<InventoryItem>();
    }

    public async Task<InventoryItem?> GetInventoryByProductIdAsync(int productId, CancellationToken ct = default)
    {
        using var response = await _httpClient.GetAsync($"api/inventory/product/{productId}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<InventoryItem>(cancellationToken: ct);
    }

    public async Task<InventoryItem> RestockAsync(int productId, int quantity, CancellationToken ct = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            $"api/inventory/product/{productId}/restock",
            new { quantity },
            ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new KeyNotFoundException(await ReadErrorMessageAsync(response, $"No inventory record for product {productId}", ct));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            throw new ArgumentException(await ReadErrorMessageAsync(response, "Invalid restock quantity.", ct));

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<InventoryItem>(cancellationToken: ct))!;
    }

    public async Task<InventoryItem> DeductStockAsync(int productId, int quantity, CancellationToken ct = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            $"api/inventory/product/{productId}/deduct",
            new { quantity },
            ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new InvalidOperationException(await ReadErrorMessageAsync(response, $"No inventory record for product {productId}", ct));
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException(await ReadErrorMessageAsync(response, $"Insufficient stock for product {productId}", ct));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            throw new ArgumentException(await ReadErrorMessageAsync(response, "Invalid deduct quantity.", ct));

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<InventoryItem>(cancellationToken: ct))!;
    }

    public async Task<List<InventoryItem>> GetLowStockItemsAsync(CancellationToken ct = default)
    {
        return await _httpClient.GetFromJsonAsync<List<InventoryItem>>("api/inventory/low-stock", ct)
            ?? new List<InventoryItem>();
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, string fallback, CancellationToken ct)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var errorProp) && errorProp.ValueKind == JsonValueKind.String)
                    return errorProp.GetString() ?? fallback;
            }
        }
        catch
        {
            // Ignore malformed error body and use fallback.
        }

        return fallback;
    }
}
