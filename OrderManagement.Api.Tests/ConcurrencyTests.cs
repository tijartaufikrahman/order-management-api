using System.Net;
using System.Net.Http.Json;
using OrderManagement.Api.Models.DTOs;

namespace OrderManagement.Api.Tests
{
    public class ConcurrencyTests
    {
        [Fact]
        public async Task TestConcurrency_LimitedStock()
        {
            using var client1 = new HttpClient { BaseAddress = new Uri("http://localhost:5016") };
            using var client2 = new HttpClient { BaseAddress = new Uri("http://localhost:5016") };
            client1.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            client2.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            var body = new CreateOrderRequest { CustomerId = "CUST-1", ShippingAddress = "Jakarta", Items = [new() { ProductId = Guid.Parse("4F066F38-BC69-4F9C-3975-08DF51F610B0"), Quantity = 10 }] };

            var res = await Task.WhenAll(client1.PostAsJsonAsync("/api/orders", body), client2.PostAsJsonAsync("/api/orders", body));
            Assert.Equal(1, res.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, res.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        }
    }
}
