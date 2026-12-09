using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D10;

[Trait("Historia", "SCRUM-146")]
[Trait("Modulo", "D10")]
public sealed class ServicioConsultarReportesContablesBasicosPruebas : BaseDePrueba
{
    private const string UsuarioSistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
    private const string CuentaEfectivoId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string CuentaIngresosInteresId = "6fb67619-b9f8-59ff-b3be-4bbb614cfb8f";
    private const string CuentaGastosAhorroId = "475ef03f-d9b9-5593-b891-4d4f2abbc0d6";
    private const string CuentaResultadoEjercicioId = "56123167-971d-5f56-9e3b-2235842f2ae6";

    [Fact]
    [Trait("Criterio", "SCRUM-146/CA-1")]
    [Trait("Criterio", "SCRUM-146/CA-4")]
    [Trait("Criterio", "SCRUM-146/CA-5")]
    public async Task FlujoPrincipal_ReportesBasicosAlCorteExcluyeCierreEnResultadosSinEscribirBD()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        SembrarAsientosConCierre();
        using var exportador = new ExportadorReporte();
        var servicio = CrearServicio(new DateOnly(2026, 3, 31), exportador);

        // Balance general al corte
        var bg1 = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.BalanceGeneral,
                new DateOnly(2026, 3, 31),
                FormatoExportacion: FormatoSalida.Pdf),
            TestContext.Current.CancellationToken);
        Assert.False(bg1.EsFallo, bg1.EsFallo ? bg1.Error?.Mensaje : null);
        Assert.True(bg1.Datos!.Cuadra);
        Assert.True(bg1.Datos.EsPreliminar);
        Assert.Contains("Representante legal", bg1.Datos.LineasFirmaManual);
        Assert.Contains("Contador", bg1.Datos.LineasFirmaManual);
        Assert.NotNull(bg1.Datos.ArchivoExportado);

        // CA-4: Idempotencia de consulta de solo lectura
        var bg2 = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.BalanceGeneral,
                new DateOnly(2026, 3, 31)),
            TestContext.Current.CancellationToken);
        Assert.False(bg2.EsFallo);
        Assert.Equal(bg1.Datos.Tabla.Filas.Count, bg2.Datos!.Tabla.Filas.Count);

        // Estado de resultados excluyendo asientos tipo='CIERRE'
        var er = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.EstadoResultados,
                new DateOnly(2026, 3, 31)),
            TestContext.Current.CancellationToken);
        Assert.False(er.EsFallo, er.EsFallo ? er.Error?.Mensaje : null);
        var filaResultado = Assert.Single(er.Datos!.Tabla.Filas, static f =>
            string.Equals(f["codigo"]?.ToString(), "RESULTADO", StringComparison.Ordinal));
        // Ingresos 100_000 - Gastos 25_000 = 75_000 centavos (el asiento CIERRE de 75_000 se excluye)
        Assert.Equal(Dinero.DeCentavos(75_000), filaResultado["saldo"]);

        // Balance de comprobación y Mayor general
        var bc = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.BalanceComprobacion,
                new DateOnly(2026, 3, 31)),
            TestContext.Current.CancellationToken);
        Assert.False(bc.EsFallo, bc.EsFallo ? bc.Error?.Mensaje : null);
        Assert.True(bc.Datos!.Cuadra);

        var mg = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.MayorGeneral,
                new DateOnly(2026, 3, 31),
                FechaDesde: new DateOnly(2026, 3, 1),
                CuentaContableId: Guid.Parse(CuentaEfectivoId)),
            TestContext.Current.CancellationToken);
        Assert.False(mg.EsFallo, mg.EsFallo ? mg.Error?.Mensaje : null);
        Assert.NotEmpty(mg.Datos!.Tabla.Filas);

        // CA-4 y CA-5: cero filas escritas y bitácora intacta
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM rep_reporte_emitido;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-146/CA-2")]
    public async Task Flujo1a_FechaCorteFuturaEsRechazada()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        using var exportador = new ExportadorReporte();
        var servicio = CrearServicio(new DateOnly(2026, 3, 31), exportador);

        var res = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.BalanceGeneral,
                new DateOnly(2026, 4, 1)),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-REP-FECHA-FUTURA", res.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-146/CA-3")]
    public async Task Flujo3a_ReporteDescuadradoBloqueaPresentacionYExportacion()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        using var exportador = new ExportadorReporte();
        var servicio = CrearServicio(new DateOnly(2026, 3, 31), exportador);

        var tablaDescuadrada = new TablaReporte(
            "Balance General",
            new DateOnly(2026, 3, 31),
            EsPreliminar: true,
            [new ColumnaReporte("codigo", "Código"), new ColumnaReporte("nivel", "Nivel"), new ColumnaReporte("saldo", "Saldo")],
            [
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["codigo"] = "1", ["nivel"] = 1, ["saldo"] = Dinero.DeCentavos(100_000) },
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["codigo"] = "2", ["nivel"] = 1, ["saldo"] = Dinero.DeCentavos(40_000) },
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["codigo"] = "3", ["nivel"] = 1, ["saldo"] = Dinero.DeCentavos(10_000) },
            ]);

        var res = await servicio.PresentarReporte(
            TipoReporteContableBasico.BalanceGeneral,
            tablaDescuadrada,
            FormatoSalida.Pdf,
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-REP-NO-CUADRA", res.Error.Codigo);
    }

    private ServicioConsultarReportesContablesBasicos CrearServicio(DateOnly fechaHoy, IExportadorReporte exportador)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(fechaHoy.ToDateTime(new TimeOnly(18, 0)), TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        var consultasContables = new ConsultasContables(consultaSql);
        return new ServicioConsultarReportesContablesBasicos(
            consultasContables,
            exportador,
            uow,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            reloj);
    }

    private void SembrarAsientosConCierre()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var a1 = Guid.CreateVersion7();
        var a2 = Guid.CreateVersion7();
        var aCierre = Guid.CreateVersion7();
        var hash = new string('b', 64);

        cn.Execute(
            """
            INSERT INTO con_ejercicio(ejercicio_id, anio, estado) VALUES(@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id, ejercicio_id, mes, estado)
            VALUES(@periodoId, @ejercicioId, 3, 'ABIERTO');

            -- Asiento 1: Ingreso por intereses 1000.00 (100_000 centavos)
            INSERT INTO con_asiento_contable(
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro)
            VALUES(@a1, 'ASI-D107-001', @periodoId, '2026-03-10', 'DIARIO', 'AUTOMATICO', 'Cobro de intereses',
                100000, 100000, 'BORRADOR', @sistema, NULL, @hash);
            INSERT INTO con_asiento_detalle(detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES(@d1, @a1, @cEfectivo, 100000, 0),
                  (@d2, @a1, @cIngresos, 0, 100000);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sistema WHERE asiento_id = @a1;

            -- Asiento 2: Gasto de intereses 250.00 (25_000 centavos)
            INSERT INTO con_asiento_contable(
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro)
            VALUES(@a2, 'ASI-D107-002', @periodoId, '2026-03-20', 'DIARIO', 'AUTOMATICO', 'Pago de intereses ahorro',
                25000, 25000, 'BORRADOR', @sistema, NULL, @hash);
            INSERT INTO con_asiento_detalle(detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES(@d3, @a2, @cGastos, 25000, 0),
                  (@d4, @a2, @cEfectivo, 0, 25000);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sistema WHERE asiento_id = @a2;

            -- Asiento 3 (CIERRE): cierra ingresos/gastos contra patrimonio 3603 (debe excluirse del Estado de Resultados)
            INSERT INTO con_asiento_contable(
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro)
            VALUES(@aCierre, 'ASI-D107-CIERRE', @periodoId, '2026-03-31', 'CIERRE', 'AUTOMATICO', 'Cierre de cuentas de resultado',
                100000, 100000, 'BORRADOR', @sistema, NULL, @hash);
            INSERT INTO con_asiento_detalle(detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES(@d5, @aCierre, @cIngresos, 100000, 0),
                  (@d6, @aCierre, @cGastos, 0, 25000),
                  (@d7, @aCierre, @cResultado, 0, 75000);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sistema WHERE asiento_id = @aCierre;
            """,
            new
            {
                ejercicioId,
                periodoId,
                a1,
                a2,
                aCierre,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                d3 = Guid.CreateVersion7(),
                d4 = Guid.CreateVersion7(),
                d5 = Guid.CreateVersion7(),
                d6 = Guid.CreateVersion7(),
                d7 = Guid.CreateVersion7(),
                sistema = UsuarioSistemaId,
                cEfectivo = CuentaEfectivoId,
                cIngresos = CuentaIngresosInteresId,
                cGastos = CuentaGastosAhorroId,
                cResultado = CuentaResultadoEjercicioId,
                hash,
            });
    }
}
