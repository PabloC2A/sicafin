using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Pruebas.Dominio.ProductosYAhorro;

[Trait("Historia", "SCRUM-38")]
public sealed class ProductoFinancieroPruebas
{
    private static readonly DateOnly FechaBase = new(2026, 11, 1);

    private static EvaluacionRiesgoProducto CrearEvaluacion(Guid productoId, Guid resolucionId) =>
        EvaluacionRiesgoProducto.Crear(
            Guid.CreateVersion7(),
            productoId,
            "Depósitos fraccionados sin respaldo de actividad económica.",
            "MEDIO",
            "Debida diligencia del socio y alerta ante montos inusuales.",
            FechaBase,
            resolucionId).Valor;

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-3")]
    public void Activar_SinEvaluacionDeRiesgo_RechazaPorReglaNormativa()
    {
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "AHO_VISTA",
            "Ahorro a la vista",
            Dinero.DeCentavos(1000),
            FechaBase,
            Guid.CreateVersion7()).Valor;

        var resultado = producto.Activar(existeOtroProductoAhorroActivo: false);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", resultado.Error.Codigo);
        Assert.Equal(EstadoProductoFinanciero.EnEvaluacion, producto.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-9")]
    public void Activar_ConEvaluacionYSinOtroActivo_TransicionaAActivo()
    {
        var resolucion = Guid.CreateVersion7();
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "aho_vista",
            "Ahorro a la vista",
            Dinero.DeCentavos(500),
            FechaBase,
            resolucion).Valor;

        Assert.True(producto.AsociarEvaluacionRiesgo(CrearEvaluacion(producto.ProductoId, resolucion)).EsExito);
        var activacion = producto.Activar(existeOtroProductoAhorroActivo: false, resolucion);

        Assert.True(activacion.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Activo, producto.Estado);
        Assert.Equal("AHO_VISTA", producto.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-9")]
    public void Activar_CuandoYaExisteOtroProductoAhorroActivo_Rechaza()
    {
        var resolucion = Guid.CreateVersion7();
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "AHO_VISTA_2",
            "Segundo ahorro",
            Dinero.Cero,
            FechaBase,
            resolucion).Valor;
        Assert.True(producto.AsociarEvaluacionRiesgo(CrearEvaluacion(producto.ProductoId, resolucion)).EsExito);

        var activacion = producto.Activar(existeOtroProductoAhorroActivo: true);

        Assert.True(activacion.EsFallo);
        Assert.Equal("E-AHO-UNICO-ACTIVO", activacion.Error.Codigo);
        Assert.Equal(EstadoProductoFinanciero.EnEvaluacion, producto.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    public void SuspenderYReactivar_CumpleMaquinaDeEstadosEs14()
    {
        var resolucionInicial = Guid.CreateVersion7();
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "AHO_VISTA",
            "Ahorro a la vista",
            Dinero.DeCentavos(100),
            FechaBase,
            resolucionInicial).Valor;
        Assert.True(producto.AsociarEvaluacionRiesgo(CrearEvaluacion(producto.ProductoId, resolucionInicial)).EsExito);

        // No puede suspenderse antes de estar ACTIVO.
        var suspenderAntes = producto.Suspender(Guid.CreateVersion7());
        Assert.True(suspenderAntes.EsFallo);
        Assert.Equal(CodigosError.Cmp001, suspenderAntes.Error.Codigo);

        Assert.True(producto.Activar(false).EsExito);

        var resolucionSuspension = Guid.CreateVersion7();
        var suspension = producto.Suspender(resolucionSuspension);
        Assert.True(suspension.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Suspendido, producto.Estado);
        Assert.Equal(resolucionSuspension, producto.ResolucionId);

        var resolucionReactivacion = Guid.CreateVersion7();
        var reactivacion = producto.Activar(false, resolucionReactivacion);
        Assert.True(reactivacion.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Activo, producto.Estado);
        Assert.Equal(resolucionReactivacion, producto.ResolucionId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    public void Retirar_DesdeActivoOSuspendidoEsIrreversible()
    {
        var resolucion = Guid.CreateVersion7();
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "AHO_VISTA",
            "Ahorro a la vista",
            Dinero.Cero,
            FechaBase,
            resolucion).Valor;
        Assert.True(producto.AsociarEvaluacionRiesgo(CrearEvaluacion(producto.ProductoId, resolucion)).EsExito);
        Assert.True(producto.Activar(false).EsExito);

        var retiroAntesDeVigencia = producto.Retirar(Guid.CreateVersion7(), FechaBase.AddDays(-1));
        Assert.True(retiroAntesDeVigencia.EsFallo);
        Assert.Equal("E-AHO-FECHA-INVALIDA", retiroAntesDeVigencia.Error.Codigo);

        var resolucionRetiro = Guid.CreateVersion7();
        var retiro = producto.Retirar(resolucionRetiro, FechaBase.AddDays(10));
        Assert.True(retiro.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Retirado, producto.Estado);
        Assert.Equal(FechaBase.AddDays(10), producto.VigenteHasta);

        var reactivar = producto.Activar(false, Guid.CreateVersion7());
        Assert.True(reactivar.EsFallo);
        Assert.Equal(CodigosError.Cmp001, reactivar.Error.Codigo);

        var suspender = producto.Suspender(Guid.CreateVersion7());
        Assert.True(suspender.EsFallo);
        Assert.Equal(CodigosError.Cmp001, suspender.Error.Codigo);
    }

    [Theory]
    [Trait("Criterio", "SCRUM-38/CA-6")]
    [InlineData("FONDO_SOLIDARIO", "Ahorro")]
    [InlineData("AHO_VISTA", "Fondo mortuorio comunal")]
    [InlineData("RUEDA_1", "Rueda de ahorro")]
    public void CrearAhorro_ProductosFueraDeAlcanceV1_Rechaza(string codigo, string nombre)
    {
        var resultado = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            codigo,
            nombre,
            Dinero.Cero,
            FechaBase,
            Guid.CreateVersion7());

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AHO-FUERA-ALCANCE", resultado.Error.Codigo);
    }
}
