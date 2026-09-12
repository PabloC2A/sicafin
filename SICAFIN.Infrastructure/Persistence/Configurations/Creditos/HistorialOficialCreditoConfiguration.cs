using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class HistorialOficialCreditoConfiguration : IEntityTypeConfiguration<HistorialOficialCredito>
{
    public void Configure(EntityTypeBuilder<HistorialOficialCredito> builder)
    {
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Motivo).IsRequired().HasMaxLength(500);
        builder.HasIndex(h => h.CreditoId);
    }
}
