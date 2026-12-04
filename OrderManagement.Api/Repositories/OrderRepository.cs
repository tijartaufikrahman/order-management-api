using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderManagement.Api.Data;
using OrderManagement.Api.Exceptions;
using OrderManagement.Api.Interfaces;
using OrderManagement.Api.Models.DTOs;
using OrderManagement.Api.Models.Entities;
using OrderManagement.Api.Models.Enums;

namespace OrderManagement.Api.Repositories
{
    public class OrderRepository : IOrderRepository
    {
        private readonly AppDbContext _context;

        public OrderRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ApiResponse<object>> CreateOrderAsync(CreateOrderRequest request, string? idempotencyKey = null)
        {
            var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
            string? requestHash = null;

            if (key is not null)
            {
                if (key.Length > 128)
                {
                    throw new BadRequestException("Idempotency-Key tidak valid.");
                }

                requestHash = HashRequest(request);

                var existingRecord = await _context.IdempotencyRecords
                    .FirstOrDefaultAsync(r => r.IdempotencyKey == key);

                if (existingRecord is not null)
                {
                    if (existingRecord.RequestHash != requestHash)
                    {
                        throw new ConflictException("Idempotency-Key konflik.");
                    }

                    return new ApiResponse<object>
                    {
                        StatusCode = StatusCodes.Status200OK,
                        Message = "Order berhasil dibuat"
                    };
                }
            }

            var now = DateTime.UtcNow;
            var orderItems = new List<OrderItem>();
            decimal totalAmount = 0;

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                foreach (var item in request.Items)
                {
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId);
                    if (product is null)
                    {
                        throw new NotFoundException("Product tidak ditemukan.");
                    }

                    if (product.StockQuantity < item.Quantity)
                    {
                        throw new ConflictException($"Stok '{product.Name}' tidak mencukupi.");
                    }

                    product.StockQuantity -= item.Quantity;
                    product.UpdatedAt = now;

                    orderItems.Add(new OrderItem
                    {
                        ProductId = product.Id,
                        UnitPrice = product.Price,
                        Quantity = item.Quantity,
                        CreatedAt = now,
                        UpdatedAt = now,
                        Product = product
                    });

                    totalAmount += product.Price * item.Quantity;
                }

                var order = new Order
                {
                    CustomerId = request.CustomerId.Trim(),
                    Status = OrderStatus.Pending,
                    ShippingAddress = request.ShippingAddress.Trim(),
                    TotalAmount = totalAmount,
                    CreatedAt = now,
                    UpdatedAt = now,
                    Items = orderItems
                };

                _context.Orders.Add(order);

                if (key is not null)
                {
                    _context.IdempotencyRecords.Add(new IdempotencyRecord
                    {
                        IdempotencyKey = key,
                        RequestHash = requestHash!,
                        Order = order,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (Exception ex) when (IsConcurrencyError(ex))
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();

                if (key is not null)
                {
                    var winner = await _context.IdempotencyRecords
                        .FirstOrDefaultAsync(r => r.IdempotencyKey == key);

                    if (winner is not null)
                    {
                        if (winner.RequestHash != requestHash)
                        {
                            throw new ConflictException("Idempotency-Key konflik.");
                        }

                        return new ApiResponse<object>
                        {
                            StatusCode = StatusCodes.Status200OK,
                            Message = "Order berhasil dibuat"
                        };
                    }
                }

                throw new ConflictException("Stok produk tidak mencukupi atau sedang diproses permintaan lain.");
            }

            return new ApiResponse<object>
            {
                StatusCode = StatusCodes.Status200OK,
                Message = "Order berhasil dibuat"
            };
        }

        private static string HashRequest(CreateOrderRequest request)
        {
            var payload = JsonSerializer.Serialize(new
            {
                CustomerId = request.CustomerId.Trim(),
                ShippingAddress = request.ShippingAddress.Trim(),
                Items = request.Items.Select(i => new { i.ProductId, i.Quantity }).ToList()
            });

            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(bytes);
        }

        public async Task<ApiResponse<OrderResponse>> GetOrderByIdAsync(Guid id)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order is null)
            {
                throw new NotFoundException("Order tidak ditemukan.");
            }

            var items = await (
                from oi in _context.OrderItems
                join p in _context.Products on oi.ProductId equals p.Id
                where oi.OrderId == id
                select new OrderItemResponse
                {
                    Id = oi.Id,
                    ProductId = oi.ProductId,
                    ProductName = p.Name,
                    UnitPrice = oi.UnitPrice,
                    Quantity = oi.Quantity,
                    Subtotal = oi.UnitPrice * oi.Quantity
                }
            ).ToListAsync();

            return new ApiResponse<OrderResponse>
            {
                StatusCode = StatusCodes.Status200OK,
                Message = "Detail order berhasil diambil",
                Data = new OrderResponse
                {
                    Id = order.Id,
                    CustomerId = order.CustomerId,
                    Status = order.Status.ToString(),
                    ShippingAddress = order.ShippingAddress,
                    TotalAmount = order.TotalAmount,
                    CreatedAt = order.CreatedAt,
                    UpdatedAt = order.UpdatedAt,
                    Items = items
                }
            };
        }

        public async Task<ApiResponse<PagedResponse<OrderResponse>>> GetOrdersAsync(OrderQueryParameters query)
        {
            if (query.FromDate.HasValue && query.ToDate.HasValue && query.FromDate > query.ToDate)
            {
                throw new BadRequestException("FromDate tidak boleh lebih besar dari ToDate.");
            }

            var customerId = string.IsNullOrWhiteSpace(query.CustomerId) ? null : query.CustomerId.Trim();

            var ordersQuery = _context.Orders.Where(o =>
                (!query.Status.HasValue || o.Status == query.Status.Value) &&
                (customerId == null || o.CustomerId == customerId) &&
                (!query.FromDate.HasValue || o.CreatedAt >= query.FromDate.Value) &&
                (!query.ToDate.HasValue || o.CreatedAt <= query.ToDate.Value)
            );

            var totalCount = await ordersQuery.CountAsync();

            var orders = await ordersQuery
                .OrderByDescending(o => o.CreatedAt)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();

            var responseItems = new List<OrderResponse>();

            foreach (var order in orders)
            {
                var items = await (
                    from oi in _context.OrderItems
                    join p in _context.Products on oi.ProductId equals p.Id
                    where oi.OrderId == order.Id
                    select new OrderItemResponse
                    {
                        Id = oi.Id,
                        ProductId = oi.ProductId,
                        ProductName = p.Name,
                        UnitPrice = oi.UnitPrice,
                        Quantity = oi.Quantity,
                        Subtotal = oi.UnitPrice * oi.Quantity
                    }
                ).ToListAsync();

                responseItems.Add(new OrderResponse
                {
                    Id = order.Id,
                    CustomerId = order.CustomerId,
                    Status = order.Status.ToString(),
                    ShippingAddress = order.ShippingAddress,
                    TotalAmount = order.TotalAmount,
                    CreatedAt = order.CreatedAt,
                    UpdatedAt = order.UpdatedAt,
                    Items = items
                });
            }

            var totalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize);

            return new ApiResponse<PagedResponse<OrderResponse>>
            {
                StatusCode = StatusCodes.Status200OK,
                Message = "Daftar order berhasil diambil",
                Data = new PagedResponse<OrderResponse>
                {
                    Items = responseItems,
                    Page = query.Page,
                    PageSize = query.PageSize,
                    TotalCount = totalCount,
                    TotalPages = totalPages
                }
            };
        }

        public async Task<ApiResponse<object>> UpdateOrderStatusAsync(Guid id, UpdateOrderStatusRequest request)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
                if (order is null)
                {
                    throw new NotFoundException("Order tidak ditemukan.");
                }

                if (order.Status == OrderStatus.Delivered || order.Status == OrderStatus.Cancelled)
                {
                    throw new BusinessRuleException("Order tidak dapat diubah lagi.");
                }

                var newStatus = request.Status!.Value;

                var isValidTransition = (order.Status, newStatus) switch
                {
                    (OrderStatus.Pending, OrderStatus.Confirmed) => true,
                    (OrderStatus.Pending, OrderStatus.Cancelled) => true,
                    (OrderStatus.Confirmed, OrderStatus.Shipped) => true,
                    (OrderStatus.Confirmed, OrderStatus.Cancelled) => true,
                    (OrderStatus.Shipped, OrderStatus.Delivered) => true,
                    _ => false
                };

                if (!isValidTransition)
                {
                    throw new BusinessRuleException("Transisi status order tidak valid.");
                }

                var now = DateTime.UtcNow;

                if (newStatus == OrderStatus.Cancelled)
                {
                    var orderItems = await _context.OrderItems
                        .Where(oi => oi.OrderId == order.Id)
                        .ToListAsync();

                    foreach (var item in orderItems)
                    {
                        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId);
                        if (product is not null)
                        {
                            product.StockQuantity += item.Quantity;
                            product.UpdatedAt = now;
                        }
                    }
                }

                order.Status = newStatus;
                order.UpdatedAt = now;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ApiResponse<object>
                {
                    StatusCode = StatusCodes.Status200OK,
                    Message = $"Status order berhasil diubah menjadi {order.Status}"
                };
            }
            catch (Exception ex) when (IsConcurrencyError(ex))
            {
                await transaction.RollbackAsync();
                throw new ConflictException("Status order sedang diubah proses lain.");
            }
        }

        private static bool IsConcurrencyError(Exception ex)
        {
            var current = ex;
            while (current is not null)
            {
                if (current is SqlException sqlEx &&
                    (sqlEx.Number == 1205 || sqlEx.Number == 547 || sqlEx.Number == 2601 || sqlEx.Number == 2627))
                {
                    return true;
                }

                current = current.InnerException;
            }

            return false;
        }
    }
}
