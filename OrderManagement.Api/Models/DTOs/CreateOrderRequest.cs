using System.ComponentModel.DataAnnotations;

namespace OrderManagement.Api.Models.DTOs
{
    public class CreateOrderRequest
    {
        [Required]
        [StringLength(100, MinimumLength = 1)]
        public string CustomerId { get; set; } = string.Empty;

        [Required]
        [StringLength(500, MinimumLength = 1)]
        public string ShippingAddress { get; set; } = string.Empty;

        [Required]
        [MinLength(1)]
        public List<OrderItemRequest> Items { get; set; } = new();
    }
}
