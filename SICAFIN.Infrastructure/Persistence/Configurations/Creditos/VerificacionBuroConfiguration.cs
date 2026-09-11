using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class VerificacionBuroConfiguration : IEntityTypeConfiguration<VerificacionBuro>
{
    public void Configure(EntityTypeBuilder<VerificacionBuro> builder)
    {
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Fuente).IsRequired().HasMaxLength(60);
        builder.Property(v => v.RespuestaJson).HasMaxLength(2000);
        builder.HasIndex(v => v.CreditoId);
    }
}
