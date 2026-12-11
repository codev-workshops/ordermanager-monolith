using OrderManager.Api.Models;

namespace OrderManager.Api.Services;

public interface ICustomerClient
{
    Task<List<Customer>> GetAllCustomersAsync(string? search = null, CancellationToken cancellationToken = default);
    Task<Customer?> GetCustomerByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Customer> CreateCustomerAsync(Customer customer, CancellationToken cancellationToken = default);
    Task<Customer> UpdateCustomerAsync(int id, Customer customer, CancellationToken cancellationToken = default);
    Task<bool> DeleteCustomerAsync(int id, CancellationToken cancellationToken = default);
}
