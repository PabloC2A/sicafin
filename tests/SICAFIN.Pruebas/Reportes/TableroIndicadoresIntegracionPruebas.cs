using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Reportes;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Reportes;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Reportes;

public sealed class TableroIndicadoresIntegracionPruebas : BaseDePrueba
{
    [Fact]
    public async Task Consulta_RechazaSesionAnonimaSinAbrirConsultaInstitucional()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        var unidad = new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj);
        var servicio = new ServicioObtenerResumenTableroPorRol(
            unidad,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new TableroIndicadoresRepositorio(),
            reloj);

        var resultado = await servicio.Consultar(null, null, "30D", null, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-SESION", resultado.Error.Codigo);
    }

    [Fact]
    public async Task AdaptadorGrpc_DevuelveErrorControladoCuandoServicioEsNulo()
    {
        var grpc = new TableroIndicadoresGrpc(null);
        var respuesta = await grpc.ObtenerResumenTableroPorRol(
            new ResumenTableroSolicitud(),
            new ContextoLlamadaGrpcFake());

        Assert.False(respuesta.Exito);
        Assert.Equal("E-REP-TABLERO-SERVICIO", respuesta.Error.Codigo);
    }

    [Fact]
    public async Task Repositorio_ConsultaAgregadosDeLosNueveBloquesSobreEsquemaReal()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        var fabrica = CrearFabricaOperativaConSesionActual();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        var unidad = new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj);
        var repositorio = new TableroIndicadoresRepositorio();
        await using var tx = await unidad.Iniciar(TestContext.Current.CancellationToken);
        try
        {
            Assert.True(await repositorio.UsuarioActivo(tx, SesionActual.UsuarioSistemaId, TestContext.Current.CancellationToken));
            string[] claves =
            [
                "TURNO_Y_PROYECCION", "SUPERVISION_CAJA", "SOCIOS", "RESUMEN_CARTERA", "FLUJO_FINANCIERO",
                "MORA_Y_VENCIMIENTOS", "RANKING_AHORROS", "CONTABILIDAD_Y_TESORERIA", "CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD",
            ];
            foreach (var clave in claves)
            {
                var datos = await repositorio.ConsultarBloque(
                    tx,
                    clave,
                    SesionActual.UsuarioSistemaId,
                    new DateOnly(2026, 1, 1),
                    new DateOnly(2026, 12, 22),
                    TestContext.Current.CancellationToken);
                Assert.NotNull(datos);
                Assert.All(datos.Indicadores, dato => Assert.True(dato.Valor >= 0));
                Assert.All(datos.Series, serie => Assert.InRange(serie.Puntos.Count, 0, 12));
                Assert.InRange(datos.Ranking.Count, 0, 5);
                Assert.InRange(datos.TramosMora.Count, 0, 4);
                if (clave == "SOCIOS")
                {
                    Assert.DoesNotContain(datos.Indicadores, dato => dato.Clave == "SOCIOS_PENDIENTES");
                    Assert.Contains(datos.Series, serie => serie.Clave == "COMPOSICION_SOCIOS");
                }

                if (clave == "RESUMEN_CARTERA")
                {
                    Assert.Contains(datos.Series, serie => serie.Clave == "CAPITAL_POR_PRODUCTO");
                    Assert.Contains(datos.Series, serie => serie.Clave == "RECUPERACION_CRONOGRAMA");
                    Assert.All(datos.Series.Where(serie => serie.Clave == "CAPITAL_POR_PRODUCTO"), serie => Assert.InRange(serie.Puntos.Count, 0, 6));
                }

                if (clave == "FLUJO_FINANCIERO")
                {
                    var entradas = Assert.Single(datos.Indicadores, dato => dato.Clave == "ENTRADAS").Valor;
                    var salidas = Assert.Single(datos.Indicadores, dato => dato.Clave == "SALIDAS").Valor;
                    var neto = Assert.Single(datos.Indicadores, dato => dato.Clave == "FLUJO_NETO").Valor;
                    Assert.Equal(entradas - salidas, neto);
                }
            }
        }
        finally
        {
            await tx.Deshacer(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Servicio_AutorizaLosBloquesPorRolYExcluyeElRankingDelCajero()
    {
        using var ambitoSistema = new SesionActual().AmbitoSistema();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        const string usuarioId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
        const string asignadorId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
        using (var conexion = AbrirConexion())
        {
            conexion.Execute(
                "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por) VALUES (@usuarioId, @rolId, '2026-11-26', NULL, @asignadorId);",
                new { usuarioId, rolId = "3a261ac5-b646-55ae-b064-d7fed20997c5", asignadorId });
        }

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        using (SesionActual.Establecer(SesionActual.UsuarioSistemaId, "cajero-prueba", SesionActual.SesionTecnicaSistemaId, ["CAJERO"]))
        {
            var cajero = CrearServicioTablero(new SesionActual(), reloj);
            var respuestaCajero = await cajero.Consultar(null, null, "30D", null, TestContext.Current.CancellationToken);
            Assert.False(respuestaCajero.EsFallo, respuestaCajero.EsFallo ? respuestaCajero.Error?.Mensaje : null);
            var clavesCajero = Assert.IsType<ResumenTableroPorRolDto>(respuestaCajero.Datos).Bloques.Select(b => b.Clave).ToHashSet(StringComparer.Ordinal);
            Assert.Contains("TURNO_Y_PROYECCION", clavesCajero);
            Assert.DoesNotContain("RANKING_AHORROS", clavesCajero);
            Assert.DoesNotContain("RESUMEN_CARTERA", clavesCajero);
            Assert.DoesNotContain("CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD", clavesCajero);
        }

    }

    [Fact]
    public async Task Servicio_AutorizaCarteraYRangoAhorrosAlRepresentanteLegal()
    {
        using var ambitoSistema = new SesionActual().AmbitoSistema();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        const string usuarioId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
        using (var conexion = AbrirConexion())
        {
            conexion.Execute(
                "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por) VALUES (@usuarioId, @rolId, '2026-11-26', NULL, @usuarioId);",
                new { usuarioId, rolId = "4c87f77b-deed-55a2-ac01-f70f80e03581" });
        }

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        using (SesionActual.Establecer(SesionActual.UsuarioSistemaId, "representante-prueba", SesionActual.SesionTecnicaSistemaId, ["REPRESENTANTE_LEGAL"]))
        {
            var representante = CrearServicioTablero(new SesionActual(), reloj);
            var respuesta = await representante.Consultar(null, null, "30D", null, TestContext.Current.CancellationToken);
            Assert.False(respuesta.EsFallo, respuesta.EsFallo ? respuesta.Error?.Mensaje : null);
            var claves = Assert.IsType<ResumenTableroPorRolDto>(respuesta.Datos).Bloques.Select(b => b.Clave).ToHashSet(StringComparer.Ordinal);
            Assert.Contains("RESUMEN_CARTERA", claves);
            Assert.Contains("RANKING_AHORROS", claves);
            Assert.DoesNotContain("CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD", claves);
        }
    }

    private ServicioObtenerResumenTableroPorRol CrearServicioTablero(ISesion sesion, TimeProvider reloj) =>
        new(
            new UnidadDeTrabajo(CrearFabricaOperativaConSesionActual(), new TraductorErrores(), reloj),
            sesion,
            new SesionUsuarioRepositorio(),
            new TableroIndicadoresRepositorio(),
            reloj);
}
