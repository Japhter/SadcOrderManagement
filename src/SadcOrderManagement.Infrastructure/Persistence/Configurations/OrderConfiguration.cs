using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SadcOrderManagement.Domain.Entities;

namespace SadcOrderManagement.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedOnAdd();

        builder.Property(o => o.Status)
               .IsRequired()
               .HasConversion<string>()
               .HasMaxLength(20);

        builder.Property(o => o.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(o => o.TotalAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(o => o.CreatedAt).IsRequired();

        builder.Property(o => o.RowVersion)
               .IsRowVersion()
               .IsConcurrencyToken();

        builder.HasIndex(o => o.CustomerId);
        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.CreatedAt);
        builder.HasIndex(o => new { o.CustomerId, o.Status, o.CreatedAt });

        builder.HasMany(o => o.LineItems)
               .WithOne(li => li.Order)
               .HasForeignKey(li => li.OrderId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
