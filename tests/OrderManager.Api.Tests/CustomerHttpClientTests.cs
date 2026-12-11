using System.Net;
using System.Text;
using System.Text.Json;
using OrderManager.Api.Models;
using OrderManager.Api.Services;
using Xunit;

namespace OrderManager.Api.Tests;

public class CustomerHttpClientTests
{
    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_handler(request));
    }

    private static CustomerHttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("http://customer-service.local/")
        };
        return new CustomerHttpClient(httpClient);
    }

    [Fact]
    public async Task GetAllCustomersAsync_ReturnsDeserializedList()
    {
        var expected = new[]
        {
            new Customer { Id = 1, Name = "Acme Corp", Email = "orders@acme.com" }
        };
        var client = CreateClient(req =>
        {
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal("/api/customers", req.RequestUri!.PathAndQuery);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(expected), Encoding.UTF8, "application/json")
            };
        });

        var result = await client.GetAllCustomersAsync();

        var customer = Assert.Single(result);
        Assert.Equal("Acme Corp", customer.Name);
    }

    [Fact]
    public async Task GetCustomerByIdAsync_ReturnsNull_On404()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await client.GetCustomerByIdAsync(42);

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateCustomerAsync_ThrowsInvalidOperationException_On409Conflict()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("{\"error\":\"Duplicate email\"}", Encoding.UTF8, "application/json")
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.CreateCustomerAsync(new Customer { Name = "Acme", Email = "orders@acme.com" }));

        Assert.Equal("Duplicate email", ex.Message);
    }

    [Fact]
    public async Task CreateCustomerAsync_ThrowsArgumentException_On400BadRequest()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("{\"error\":\"Customer name is required.\"}", Encoding.UTF8, "application/json")
        });

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            client.CreateCustomerAsync(new Customer { Name = "", Email = "orders@acme.com" }));

        Assert.Equal("Customer name is required.", ex.Message);
    }

    [Fact]
    public async Task UpdateCustomerAsync_ThrowsKeyNotFoundException_On404()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("{\"error\":\"Customer 99 not found.\"}", Encoding.UTF8, "application/json")
        });

        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            client.UpdateCustomerAsync(99, new Customer { Name = "Ghost", Email = "ghost@example.com" }));

        Assert.Equal("Customer 99 not found.", ex.Message);
    }

    [Fact]
    public async Task DeleteCustomerAsync_ReturnsTrueOn204_AndFalseOn404()
    {
        var clientOk = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var clientMissing = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.True(await clientOk.DeleteCustomerAsync(1));
        Assert.False(await clientMissing.DeleteCustomerAsync(999));
    }
}
