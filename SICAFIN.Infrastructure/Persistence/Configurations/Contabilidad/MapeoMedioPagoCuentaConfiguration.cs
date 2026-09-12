using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class MapeoMedioPagoCuentaConfiguration : IEntityTypeConfiguration<MapeoMedioPagoCuenta>
{
    public void Configure(EntityTypeBuilder<MapeoMedioPagoCuenta> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => m.MedioPagoId).IsUnique();
        builder.Property(m => m.CuentaCodigo).IsRequired().HasMaxLength(15);
    }
}
