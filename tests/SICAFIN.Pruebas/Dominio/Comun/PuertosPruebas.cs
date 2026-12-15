using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Credito;


namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "U-01")]
public sealed class PuertosPruebas
{
    private static readonly string[] PuertosEsperados =
    [
        nameof(IParametroInstitucionalRepositorio),
        nameof(IParametrosVigentes),
        nameof(IBitacora),
        nameof(IConsultasContables),
        nameof(IActualizadorBase),
        nameof(IExportadorReporte),
        nameof(IRespaldoBase),
        nameof(ISesion),
        nameof(IUnidadDeTrabajo),
        nameof(ITraductorErrores),
        nameof(IDerivadorClaves),
    ];

    [Fact]
    [Trait("Criterio", "U-01/CA-3")]
    public void Aplicacion_ExponeExactamenteLosOncePuertosDeLaFicha()
    {
        var ensamblado = typeof(IUnidadDeTrabajo).Assembly;
        var interfaces = ensamblado.GetTypes()
            .Where(t => t.IsInterface && t.Namespace == "SICAFIN.Aplicacion.Puertos" && t != typeof(ITransaccionUnidadDeTrabajo))
            .Select(t => t.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(PuertosEsperados.Order(StringComparer.Ordinal).ToArray(), interfaces);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-3")]
    public void Dominio_ExponeEstrategiaUnicaDeAmortizacionYNoContienePuertosNiReferenciasExternas()
    {
        var ensamblado = typeof(Dinero).Assembly;
        var interfacesAmortizacion = ensamblado.GetTypes()
            .Where(t => t.IsInterface && t.Name == nameof(IMetodoAmortizacion))
            .ToArray();

        Assert.Single(interfacesAmortizacion);
        Assert.Equal(typeof(IMetodoAmortizacion), interfacesAmortizacion[0]);
        Assert.DoesNotContain(ensamblado.GetTypes(), t => t.Namespace == "SICAFIN.Dominio.Estrategias");
        Assert.DoesNotContain(ensamblado.GetTypes(), t => t.Namespace?.Contains("Puertos", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(ensamblado.GetReferencedAssemblies(), a =>
            a.Name!.StartsWith("Microsoft.Data.Sqlite", StringComparison.Ordinal)
            || a.Name.StartsWith("Dapper", StringComparison.Ordinal)
            || a.Name.StartsWith("Grpc", StringComparison.Ordinal)
            || a.Name.StartsWith("Avalonia", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-3")]
    public void PuertosYOrdenDeEstrategias_ContienenLasOperacionesDefinidas()
    {
        Assert.NotNull(typeof(ISesion).GetMethod(nameof(ISesion.AmbitoSistema)));
        Assert.NotNull(typeof(IUnidadDeTrabajo).GetMethod(nameof(IUnidadDeTrabajo.Iniciar)));
        Assert.NotNull(typeof(IUnidadDeTrabajo).GetMethod(nameof(IUnidadDeTrabajo.EjecutarSecuencialTrasRechazo)));
        Assert.NotNull(typeof(ITraductorErrores).GetMethod(nameof(ITraductorErrores.Traducir)));
        Assert.NotNull(typeof(IDerivadorClaves).GetMethod(nameof(IDerivadorClaves.Derivar)));
        Assert.NotNull(typeof(IRespaldoBase).GetMethod(nameof(IRespaldoBase.GenerarCopia)));
        Assert.NotNull(typeof(IMetodoAmortizacion).GetMethod(nameof(IMetodoAmortizacion.GenerarTabla)));
    }
}
