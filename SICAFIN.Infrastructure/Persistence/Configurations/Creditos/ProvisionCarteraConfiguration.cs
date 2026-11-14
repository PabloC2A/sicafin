using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class ProvisionCarteraConfiguration : IEntityTypeConfiguration<ProvisionCartera>
{
    public void Configure(EntityTypeBuilder<ProvisionCartera> b)
    {
        b.HasKey(p => p.Id);
        // Un crédito puede regularizarse y volver a provisionarse el mismo día. Cada ajuste conserva su asiento.
        b.HasIndex(p => new { p.Fecha, p.CreditoId });
        b.Property(p => p.RangoCodigo).IsRequired().HasMaxLength(10);
        b.Property(p => p.Base).HasPrecision(19, 2);
        b.Property(p => p.Monto).HasPrecision(19, 2);
        b.Property(p => p.Ajuste).HasPrecision(19, 2);
    }
}
