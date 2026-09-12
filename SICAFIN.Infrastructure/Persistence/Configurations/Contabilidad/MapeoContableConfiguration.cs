using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class MapeoContableConfiguration : IEntityTypeConfiguration<MapeoContable>
{
    public void Configure(EntityTypeBuilder<MapeoContable> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => new { m.ProductoId, m.Operacion }).IsUnique();
        builder.Property(m => m.Operacion).IsRequired().HasMaxLength(20);
        builder.Property(m => m.CuentaDebeCodigo).IsRequired().HasMaxLength(15);
        builder.Property(m => m.CuentaHaberCodigo).IsRequired().HasMaxLength(15);
        builder.Property(m => m.Descripcion).HasMaxLength(100);
    }
}
