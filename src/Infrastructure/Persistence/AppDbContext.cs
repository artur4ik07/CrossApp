using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public sealed class OrderRow
{
    public string Id { get; set; } = "";
    public string CustomerId { get; set; } = "";
    public string Status { get; set; } = "Draft";
    public List<OrderLineRow> Lines { get; set; } = [];
}

public sealed class OrderLineRow
{
    public int Id { get; set; }
    public string OrderId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public OrderRow Order { get; set; } = null!;
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<OrderRow> Orders => Set<OrderRow>();
    public DbSet<OrderLineRow> OrderLines => Set<OrderLineRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var order = modelBuilder.Entity<OrderRow>();
        order.HasKey(o => o.Id);
        order.Property(o => o.Id).HasMaxLength(32);
        order.Property(o => o.CustomerId).IsRequired().HasMaxLength(50);
        order.Property(o => o.Status).IsRequired().HasMaxLength(20);
        order.HasIndex(o => o.CustomerId);

        order.HasMany(o => o.Lines)
            .WithOne(l => l.Order)
            .HasForeignKey(l => l.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderLineRow>(line =>
        {
            line.HasKey(x => x.Id);
            line.Property(x => x.OrderId).IsRequired().HasMaxLength(32);
            line.Property(x => x.ProductId).IsRequired().HasMaxLength(32);
            line.Property(x => x.ProductName).IsRequired().HasMaxLength(200);
            line.Property(x => x.Price).IsRequired();
            line.Property(x => x.Quantity).IsRequired();
        });
    }
}
