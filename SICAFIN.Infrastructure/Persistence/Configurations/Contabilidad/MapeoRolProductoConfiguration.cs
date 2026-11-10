using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class MapeoRolProductoConfiguration : IEntityTypeConfiguration<MapeoRolProducto>
{
    public void Configure(EntityTypeBuilder<MapeoRolProducto> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => new { m.ProductoId, m.Rol, m.MedioPagoId }).IsUnique();
        builder.Property(m => m.Rol).HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.CuentaCodigo).IsRequired().HasMaxLength(15);
    }
}
