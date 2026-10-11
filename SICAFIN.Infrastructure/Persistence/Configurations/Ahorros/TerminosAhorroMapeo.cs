using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

/// <summary>
/// Columnas de los términos de ahorro, las mismas en el producto y en la cuenta (que guarda su foto). Los nombres son
/// planos, sin el prefijo del tipo propio, para que el SQL de consulta y de migración se lea como el resto del esquema.
/// </summary>
internal static class TerminosAhorroMapeo
{
    public static void Terminos<TDueno>(OwnedNavigationBuilder<TDueno, TerminosAhorro> t) where TDueno : class
    {
        t.Property(x => x.Capitalizacion).HasColumnName(nameof(TerminosAhorro.Capitalizacion))
            .HasConversion<string>().HasMaxLength(20);
        t.Property(x => x.Abono).HasColumnName(nameof(TerminosAhorro.Abono))
            .HasConversion<string>().HasMaxLength(30);
        t.Property(x => x.MetodoSaldo).HasColumnName(nameof(TerminosAhorro.MetodoSaldo))
            .HasConversion<string>().HasMaxLength(30);
        t.Property(x => x.DiasDelAnio).HasColumnName(nameof(TerminosAhorro.DiasDelAnio));
        t.Property(x => x.SaldoMinimoApertura).HasColumnName(nameof(TerminosAhorro.SaldoMinimoApertura))
            .HasPrecision(19, 2);
        t.Property(x => x.BloqueoFrecuencia).HasColumnName(nameof(TerminosAhorro.BloqueoFrecuencia));
        t.Property(x => x.BloqueoUnidad).HasColumnName(nameof(TerminosAhorro.BloqueoUnidad))
            .HasConversion<string>().HasMaxLength(20);
        t.Property(x => x.ComisionRetiroEnTransferencias)
            .HasColumnName(nameof(TerminosAhorro.ComisionRetiroEnTransferencias));
        t.Property(x => x.PermiteSobregiro).HasColumnName(nameof(TerminosAhorro.PermiteSobregiro));
        t.Property(x => x.LimiteSobregiro).HasColumnName(nameof(TerminosAhorro.LimiteSobregiro)).HasPrecision(19, 2);
        t.Property(x => x.TasaSobregiroAnual).HasColumnName(nameof(TerminosAhorro.TasaSobregiroAnual))
            .HasPrecision(7, 3);
        t.Property(x => x.SaldoMinimoInteresSobregiro)
            .HasColumnName(nameof(TerminosAhorro.SaldoMinimoInteresSobregiro)).HasPrecision(19, 2);
        t.Property(x => x.ExigeSaldoMinimo).HasColumnName(nameof(TerminosAhorro.ExigeSaldoMinimo));
        t.Property(x => x.SaldoMinimoRequerido).HasColumnName(nameof(TerminosAhorro.SaldoMinimoRequerido))
            .HasPrecision(19, 2);
        t.Property(x => x.PermiteGravamen).HasColumnName(nameof(TerminosAhorro.PermiteGravamen));
        t.Property(x => x.LimiteGravamen).HasColumnName(nameof(TerminosAhorro.LimiteGravamen)).HasPrecision(19, 2);
        t.Property(x => x.SaldoMinimoParaInteres).HasColumnName(nameof(TerminosAhorro.SaldoMinimoParaInteres))
            .HasPrecision(19, 2);
    }

    public static void Inactividad(OwnedNavigationBuilder<ProductoAhorro, InactividadAhorro> i)
    {
        i.Property(x => x.SeguimientoActivo).HasColumnName(nameof(InactividadAhorro.SeguimientoActivo));
        i.Property(x => x.DiasAInactiva).HasColumnName(nameof(InactividadAhorro.DiasAInactiva));
        i.Property(x => x.DiasADormida).HasColumnName(nameof(InactividadAhorro.DiasADormida));
        i.Property(x => x.DiasAAbandono).HasColumnName(nameof(InactividadAhorro.DiasAAbandono));
    }
}
