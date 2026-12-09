using Dapper;
using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class ParametrosVigentesPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = Guid.Parse("01920000-0000-7000-8000-000000000001");
    private static readonly Guid ArticuloSemilla = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");

    private ParametrosVigentes CrearRepositorio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return new ParametrosVigentes(new ConsultaSql(fabrica));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task ParametrosSembrados_DevuelvenValoresTipadosEnFechaVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var parametros = CrearRepositorio();
        var fecha = new DateOnly(2026, 11, 25);

        Assert.Equal(Dinero.DeCentavos(40_000_000), ExigirExito(await parametros.TopeActivos(fecha, ct)));
        Assert.Equal(Tasa.DeCentesimasDePorcentaje(500), ExigirExito(await parametros.PctMaxCreditoSocio(fecha, ct)));
        Assert.Equal(Tasa.DeCentesimasDePorcentaje(500), ExigirExito(await parametros.PctMaxAhorroSocio(fecha, ct)));
        Assert.Equal(Dinero.DeCentavos(1_000_000), ExigirExito(await parametros.UmbralResu(fecha, ct)));
        Assert.Equal(Dinero.DeCentavos(500_000), ExigirExito(await parametros.UmbralLicitud(fecha, ct)));
        Assert.Equal(Dinero.DeCentavos(1_000_000), ExigirExito(await parametros.EfectivoMaximo(fecha, ct)));
        Assert.Equal(30, ExigirExito(await parametros.DiasAcumuladoUmbral(fecha, ct)));
        Assert.True(ExigirExito(await parametros.TopeResuInclusivo(fecha, ct)));
        Assert.Equal(360, ExigirExito(await parametros.BaseDiasAnio(fecha, ct)));
        Assert.Equal(12, ExigirExito(await parametros.MesesInactividad(fecha, ct)));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task SinVersionVigente_DevuelveNuloSinExcepcionNiValorPorDefecto()
    {
        var ct = TestContext.Current.CancellationToken;
        var parametros = CrearRepositorio();

        var tope = await parametros.TopeActivos(new DateOnly(2000, 1, 1), ct);
        Assert.True(tope.EsExito);
        Assert.Null(tope.Valor);
        Assert.Null(await parametros.ObtenerVigente("CODIGO_INEXISTENTE", new DateOnly(2026, 11, 25), ct));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task VersionadoPorFecha_DevuelveLaVersionCorrespondienteACadaFecha()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var parametros = CrearRepositorio();
        var v1 = Guid.CreateVersion7();
        var v2 = Guid.CreateVersion7();

        using (var conexion = AbrirConexion())
        {
            await conexion.ExecuteAsync(
                "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta) VALUES (@id, @art, 'PARAM_PRUEBA_VERSION', 100, 'DIAS', '2026-01-01', '2026-06-30');",
                new { id = v1, art = ArticuloSemilla });
            await conexion.ExecuteAsync(
                "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta) VALUES (@id, @art, 'PARAM_PRUEBA_VERSION', 200, 'DIAS', '2026-07-01', NULL);",
                new { id = v2, art = ArticuloSemilla });
        }

        var primero = await parametros.ObtenerVigente("PARAM_PRUEBA_VERSION", new DateOnly(2026, 3, 15), ct);
        var segundo = await parametros.ObtenerVigente("PARAM_PRUEBA_VERSION", new DateOnly(2026, 8, 1), ct);

        Assert.Equal(100L, primero!.Valor);
        Assert.Equal(200L, segundo!.Valor);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task LectoresTipados_UnidadIncompatible_FallaCerradoConErrorTecnico()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var parametros = CrearRepositorio();
        var fechaConUnidadIncompatible = new DateOnly(2026, 12, 15);

        using (var conexion = AbrirConexion())
        {
            await ReemplazarVigencia(conexion, "PCT_CRED_SOCIO", 500, "DIAS");
            await ReemplazarVigencia(conexion, "PCT_AHO_SOCIO", 50_000, "MILLONESIMAS");
            await ReemplazarVigencia(conexion, "TOPE_ACTIVOS", 40_000_000, "USD_DOLARES");
            await ReemplazarVigencia(conexion, "DIAS_ACUMULADO_UMBRAL", 30, "USD_CENTAVOS");
            await ReemplazarVigencia(conexion, "BASE_DIAS_ANIO", 360, "MESES");
            await ReemplazarVigencia(conexion, "MESES_INACTIVIDAD_CUENTA", 12, "DIAS");
            await ReemplazarVigencia(conexion, "TOPE_RESU_INCLUSIVO", 1, "DIAS");
        }

        // Tasa con unidad DIAS (incompatible): debe fallar cerrado con Error.Tecnico E-REG-UNIDAD-PARAMETRO.
        var errorTasa = await parametros.PctMaxCreditoSocio(fechaConUnidadIncompatible, ct);
        ExigirErrorUnidad(errorTasa);

        // Tasa con unidad MILLONESIMAS (válida): convierte con Tasa.DeMillonesimas.
        var okTasa = await parametros.PctMaxAhorroSocio(fechaConUnidadIncompatible, ct);
        Assert.Equal(Tasa.DeMillonesimas(50_000), ExigirExito(okTasa));

        // Dinero con unidad incompatible: debe fallar cerrado con Error.Tecnico E-REG-UNIDAD-PARAMETRO.
        var errorDinero = await parametros.TopeActivos(fechaConUnidadIncompatible, ct);
        ExigirErrorUnidad(errorDinero);

        // Enteros con unidad incompatible respecto a la declarada para su código.
        var errorAcumulado = await parametros.DiasAcumuladoUmbral(fechaConUnidadIncompatible, ct);
        ExigirErrorUnidad(errorAcumulado);

        var errorDias = await parametros.BaseDiasAnio(fechaConUnidadIncompatible, ct);
        ExigirErrorUnidad(errorDias);

        var errorMeses = await parametros.MesesInactividad(fechaConUnidadIncompatible, ct);
        ExigirErrorUnidad(errorMeses);

        // Lógico con unidad incompatible.
        var errorLogico = await parametros.TopeResuInclusivo(fechaConUnidadIncompatible, ct);
        ExigirErrorUnidad(errorLogico);
    }

    private static T ExigirExito<T>(Resultado<T> resultado)
    {
        Assert.True(resultado.EsExito);
        return resultado.Valor;
    }

    private static void ExigirErrorUnidad<T>(Resultado<T> resultado)
    {
        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Tecnico, resultado.Error.Tipo);
        Assert.Equal(ParametrosVigentes.CodigoErrorUnidadIncompatible, resultado.Error.Codigo);
    }

    private static async Task ReemplazarVigencia(
        Microsoft.Data.Sqlite.SqliteConnection conexion,
        string codigo,
        long valor,
        string unidad)
    {
        await conexion.ExecuteAsync(
            "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-30' WHERE codigo = @codigo AND vigente_hasta IS NULL;",
            new { codigo });
        await conexion.ExecuteAsync(
            "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta) VALUES (@id, @art, @codigo, @valor, @unidad, '2026-12-01', NULL);",
            new { id = Guid.CreateVersion7(), art = ArticuloSemilla, codigo, valor, unidad });
    }
}
