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

        Assert.Equal(Dinero.DeCentavos(40_000_000), await parametros.TopeActivos(fecha, ct));
        Assert.Equal(Tasa.DeCentesimasDePorcentaje(500), await parametros.PctMaxCreditoSocio(fecha, ct));
        Assert.Equal(Tasa.DeCentesimasDePorcentaje(500), await parametros.PctMaxAhorroSocio(fecha, ct));
        Assert.Equal(Dinero.DeCentavos(1_000_000), await parametros.UmbralResu(fecha, ct));
        Assert.Equal(Dinero.DeCentavos(500_000), await parametros.UmbralLicitud(fecha, ct));
        Assert.Equal(Dinero.DeCentavos(1_000_000), await parametros.EfectivoMaximo(fecha, ct));
        Assert.Equal(30, await parametros.DiasAcumuladoUmbral(fecha, ct));
        Assert.True(await parametros.TopeResuInclusivo(fecha, ct));
        Assert.Equal(360, await parametros.BaseDiasAnio(fecha, ct));
        Assert.Equal(12, await parametros.MesesInactividad(fecha, ct));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task SinVersionVigente_DevuelveNuloSinExcepcionNiValorPorDefecto()
    {
        var ct = TestContext.Current.CancellationToken;
        var parametros = CrearRepositorio();

        Assert.Null(await parametros.TopeActivos(new DateOnly(2000, 1, 1), ct));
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
}
