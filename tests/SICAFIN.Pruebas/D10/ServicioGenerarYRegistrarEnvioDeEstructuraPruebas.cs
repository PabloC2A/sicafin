using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Reportes;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ReportesEIndicadores;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D10;

[Trait("Historia", "SCRUM-92")]
[Trait("Modulo", "D10")]
public sealed class ServicioGenerarYRegistrarEnvioDeEstructuraPruebas : BaseDePrueba
{
    private const string UsuarioSistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
    private const string CuentaEfectivoId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string CuentaDepositosAhorroId = "27b70578-b359-529a-ba71-b7841e92c041";
    private static readonly Guid ReglaCuadreD01Id = Guid.Parse("9a864465-22d0-58fd-82ec-7571815a7b0c");

    [Fact]
    [Trait("Criterio", "SCRUM-92/CA-1")]
    [Trait("Criterio", "SCRUM-92/CA-2")]
    [Trait("Criterio", "SCRUM-92/CA-3")]
    [Trait("Criterio", "SCRUM-92/CA-4")]
    [Trait("Criterio", "SCRUM-92/CA-5")]
    [Trait("Criterio", "SCRUM-92/CA-6")]
    [Trait("Criterio", "SCRUM-92/CA-7")]
    [Trait("Criterio", "SCRUM-92/CA-8")]
    [Trait("Criterio", "SCRUM-92/CA-9")]
    public async Task FlujoCompleto_GeneraCuadraValidaDependenciaRegistraEnvioManualYAcuse()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        var periodoId = SembrarPeriodoCerradoCuadrado();
        var servicio = CrearServicio();

        // CA-5 (Dominio): ecuación contable descuadrada bloquea generación B11
        var descuadreDominio = ValidadorCuadreContable.ValidarEcuacionBalance(100_000, 60_000, 20_000, 0);
        Assert.True(descuadreDominio.EsFallo);
        Assert.Equal("E-REP-NO-CUADRA", descuadreDominio.Error.Codigo);

        // CA-2: D01 con diferencia de cuadre NO valida y reporta diferencias
        var d01Descuadrado = await servicio.PrepararEstructura(
            new PrepararEstructuraComando(
                Guid.CreateVersion7(),
                periodoId,
                "D01",
                ValoresReportadosPorRegla: new Dictionary<Guid, long> { [ReglaCuadreD01Id] = 99_999L }),
            TestContext.Current.CancellationToken);
        Assert.False(d01Descuadrado.EsFallo, d01Descuadrado.EsFallo ? d01Descuadrado.Error?.Mensaje : null);
        Assert.False(d01Descuadrado.Datos!.Validado);
        Assert.Equal("GENERADO", d01Descuadrado.Datos.Estado);
        Assert.NotEmpty(d01Descuadrado.Datos.Diferencias);
        Assert.Null(d01Descuadrado.Datos.NombreArchivo);

        // CA-3: D01 cuadrado pero sin B11 aceptado no puede enviarse (E-REP-007)
        var d01Cuadrado = await servicio.PrepararEstructura(
            new PrepararEstructuraComando(
                Guid.CreateVersion7(),
                periodoId,
                "D01",
                ValoresReportadosPorRegla: new Dictionary<Guid, long> { [ReglaCuadreD01Id] = 50_000L }),
            TestContext.Current.CancellationToken);
        Assert.False(d01Cuadrado.EsFallo, d01Cuadrado.EsFallo ? d01Cuadrado.Error?.Mensaje : null);
        Assert.True(d01Cuadrado.Datos!.Validado);

        var envioSinB11 = await servicio.RegistrarEnvio(
            new RegistrarEnvioEstructuraComando(Guid.CreateVersion7(), d01Cuadrado.Datos.ReporteEmitidoId),
            TestContext.Current.CancellationToken);
        Assert.True(envioSinB11.EsFallo);
        Assert.Equal("E-REP-007", envioSinB11.Error.Codigo);

        // CA-1 & CA-6: Genera B11 localmente (cero conexión SEPS), cuadra, valida, envía y registra acuse ACEPTADO
        var cmdB11 = Guid.CreateVersion7();
        var b11 = await servicio.PrepararEstructura(
            new PrepararEstructuraComando(cmdB11, periodoId, "B11"),
            TestContext.Current.CancellationToken);
        Assert.False(b11.EsFallo, b11.EsFallo ? b11.Error?.Mensaje : null);
        Assert.True(b11.Datos!.Validado);
        Assert.Equal("VALIDADO", b11.Datos.Estado);
        Assert.NotNull(b11.Datos.NombreArchivo);
        Assert.NotNull(b11.Datos.HuellaSha256);
        Assert.NotNull(b11.Datos.FechaLimite);

        // CA-8: Idempotencia
        var b11Repetido = await servicio.PrepararEstructura(
            new PrepararEstructuraComando(cmdB11, periodoId, "B11"),
            TestContext.Current.CancellationToken);
        Assert.False(b11Repetido.EsFallo);
        Assert.Equal(b11.Datos.ReporteEmitidoId, b11Repetido.Datos!.ReporteEmitidoId);

        var envioB11 = await servicio.RegistrarEnvio(
            new RegistrarEnvioEstructuraComando(Guid.CreateVersion7(), b11.Datos.ReporteEmitidoId),
            TestContext.Current.CancellationToken);
        Assert.False(envioB11.EsFallo, envioB11.EsFallo ? envioB11.Error?.Mensaje : null);
        Assert.Equal("ENVIADO", envioB11.Datos!.EstadoEmision);

        var acuseB11 = await servicio.RegistrarAcuse(
            new RegistrarAcuseEstructuraComando(Guid.CreateVersion7(), b11.Datos.ReporteEmitidoId, Aceptado: true, "ACUSE-SEPS-B11-001"),
            TestContext.Current.CancellationToken);
        Assert.False(acuseB11.EsFallo, acuseB11.EsFallo ? acuseB11.Error?.Mensaje : null);
        Assert.Equal("ACEPTADO", acuseB11.Datos!.EstadoEmision);
        Assert.Equal("B11_VALIDADO", acuseB11.Datos.EstadoPeriodoContable);

        // Ahora D01 SÍ puede enviarse porque B11 está ACEPTADO en el mismo corte
        var envioD01 = await servicio.RegistrarEnvio(
            new RegistrarEnvioEstructuraComando(Guid.CreateVersion7(), d01Cuadrado.Datos.ReporteEmitidoId),
            TestContext.Current.CancellationToken);
        Assert.False(envioD01.EsFallo, envioD01.EsFallo ? envioD01.Error?.Mensaje : null);
        Assert.Equal("ENVIADO", envioD01.Datos!.EstadoEmision);

        // CA-4: Rechazo del portal + rectificación con versión 2 (marca versión 1 como REEMPLAZADO)
        var acuseRechazado = await servicio.RegistrarAcuse(
            new RegistrarAcuseEstructuraComando(Guid.CreateVersion7(), d01Cuadrado.Datos.ReporteEmitidoId, Aceptado: false, "RECHAZO-SEPS-D01-01"),
            TestContext.Current.CancellationToken);
        Assert.False(acuseRechazado.EsFallo);
        Assert.Equal("RECHAZADO", acuseRechazado.Datos!.EstadoEmision);

        var d01V2 = await servicio.PrepararEstructura(
            new PrepararEstructuraComando(
                Guid.CreateVersion7(),
                periodoId,
                "D01",
                ReemplazaEmisionId: d01Cuadrado.Datos.ReporteEmitidoId,
                ValoresReportadosPorRegla: new Dictionary<Guid, long> { [ReglaCuadreD01Id] = 50_000L }),
            TestContext.Current.CancellationToken);
        Assert.False(d01V2.EsFallo, d01V2.EsFallo ? d01V2.Error?.Mensaje : null);
        Assert.Equal(2, d01V2.Datos!.Version);

        using var cn = AbrirConexion();
        Assert.Equal("REEMPLAZADO", cn.ExecuteScalar<string>(
            "SELECT estado FROM rep_reporte_emitido WHERE reporte_emitido_id = @id;",
            new { id = d01Cuadrado.Datos.ReporteEmitidoId }));

        // CA-9: Bitácora encadenada intacta
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioGenerarYRegistrarEnvioDeEstructura CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 4, 5, 16, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        return new ServicioGenerarYRegistrarEnvioDeEstructura(
            ejecutor,
            new ReportesEIndicadoresRepositorio(),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            reloj);
    }

    private Guid SembrarPeriodoCerradoCuadrado()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();
        var hash = new string('d', 64);

        cn.Execute(
            """
            INSERT INTO con_ejercicio(ejercicio_id, anio, estado) VALUES(@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id, ejercicio_id, mes, estado)
            VALUES(@periodoId, @ejercicioId, 3, 'ABIERTO');

            INSERT INTO con_asiento_contable(
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro)
            VALUES(@asientoId, 'ASI-D104-001', @periodoId, '2026-03-18', 'DIARIO', 'AUTOMATICO',
                'Captacion de ahorros al cierre', 50000, 50000, 'BORRADOR', @sistema, NULL, @hash);
            INSERT INTO con_asiento_detalle(detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES(@d1, @asientoId, @cEfectivo, 50000, 0),
                  (@d2, @asientoId, @cAhorro, 0, 50000);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sistema WHERE asiento_id = @asientoId;

            UPDATE con_periodo_contable
            SET estado = 'CERRADO', cerrado_por = @sistema, fecha_cierre = '2026-03-31T23:55:00.000Z'
            WHERE periodo_contable_id = @periodoId;
            """,
            new
            {
                ejercicioId,
                periodoId,
                asientoId,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                sistema = UsuarioSistemaId,
                cEfectivo = CuentaEfectivoId,
                cAhorro = CuentaDepositosAhorroId,
                hash,
            });

        return periodoId;
    }
}
