using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class MapeoRolAporteConfiguration : IEntityTypeConfiguration<MapeoRolAporte>
{
    public void Configure(EntityTypeBuilder<MapeoRolAporte> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => new { m.ProductoAporteId, m.Rol, m.MedioPagoId }).IsUnique();
        builder.Property(m => m.Rol).HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.CuentaCodigo).IsRequired().HasMaxLength(15);
    }
}
