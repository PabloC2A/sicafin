using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Productos;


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
    public void Activar_SinEvaluacionDeRiesgoOPosteriorALaActivacion_RechazaPorReglaNormativa()
    {
        var resolucion = Guid.CreateVersion7();
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "AHO_VISTA",
            "Ahorro a la vista",
            Dinero.DeCentavos(1000),
            FechaBase,
            resolucion).Valor;

        var resultado = producto.Activar(existeOtroProductoAhorroActivo: false, FechaBase);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", resultado.Error.Codigo);
        Assert.Equal(EstadoProductoFinanciero.EnEvaluacion, producto.Estado);

        var evaluacionFutura = EvaluacionRiesgoProducto.Crear(
            Guid.CreateVersion7(),
            producto.ProductoId,
            "Riesgo futuro",
            "MEDIO",
            "Control futuro",
            FechaBase.AddDays(1),
            resolucion).Valor;
        Assert.True(producto.AsociarEvaluacionRiesgo(evaluacionFutura).EsExito);

        var conEvaluacionPosterior = producto.Activar(existeOtroProductoAhorroActivo: false, FechaBase, resolucion);
        Assert.True(conEvaluacionPosterior.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", conEvaluacionPosterior.Error.Codigo);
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
        var activacion = producto.Activar(existeOtroProductoAhorroActivo: false, FechaBase, resolucion);

        Assert.True(activacion.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Activo, producto.Estado);
        Assert.Equal("AHO_VISTA", producto.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    public void Activar_ConInicioDeVigenciaPosteriorAFechaOperativa_RechazaSinCambiarEstado()
    {
        var resolucion = Guid.CreateVersion7();
        var inicioFuturo = FechaBase.AddDays(5);
        var producto = ProductoFinanciero.CrearAhorro(
            Guid.CreateVersion7(),
            "AHO_FUTURO",
            "Ahorro vigencia futura",
            Dinero.DeCentavos(500),
            inicioFuturo,
            resolucion).Valor;
        Assert.True(producto.AsociarEvaluacionRiesgo(CrearEvaluacion(producto.ProductoId, resolucion)).EsExito);

        var antesDeVigencia = producto.Activar(existeOtroProductoAhorroActivo: false, FechaBase, resolucion);
        Assert.True(antesDeVigencia.EsFallo);
        Assert.Equal("E-AHO-VIGENCIA-INVALIDA", antesDeVigencia.Error.Codigo);
        Assert.Equal(EstadoProductoFinanciero.EnEvaluacion, producto.Estado);

        var enVigencia = producto.Activar(existeOtroProductoAhorroActivo: false, inicioFuturo, resolucion);
        Assert.True(enVigencia.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Activo, producto.Estado);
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

        var activacion = producto.Activar(existeOtroProductoAhorroActivo: true, FechaBase);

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

        Assert.True(producto.Activar(false, FechaBase).EsExito);

        var resolucionSuspension = Guid.CreateVersion7();
        var suspension = producto.Suspender(resolucionSuspension);
        Assert.True(suspension.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Suspendido, producto.Estado);
        Assert.Equal(resolucionSuspension, producto.ResolucionId);

        var resolucionReactivacion = Guid.CreateVersion7();
        var reactivacion = producto.Activar(false, FechaBase, resolucionReactivacion);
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
        Assert.True(producto.Activar(false, FechaBase).EsExito);

        var retiroAntesDeVigencia = producto.Retirar(Guid.CreateVersion7(), FechaBase.AddDays(-1), FechaBase);
        Assert.True(retiroAntesDeVigencia.EsFallo);
        Assert.Equal("E-AHO-FECHA-INVALIDA", retiroAntesDeVigencia.Error.Codigo);

        var retiroRetroactivoOperativo = producto.Retirar(Guid.CreateVersion7(), FechaBase, FechaBase.AddDays(5));
        Assert.True(retiroRetroactivoOperativo.EsFallo);
        Assert.Equal("E-AHO-FECHA-INVALIDA", retiroRetroactivoOperativo.Error.Codigo);

        var resolucionRetiro = Guid.CreateVersion7();
        var retiro = producto.Retirar(resolucionRetiro, FechaBase.AddDays(10), FechaBase.AddDays(5));
        Assert.True(retiro.EsExito);
        Assert.Equal(EstadoProductoFinanciero.Retirado, producto.Estado);
        Assert.Equal(FechaBase.AddDays(10), producto.VigenteHasta);

        var reactivar = producto.Activar(false, FechaBase.AddDays(10), Guid.CreateVersion7());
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
