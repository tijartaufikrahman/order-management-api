using Microsoft.EntityFrameworkCore;
using OrderManagement.Api.Models.Entities;

namespace OrderManagement.Api.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Product> Products { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<IdempotencyRecord> IdempotencyRecords { get; set; }
    }
}
