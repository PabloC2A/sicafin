using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class MapeoRolCreditoConfiguration : IEntityTypeConfiguration<MapeoRolCredito>
{
    public void Configure(EntityTypeBuilder<MapeoRolCredito> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => new { m.ProductoCreditoId, m.Rol, m.MedioPagoId }).IsUnique();
        builder.Property(m => m.Rol).HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.CuentaCodigo).IsRequired().HasMaxLength(15);
    }
}
