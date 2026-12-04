using System.ComponentModel.DataAnnotations;
using OrderManagement.Api.Models.Enums;

namespace OrderManagement.Api.Models.DTOs
{
    public class OrderQueryParameters
    {
        public OrderStatus? Status { get; set; }
        public string? CustomerId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        [Range(1, int.MaxValue)]
        public int Page { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 10;
    }
}
