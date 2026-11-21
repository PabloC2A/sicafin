using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Caja;

internal sealed class TurnoCajaConfiguration : IEntityTypeConfiguration<TurnoCaja>
{
    public void Configure(EntityTypeBuilder<TurnoCaja> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.AbiertoPor).IsRequired().HasMaxLength(100);
        builder.Property(t => t.OperadorUsuario).IsRequired().HasMaxLength(100);
        builder.Property(t => t.CerradoPor).HasMaxLength(100);
        // Cierre y movimientos deben guardar solo si estado y saldo siguen vigentes.
        builder.Property(t => t.Estado).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        builder.Property(t => t.SaldoInicial).HasPrecision(19, 2);
        builder.Property(t => t.SaldoSistema).HasPrecision(19, 2).IsConcurrencyToken();
        builder.Property(t => t.SaldoConteo).HasPrecision(19, 2);
        builder.HasIndex(t => t.CajaId);
        builder.HasOne<Domain.Caja.Caja>().WithMany().HasForeignKey(t => t.CajaId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(t => t.Movimientos, m =>
        {
            m.WithOwner().HasForeignKey("TurnoId");
            m.Property<Guid>("Id");
            m.HasKey("Id");
            m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            m.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            m.Property(x => x.Descripcion).HasMaxLength(500);
        });
    }
}
