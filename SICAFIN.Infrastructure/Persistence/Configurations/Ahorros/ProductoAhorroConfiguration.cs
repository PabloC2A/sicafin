using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

internal sealed class ProductoAhorroConfiguration : IEntityTypeConfiguration<ProductoAhorro>
{
    public void Configure(EntityTypeBuilder<ProductoAhorro> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
        builder.HasIndex(p => p.Nombre).IsUnique();
        builder.Property(p => p.Descripcion).HasMaxLength(200);
        builder.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.TasaInteresAnual).HasPrecision(7, 2);
        builder.Property(p => p.SaldoMinimoApertura).HasPrecision(19, 2);
    }
}
