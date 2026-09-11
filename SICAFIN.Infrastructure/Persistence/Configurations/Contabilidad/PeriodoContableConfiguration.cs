using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class PeriodoContableConfiguration : IEntityTypeConfiguration<PeriodoContable>
{
    public void Configure(EntityTypeBuilder<PeriodoContable> builder)
    {
        builder.HasKey(p => p.Id);
        builder.HasIndex(p => new { p.Anio, p.Mes }).IsUnique();
        builder.Property(p => p.CerradoPor).HasMaxLength(100);
    }
}
