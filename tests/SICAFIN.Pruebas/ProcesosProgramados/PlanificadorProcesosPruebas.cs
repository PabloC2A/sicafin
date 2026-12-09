using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Procesos;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Historia", "SCRUM-86")]
[Trait("Modulo", "ProcesosProgramados")]
public sealed class PlanificadorProcesosPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-86/CA-1")]
    [Trait("Criterio", "SCRUM-86/CA-2")]
    [Trait("Criterio", "SCRUM-86/CA-3")]
    [Trait("Criterio", "SCRUM-86/CA-4")]
    public async Task EjecutarLote_IdempotenciaRespaldoYAislamientoDeFallos()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        var planificador = CrearPlanificador();
        var respaldoEjecutado = 0;
        var procesados = new List<string>();

        var r1 = await planificador.EjecutarLote(
            "DEVENGO_INTERES",
            new DateOnly(2026, 11, 26),
            ["CTA-1", "CTA-FALLA", "CTA-3"],
            x => x,
            (item, _) =>
            {
                if (item == "CTA-FALLA")
                {
                    return Task.FromResult(Resultado.Fallo(Error.Funcional("E-PRUEBA", "Fallo controlado")));
                }

                procesados.Add(item);
                return Task.FromResult(Resultado.Exito());
            },
            _ =>
            {
                respaldoEjecutado++;
                return Task.FromResult(Resultado.Exito());
            },
            TestContext.Current.CancellationToken);

        Assert.True(r1.EsExito);
        Assert.Equal("COMPLETADO_CON_ERRORES", r1.Valor.EstadoFinal);
        Assert.True(r1.Valor.RespaldoVerificado);
        Assert.Equal(1, respaldoEjecutado);
        Assert.Equal(2, r1.Valor.RegistrosProcesados);
        Assert.Equal(1, r1.Valor.RegistrosFallidos);
        Assert.Single(r1.Valor.Errores);

        // Reintento completo sin fallos -> COMPLETADO; nueva corrida del mismo día no duplica
        var r2 = await planificador.EjecutarLote(
            "DEVENGO_INTERES",
            new DateOnly(2026, 11, 26),
            ["CTA-1"],
            x => x,
            (_, _) => Task.FromResult(Resultado.Exito()),
            ct: TestContext.Current.CancellationToken);
        Assert.True(r2.EsExito);
        Assert.Equal("COMPLETADO", r2.Valor.EstadoFinal);
        Assert.Equal(1, r2.Valor.Reintentos);

        var r3 = await planificador.EjecutarLote(
            "DEVENGO_INTERES",
            new DateOnly(2026, 11, 26),
            ["CTA-1"],
            x => x,
            (_, _) => throw new InvalidOperationException("No debe volver a ejecutarse"),
            ct: TestContext.Current.CancellationToken);
        Assert.True(r3.EsExito);
        Assert.True(r3.Valor.YaEstabaCompletada);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_ejecucion_proceso WHERE proceso_codigo = 'DEVENGO_INTERES';"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-86/CA-6")]
    public async Task EjecutarCierreDiario_CierraYAbreSiguienteFechaAtomicamente()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO reg_fecha_operativa(fecha_operativa_id,fecha_negocio,estado,abierta_en,abierta_por)
                VALUES(@id,'2026-11-26','ABIERTA','2026-11-26T08:00:00.000Z',@sys);
                """,
                new { id = Guid.CreateVersion7(), sys = SesionActual.UsuarioSistemaId });
        }

        var planificador = CrearPlanificador();
        var r = await planificador.EjecutarCierreDiario(
            new DateOnly(2026, 11, 26),
            _ => Task.FromResult(Resultado.Exito()),
            _ => Task.FromResult(Resultado.Exito()),
            TestContext.Current.CancellationToken);

        Assert.True(r.EsExito, r.EsFallo ? r.Error.Mensaje : null);
        Assert.Equal("COMPLETADO", r.Valor.EstadoFinal);

        using (var cn = AbrirConexion())
        {
            Assert.Equal("CERRADA", cn.ExecuteScalar<string>("SELECT estado FROM reg_fecha_operativa WHERE fecha_negocio = '2026-11-26';"));
            Assert.Equal("ABIERTA", cn.ExecuteScalar<string>("SELECT estado FROM reg_fecha_operativa WHERE fecha_negocio = '2026-11-27';"));
        }
    }

    [Fact]
    [Trait("Categoria", "Carga")]
    [Trait("Criterio", "SCRUM-86/CA-5")]
    public async Task EjecutarLote_CincoMilSocios_CompletaEnMenosDeCincoMinutos()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        var planificador = CrearPlanificador();
        var socios = Enumerable.Range(1, 5_000).Select(i => $"SOC-{i:D5}").ToArray();
        var cronometro = System.Diagnostics.Stopwatch.StartNew();

        var r = await planificador.EjecutarLote(
            "CIERRE_CARGA_5000",
            new DateOnly(2026, 11, 26),
            socios,
            x => x,
            (_, _) => Task.FromResult(Resultado.Exito()),
            _ => Task.FromResult(Resultado.Exito()),
            TestContext.Current.CancellationToken);

        cronometro.Stop();
        Assert.True(r.EsExito, r.EsFallo ? r.Error.Mensaje : null);
        Assert.Equal("COMPLETADO", r.Valor.EstadoFinal);
        Assert.Equal(5_000, r.Valor.RegistrosProcesados);
        Assert.True(cronometro.Elapsed < TimeSpan.FromMinutes(5), $"Duración excedida: {cronometro.Elapsed}");
    }

    [Fact]
    public async Task ReclamoConcurrente_NoProcesaDosVecesLaMismaFecha()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();
        var planificador = CrearPlanificador();
        var fecha = new DateOnly(2026, 11, 26);
        var veces = 0;
        var primero = await planificador.EjecutarLote<string>("DEVENGO_INTERES", fecha, ["cuenta"], x => x,
            async (_, token) =>
            {
                var segundo = await planificador.EjecutarLote<string>("DEVENGO_INTERES", fecha, ["cuenta"], x => x,
                    (_, _) => { veces++; return Task.FromResult(Resultado.Exito()); }, ct: token);
                Assert.True(segundo.EsFallo);
                Assert.Equal("E-PROCESO-EN-CURSO", segundo.Error.Codigo);
                return Resultado.Exito();
            }, ct: TestContext.Current.CancellationToken);
        Assert.True(primero.EsExito);
        Assert.Empty(primero.Valor.Errores);
        Assert.Equal(0, veces);
    }

    [Fact]
    public async Task CancelacionDeRespaldo_DejaElLoteReintentable()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();
        var planificador = CrearPlanificador();
        var fecha = new DateOnly(2026, 11, 26);
        var ct = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<OperationCanceledException>(() => planificador.EjecutarLote<string>(
            "DEVENGO_INTERES", fecha, [], x => x, (_, _) => Task.FromResult(Resultado.Exito()),
            _ => throw new OperationCanceledException(), ct));
        using var cn = AbrirConexion();
        Assert.Equal("FALLIDO", await cn.QuerySingleAsync<string>("SELECT estado FROM aud_ejecucion_proceso WHERE proceso_codigo = 'DEVENGO_INTERES';"));
        var siguiente = await planificador.EjecutarLote<string>("DEVENGO_INTERES", fecha, [], x => x,
            (_, _) => Task.FromResult(Resultado.Exito()), ct: ct);
        Assert.True(siguiente.EsExito);
        Assert.Equal(1, siguiente.Valor.Reintentos);
    }

    [Fact]
    public async Task InterrupcionEnElementoTresDeCinco_ReanudaDesdeElTerceroSinReprocesarAnteriores()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var sesion = new SesionActual().AmbitoSistema();

        var planificador = CrearPlanificador();
        var fecha = new DateOnly(2026, 11, 26);
        var elementos = new[] { "E-1", "E-2", "E-3", "E-4", "E-5" };
        var procesados = new List<string>();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<OperationCanceledException>(() => planificador.EjecutarLote(
            "LOTE_REANUDABLE",
            fecha,
            elementos,
            static x => x,
            (item, _) =>
            {
                if (item == "E-3")
                {
                    throw new OperationCanceledException("Corte simulado en elemento 3");
                }

                procesados.Add(item);
                return Task.FromResult(Resultado.Exito());
            },
            ct: ct));

        Assert.Equal(["E-1", "E-2"], procesados);

        var reintento = await planificador.EjecutarLote(
            "LOTE_REANUDABLE",
            fecha,
            elementos,
            static x => x,
            (item, _) =>
            {
                procesados.Add(item);
                return Task.FromResult(Resultado.Exito());
            },
            ct: ct);

        Assert.True(reintento.EsExito, reintento.EsFallo ? reintento.Error.Mensaje : null);
        Assert.Equal("COMPLETADO", reintento.Valor.EstadoFinal);
        Assert.Equal(["E-1", "E-2", "E-3", "E-4", "E-5"], procesados);
    }

    private PlanificadorProcesos CrearPlanificador()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 23, 0, 0, TimeSpan.Zero));
        return new PlanificadorProcesos(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new RegistroEjecuciones(),
            new SesionActual(),
            reloj);
    }
}
