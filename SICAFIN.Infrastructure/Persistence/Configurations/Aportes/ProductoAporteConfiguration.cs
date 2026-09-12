using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Aportes;

internal sealed class ProductoAporteConfiguration : IEntityTypeConfiguration<ProductoAporte>
{
    public void Configure(EntityTypeBuilder<ProductoAporte> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
        builder.HasIndex(p => p.Nombre).IsUnique();
        builder.Property(p => p.Descripcion).HasMaxLength(200);
        builder.Property(p => p.ValorNominal).HasPrecision(19, 2);
    }
}
