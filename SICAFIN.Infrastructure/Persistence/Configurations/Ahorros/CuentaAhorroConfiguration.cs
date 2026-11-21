using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

internal sealed class CuentaAhorroConfiguration : IEntityTypeConfiguration<CuentaAhorro>
{
    public void Configure(EntityTypeBuilder<CuentaAhorro> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.NumeroCuenta).IsRequired().HasMaxLength(16);
        builder.HasIndex(c => c.NumeroCuenta).IsUnique();
        builder.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Actividad).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Saldo).HasPrecision(19, 2);
        builder.Property(c => c.ModificadoEn).IsConcurrencyToken();
        builder.Property(c => c.TasaPactada).HasPrecision(7, 3);
        builder.Property(c => c.InteresCausado).HasPrecision(19, 6);
        builder.Property(c => c.AprobadaPor).HasMaxLength(100);
        builder.Property(c => c.ActivadaPor).HasMaxLength(100);
        builder.Property(c => c.CerradaPor).HasMaxLength(100);
        builder.Property(c => c.MotivoCierre).HasMaxLength(500);
        builder.Property(c => c.MotivoBloqueoDeCreditos).HasMaxLength(CuentaAhorro.LongitudMaximaMotivo);
        builder.Property(c => c.MotivoBloqueoDeDebitos).HasMaxLength(CuentaAhorro.LongitudMaximaMotivo);
        builder.HasIndex(c => c.ClienteId);
        builder.HasIndex(c => c.Estado);
        builder.OwnsOne(c => c.Terminos, TerminosAhorroMapeo.Terminos);
        builder.OwnsMany(c => c.Movimientos, m =>
        {
            m.WithOwner().HasForeignKey("CuentaId");
            m.HasKey(x => x.Id);
            m.Property(x => x.Id).ValueGeneratedNever();
            m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            m.Property(x => x.SaldoPosterior).HasPrecision(19, 2);
            m.Property(x => x.MontoSobregiro).HasPrecision(19, 2);
            m.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            m.Property(x => x.Descripcion).HasMaxLength(500);
            m.Property(x => x.Referencia).HasMaxLength(60);
            m.Property(x => x.Banco).HasMaxLength(100);
        });
        builder.OwnsMany(c => c.Retenciones, r =>
        {
            r.WithOwner().HasForeignKey("CuentaId");
            r.HasKey(x => x.Id);
            r.Property(x => x.Id).ValueGeneratedNever();
            r.Property(x => x.Monto).HasPrecision(19, 2);
            r.Property(x => x.Motivo).IsRequired().HasMaxLength(CuentaAhorro.LongitudMaximaMotivo);
            r.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            r.Property(x => x.LiberadaPor).HasMaxLength(100);
        });
    }
}
