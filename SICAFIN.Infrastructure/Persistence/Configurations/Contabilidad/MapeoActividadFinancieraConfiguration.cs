using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class MapeoActividadFinancieraConfiguration : IEntityTypeConfiguration<MapeoActividadFinanciera>
{
    public void Configure(EntityTypeBuilder<MapeoActividadFinanciera> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => m.Actividad).IsUnique();
        builder.Property(m => m.Actividad).HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.CuentaCodigo).IsRequired().HasMaxLength(15);
    }
}
