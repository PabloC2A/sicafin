using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class AsientoContableConfiguration : IEntityTypeConfiguration<AsientoContable>
{
    public void Configure(EntityTypeBuilder<AsientoContable> builder)
    {
        builder.HasKey(a => a.Id);
        builder.HasIndex(a => a.Numero).IsUnique();
        builder.Property(a => a.Detalle).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Beneficiario).HasMaxLength(100);
        builder.Property(a => a.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Estado).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Origen).HasMaxLength(30);
        builder.Property(a => a.SucursalId);
        builder.Property(a => a.EsReversado);
        builder.Property(a => a.AsientoReversoId);
        builder.Property(a => a.GrupoTransaccionId);
        builder.OwnsMany(a => a.Partidas, p =>
        {
            p.WithOwner().HasForeignKey("AsientoId");
            p.Property<Guid>("Id");
            p.HasKey("Id");
            p.Property(x => x.CuentaCodigo).IsRequired().HasMaxLength(15);
            p.Property(x => x.Descripcion).HasMaxLength(100);
        });
    }
}
