using System.Reflection;
using SICAFIN.Application.Productos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// El mapeo entre los términos del dominio y su DTO no puede perder un dato: <c>Aplicar</c> reconstruye los términos con
/// <c>Crear</c>, así que un término que se agregue al dominio y se olvide aquí volvería a su valor por defecto en
/// cada actualización, sin que nada fallara. Estas pruebas recorren las propiedades por reflexión para que el olvido
/// rompa una prueba y no el comportamiento de una cuenta.
/// </summary>
public sealed class TerminosAhorroMapperTests
{
    private static readonly PropertyInfo[] Propiedades = typeof(TerminosAhorro)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance);

    /// <summary>Todos los términos con un valor distinto del por defecto.</summary>
    private static TerminosAhorro Muestra() => TerminosAhorro.Crear(
        capitalizacion: PeriodoCapitalizacion.Diaria, abono: PeriodoAbono.AniversarioSemestral,
        metodoSaldo: MetodoSaldoInteres.SaldoPromedioDiario, diasDelAnio: 360, saldoMinimoApertura: 50m,
        bloqueoFrecuencia: 3, bloqueoUnidad: UnidadBloqueo.Meses, comisionRetiroEnTransferencias: true,
        permiteSobregiro: true, limiteSobregiro: 200m, tasaSobregiroAnual: 18.5m, saldoMinimoInteresSobregiro: 10m,
        exigeSaldoMinimo: true, saldoMinimoRequerido: 20m, permiteGravamen: true, limiteGravamen: 500m,
        saldoMinimoParaInteres: 5m);

    private static void AssertMismosValores(TerminosAhorro esperado, TerminosAhorro obtenido)
    {
        foreach (var p in Propiedades)
            Assert.True(Equals(p.GetValue(esperado), p.GetValue(obtenido)),
                $"{p.Name}: esperado {p.GetValue(esperado)}, obtenido {p.GetValue(obtenido)}");
    }

    [Fact]
    public void LaMuestra_TieneCadaTerminoDistintoDelPorDefecto()
    {
        var defecto = TerminosAhorro.PorDefecto;
        var muestra = Muestra();

        foreach (var p in Propiedades)
            Assert.False(Equals(p.GetValue(defecto), p.GetValue(muestra)),
                $"{p.Name} de la muestra coincide con el por defecto: la prueba no lo vigilaría");
    }

    [Fact]
    public void IdaYVuelta_PorElDto_NoPierdeNingunTermino()
    {
        var muestra = Muestra();

        var devuelto = TerminosAhorroMapper.Aplicar(
            TerminosAhorro.PorDefecto, TerminosAhorroMapper.ADto(muestra), muestra.SaldoMinimoApertura);

        AssertMismosValores(muestra, devuelto);
    }

    [Fact]
    public void ActualizacionSinCambios_NoTocaNingunTermino()
    {
        var muestra = Muestra();

        AssertMismosValores(muestra, TerminosAhorroMapper.Aplicar(muestra, null));
    }

    [Fact]
    public void LaIgualdadDeLosTerminos_ComparaCadaPropiedad()
    {
        // Si ObtenerPropiedades omitiera un término, dos términos distintos se verían iguales y las pruebas que
        // comparan «la foto de la cuenta no cambió» dejarían de vigilarlo.
        var muestra = Muestra();

        foreach (var p in Propiedades)
        {
            var otro = muestra.Copia();
            p.SetValue(otro, Diferente(p.PropertyType, p.GetValue(muestra)));

            Assert.False(muestra.Equals(otro), $"{p.Name} no interviene en la igualdad");
        }
    }

    private static object Diferente(Type tipo, object? actual)
    {
        var t = Nullable.GetUnderlyingType(tipo) ?? tipo;

        if (t == typeof(bool))
            return actual is not true;
        if (t == typeof(decimal))
            return (actual is decimal d ? d : 0m) + 1m;
        if (t == typeof(int))
            return (actual is int i ? i : 0) + 1;
        if (t.IsEnum)
            return Enum.GetValues(t).Cast<object>().First(v => !v.Equals(actual));

        throw new NotSupportedException($"La prueba no sabe variar un {t.Name}.");
    }
}
