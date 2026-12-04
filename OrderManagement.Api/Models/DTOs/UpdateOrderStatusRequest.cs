using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using OrderManagement.Api.Models.Enums;

namespace OrderManagement.Api.Models.DTOs
{
    public class UpdateOrderStatusRequest
    {
        [Required]
        [EnumDataType(typeof(OrderStatus))]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public OrderStatus? Status { get; set; }
    }
}
