using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class SolicitudReestructuraConfiguration : IEntityTypeConfiguration<SolicitudReestructura>
{
    public void Configure(EntityTypeBuilder<SolicitudReestructura> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.Motivo).IsRequired().HasMaxLength(500);
        b.Property(s => s.SolicitadoPor).IsRequired().HasMaxLength(100);
        b.Property(s => s.AprobadoPor).HasMaxLength(100);
        b.Property(s => s.MotivoRechazo).HasMaxLength(500);
        b.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Estado).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(s => s.CreditoId);
    }
}
