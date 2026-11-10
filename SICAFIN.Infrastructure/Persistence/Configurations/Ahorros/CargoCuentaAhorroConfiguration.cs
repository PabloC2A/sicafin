using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

internal sealed class CargoCuentaAhorroConfiguration : IEntityTypeConfiguration<CargoCuentaAhorro>
{
    public void Configure(EntityTypeBuilder<CargoCuentaAhorro> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
        builder.Property(c => c.Momento).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.TipoCalculo).HasConversion<string>().HasMaxLength(30);
        builder.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Valor).HasPrecision(19, 2);
        builder.Property(c => c.MontoPendiente).HasPrecision(19, 2);
        builder.Property(c => c.MontoPagado).HasPrecision(19, 2);
        builder.Property(c => c.MontoExonerado).HasPrecision(19, 2);
        builder.HasIndex(c => c.CuentaId);
        builder.HasIndex(c => new { c.Estado, c.FechaVencimiento });
        builder.OwnsMany(c => c.Abonos, a =>
        {
            a.WithOwner().HasForeignKey("CargoCuentaAhorroId");
            a.Property<Guid>("Id");
            a.HasKey("Id");
            a.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            a.Property(x => x.Monto).HasPrecision(19, 2);
            a.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            a.Property(x => x.Motivo).HasMaxLength(500);
        });
    }
}
