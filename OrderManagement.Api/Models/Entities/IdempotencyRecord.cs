using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace OrderManagement.Api.Models.Entities
{
    [Index(nameof(IdempotencyKey), IsUnique = true)]
    public class IdempotencyRecord
    {
        public Guid Id { get; set; }

        [MaxLength(128)]
        public string IdempotencyKey { get; set; } = string.Empty;

        [MaxLength(64)]
        public string RequestHash { get; set; } = string.Empty;
        public Guid? OrderId { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public Order? Order { get; set; }
    }
}
