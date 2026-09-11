using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class PausaMoraConfiguration : IEntityTypeConfiguration<PausaMora>
{
    public void Configure(EntityTypeBuilder<PausaMora> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.Motivo).IsRequired().HasMaxLength(500);
        b.HasIndex(p => p.CreditoId);
    }
}
