using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class PersistenciaPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = Guid.Parse("01920000-0000-7000-8000-000000000001");
    private static readonly Guid ArticuloSemilla = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");

    private sealed record RegistroParametro(
        Guid ParametroId,
        Guid ArticuloId,
        string Codigo,
        Dinero Valor,
        string Unidad,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta,
        DateTimeOffset RegistradoEn);

    [Fact]
    [Trait("Criterio", "U-01/CA-10")]
    public async Task ManejadoresDeTipo_CumplenRestriccionesCheckDeEsquemaYLeenIdaYVuelta()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 25, 18, 30, 45, 123, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);
        var consultas = new ConsultaSql(fabrica);

        var comandoId = Guid.CreateVersion7();
        var parametroId = Guid.CreateVersion7();
        var monto = Dinero.DeCentavos(250_75);
        var tasa = Tasa.DePorcentaje(7.25m);
        var desde = new DateOnly(2026, 11, 25);
        var marca = reloj.GetUtcNow();

        await using (var tx = await uow.Iniciar(ct))
        {
            const string sqlInsert = """
                INSERT INTO reg_parametro_normativo (
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
                ) VALUES (
                    @parametroId, @articuloId, 'PRUEBA_TIPOS_DAPPER', @monto, 'USD_CENTAVOS', @desde, NULL, @marca
                );
                """;

            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(sqlInsert, new { parametroId, articuloId = ArticuloSemilla, monto, desde, marca }, tx.Transaccion, cancellationToken: ct));

            var ok = await tx.Confirmar(comandoId, "PruebaTipos", "reg_parametro_normativo", parametroId.ToString("D"), tasa, ct);
            Assert.True(ok.EsExito);
        }

        const string sqlSelect = """
            SELECT parametro_id AS ParametroId,
                   articulo_id AS ArticuloId,
                   codigo AS Codigo,
                   valor AS Valor,
                   unidad AS Unidad,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM reg_parametro_normativo
            WHERE parametro_id = @parametroId;
            """;

        var leido = await consultas.ConsultarUno<RegistroParametro>(sqlSelect, new { parametroId }, ct);
        Assert.NotNull(leido);
        Assert.Equal(parametroId, leido.ParametroId);
        Assert.Equal(monto, leido.Valor);
        Assert.Equal(desde, leido.VigenteDesde);
        Assert.Equal(marca, leido.RegistradoEn);

        var previo = await uow.YaProcesado(comandoId, ct);
        Assert.NotNull(previo);
        Assert.Equal(tasa, previo.Como<Tasa>());
        Assert.Empty(await consultas.Consultar<dynamic>("SELECT * FROM v_aud_cadena_rota;", ct: ct));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-10")]
    public async Task ConsultaSql_EjecutaConsultasDeReportesBasicosSobreVistas()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var consultas = new ConsultaSql(fabrica);
        var sqls = ConsultaSql.CargarConsultasReportesBasicos(
            RutasRepositorio.Ruta("src", "SICAFIN.Infraestructura.Datos", "Consultas", "06_consultas_reportes_basicos.sql"));

        Assert.True(sqls.ContainsKey("BALANCE_GENERAL"));
        var filas = await consultas.Consultar<dynamic>(
            sqls["BALANCE_GENERAL"],
            new { corte = new DateOnly(2026, 11, 25), nivel = 2 },
            ct);
        Assert.NotNull(filas);

        var preliminar = await consultas.ConsultarEscalar<long>(
            sqls["PRELIMINAR"],
            new { corte = new DateOnly(2026, 11, 25) },
            ct);
        Assert.True(preliminar is 0L or 1L);
    }
}
