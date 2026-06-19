using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SadcOrderManagement.Domain.Entities;

namespace SadcOrderManagement.Infrastructure.Persistence.Configurations;

public class OrderLineItemConfiguration : IEntityTypeConfiguration<OrderLineItem>
{
    public void Configure(EntityTypeBuilder<OrderLineItem> builder)
    {
        builder.HasKey(li => li.Id);
        builder.Property(li => li.Id).ValueGeneratedOnAdd();

        builder.Property(li => li.ProductSku).IsRequired().HasMaxLength(100);
        builder.Property(li => li.Quantity).IsRequired();
        builder.Property(li => li.UnitPrice).IsRequired().HasPrecision(18, 4);

        builder.HasIndex(li => li.OrderId);
        builder.HasIndex(li => li.ProductSku);
    }
}
