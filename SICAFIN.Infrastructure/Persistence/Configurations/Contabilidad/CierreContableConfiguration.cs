using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class CierreContableConfiguration : IEntityTypeConfiguration<CierreContable>
{
    public void Configure(EntityTypeBuilder<CierreContable> builder)
    {
        builder.HasKey(c => c.Id);
        builder.HasIndex(c => new { c.SucursalId, c.FechaCierre }).IsUnique();
        builder.Property(c => c.CerradoPor).IsRequired().HasMaxLength(100);
        builder.Property(c => c.Comentario).HasMaxLength(500);
    }
}
