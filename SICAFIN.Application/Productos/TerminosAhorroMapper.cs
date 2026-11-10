using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos;

/// <summary>
/// Traduce entre los términos de dominio y sus DTO. Un dato nulo del DTO significa «no tocar»: al crear se parte de los
/// valores por defecto y al actualizar, de los términos vigentes. Los nombres de enumeración ya los validó el validador.
/// </summary>
internal static class TerminosAhorroMapper
{
    public static TerminosAhorro Aplicar(
        TerminosAhorro actual, TerminosAhorroDto? cambios, decimal? saldoMinimoApertura = null)
    {
        cambios ??= new TerminosAhorroDto();

        return TerminosAhorro.Crear(
            capitalizacion: cambios.Capitalizacion is { } cap
                ? Enum.Parse<PeriodoCapitalizacion>(cap, ignoreCase: true)
                : actual.Capitalizacion,
            abono: cambios.Abono is { } abono
                ? Enum.Parse<PeriodoAbono>(abono, ignoreCase: true)
                : actual.Abono,
            metodoSaldo: cambios.MetodoSaldo is { } metodo
                ? Enum.Parse<MetodoSaldoInteres>(metodo, ignoreCase: true)
                : actual.MetodoSaldo,
            diasDelAnio: cambios.DiasDelAnio ?? actual.DiasDelAnio,
            saldoMinimoApertura: saldoMinimoApertura ?? actual.SaldoMinimoApertura,
            bloqueoFrecuencia: cambios.BloqueoFrecuencia ?? actual.BloqueoFrecuencia,
            bloqueoUnidad: cambios.BloqueoUnidad is { } unidad
                ? Enum.Parse<UnidadBloqueo>(unidad, ignoreCase: true)
                : actual.BloqueoUnidad,
            comisionRetiroEnTransferencias: cambios.ComisionRetiroEnTransferencias ?? actual.ComisionRetiroEnTransferencias,
            permiteSobregiro: cambios.PermiteSobregiro ?? actual.PermiteSobregiro,
            limiteSobregiro: cambios.LimiteSobregiro ?? actual.LimiteSobregiro,
            tasaSobregiroAnual: cambios.TasaSobregiroAnual ?? actual.TasaSobregiroAnual,
            saldoMinimoInteresSobregiro: cambios.SaldoMinimoInteresSobregiro ?? actual.SaldoMinimoInteresSobregiro,
            exigeSaldoMinimo: cambios.ExigeSaldoMinimo ?? actual.ExigeSaldoMinimo,
            saldoMinimoRequerido: cambios.SaldoMinimoRequerido ?? actual.SaldoMinimoRequerido,
            permiteGravamen: cambios.PermiteGravamen ?? actual.PermiteGravamen,
            limiteGravamen: cambios.LimiteGravamen ?? actual.LimiteGravamen,
            saldoMinimoParaInteres: cambios.SaldoMinimoParaInteres ?? actual.SaldoMinimoParaInteres);
    }

    public static InactividadAhorro Aplicar(InactividadAhorro actual, InactividadAhorroDto? cambios)
    {
        cambios ??= new InactividadAhorroDto();

        return InactividadAhorro.Crear(
            cambios.SeguimientoActivo ?? actual.SeguimientoActivo,
            cambios.DiasAInactiva ?? actual.DiasAInactiva,
            cambios.DiasADormida ?? actual.DiasADormida,
            cambios.DiasAAbandono ?? actual.DiasAAbandono);
    }

    public static TerminosAhorroDto ADto(TerminosAhorro t) => new(
        t.Capitalizacion.ToString(), t.Abono.ToString(), t.MetodoSaldo.ToString(), t.DiasDelAnio,
        t.BloqueoFrecuencia, t.BloqueoUnidad?.ToString(), t.ComisionRetiroEnTransferencias,
        t.PermiteSobregiro, t.LimiteSobregiro, t.TasaSobregiroAnual, t.SaldoMinimoInteresSobregiro,
        t.ExigeSaldoMinimo, t.SaldoMinimoRequerido, t.PermiteGravamen, t.LimiteGravamen, t.SaldoMinimoParaInteres);

    public static InactividadAhorroDto ADto(InactividadAhorro i) => new(
        i.SeguimientoActivo, i.DiasAInactiva, i.DiasADormida, i.DiasAAbandono);
}
