using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class ResumenAnualConfiguration : IEntityTypeConfiguration<ResumenAnual>
{
    public void Configure(EntityTypeBuilder<ResumenAnual> builder)
    {
        builder.HasKey(r => r.Id);
        builder.HasIndex(r => new { r.Anio, r.CuentaCodigo, r.OficinaCodigo, r.MonedaCodigo }).IsUnique();
        builder.Property(r => r.CuentaCodigo).IsRequired().HasMaxLength(30);
        builder.Property(r => r.OficinaCodigo).IsRequired().HasMaxLength(10);
        builder.Property(r => r.MonedaCodigo).IsRequired().HasMaxLength(3);
        builder.Property(r => r.Debe).HasPrecision(19, 2);
        builder.Property(r => r.Haber).HasPrecision(19, 2);
        builder.Property(r => r.SaldoCierre).HasPrecision(19, 2);
    }
}
