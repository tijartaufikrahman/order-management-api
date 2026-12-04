using OrderManagement.Api.Models.DTOs;

namespace OrderManagement.Api.Interfaces
{
    public interface IOrderRepository
    {
        Task<ApiResponse<object>> CreateOrderAsync(CreateOrderRequest request, string? idempotencyKey = null);
        Task<ApiResponse<OrderResponse>> GetOrderByIdAsync(Guid id);
        Task<ApiResponse<PagedResponse<OrderResponse>>> GetOrdersAsync(OrderQueryParameters query);
        Task<ApiResponse<object>> UpdateOrderStatusAsync(Guid id, UpdateOrderStatusRequest request);
    }
}
