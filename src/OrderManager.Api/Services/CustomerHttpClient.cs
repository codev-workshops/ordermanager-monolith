using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OrderManager.Api.Models;

namespace OrderManager.Api.Services;

public class CustomerHttpClient : ICustomerClient
{
    private readonly HttpClient _httpClient;

    public CustomerHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<Customer>> GetAllCustomersAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        var path = string.IsNullOrWhiteSpace(search)
            ? "api/customers"
            : $"api/customers?search={Uri.EscapeDataString(search.Trim())}";

        var response = await _httpClient.GetAsync(path, cancellationToken);
        await EnsureSuccessOrThrowDomainExceptionAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<Customer>>(cancellationToken: cancellationToken)
            ?? new List<Customer>();
    }

    public async Task<Customer?> GetCustomerByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/customers/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        await EnsureSuccessOrThrowDomainExceptionAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<Customer>(cancellationToken: cancellationToken);
    }

    public async Task<Customer> CreateCustomerAsync(Customer customer, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            customer.Name,
            customer.Email,
            customer.Phone,
            customer.Address,
            customer.City,
            customer.State,
            customer.ZipCode
        };

        var response = await _httpClient.PostAsJsonAsync("api/customers", payload, cancellationToken);
        await EnsureSuccessOrThrowDomainExceptionAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<Customer>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("CustomerService returned an empty response.");
    }

    public async Task<Customer> UpdateCustomerAsync(int id, Customer customer, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            customer.Name,
            customer.Email,
            customer.Phone,
            customer.Address,
            customer.City,
            customer.State,
            customer.ZipCode
        };

        var response = await _httpClient.PutAsJsonAsync($"api/customers/{id}", payload, cancellationToken);
        await EnsureSuccessOrThrowDomainExceptionAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<Customer>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("CustomerService returned an empty response.");
    }

    public async Task<bool> DeleteCustomerAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/customers/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return false;

        await EnsureSuccessOrThrowDomainExceptionAsync(response, cancellationToken);
        return true;
    }

    private static async Task EnsureSuccessOrThrowDomainExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var message = await ReadErrorMessageAsync(response, cancellationToken);
        throw response.StatusCode switch
        {
            HttpStatusCode.NotFound => new KeyNotFoundException(message),
            HttpStatusCode.Conflict => new InvalidOperationException(message),
            HttpStatusCode.BadRequest => new ArgumentException(message),
            _ => new HttpRequestException($"CustomerService responded with {(int)response.StatusCode}: {message}", null, response.StatusCode)
        };
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(raw))
            return response.ReasonPhrase ?? response.StatusCode.ToString();

        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("error", out var errorProp) && errorProp.ValueKind == JsonValueKind.String)
                return errorProp.GetString() ?? raw;
            if (doc.RootElement.TryGetProperty("title", out var titleProp) && titleProp.ValueKind == JsonValueKind.String)
                return titleProp.GetString() ?? raw;
        }
        catch (JsonException)
        {
        }

        return raw;
    }
}
