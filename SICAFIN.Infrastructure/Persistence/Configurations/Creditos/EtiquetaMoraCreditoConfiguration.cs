using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class EtiquetaMoraCreditoConfiguration : IEntityTypeConfiguration<EtiquetaMoraCredito>
{
    public void Configure(EntityTypeBuilder<EtiquetaMoraCredito> b)
    {
        b.HasKey(e => e.Id);
        b.HasIndex(e => e.CreditoId).IsUnique();
        b.Property(e => e.RangoCodigo).IsRequired().HasMaxLength(10);
    }
}
