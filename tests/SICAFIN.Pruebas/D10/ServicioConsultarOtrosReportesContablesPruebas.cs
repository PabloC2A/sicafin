using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Reportes;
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

[Trait("Historia", "SCRUM-58")]
[Trait("Modulo", "D10")]
public sealed class ServicioConsultarOtrosReportesContablesPruebas : BaseDePrueba
{
    private const string UsuarioSistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
    private const string CuentaEfectivoId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string CuentaDepositosAhorroId = "27b70578-b359-529a-ba71-b7841e92c041";

    [Fact]
    [Trait("Criterio", "SCRUM-58/CA-1")]
    [Trait("Criterio", "SCRUM-58/CA-2")]
    [Trait("Criterio", "SCRUM-58/CA-3")]
    public async Task FlujoPrincipal_ConsultaOtrosReportesYExportaSinGuardarConBitacoraIntegra()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        var ejercicioId = SembrarMovimientoAprobado();
        using var exportador = new ExportadorReporte();
        var servicio = CrearServicio(exportador);

        var solDiario = new ConsultarOtroReporteContableSolicitud(
            TipoOtroReporteContable.DiarioGeneral,
            FechaDesde: new DateOnly(2026, 3, 1),
            FechaCorte: new DateOnly(2026, 3, 31),
            FormatoExportacion: FormatoSalida.Pdf);

        var res1 = await servicio.ConsultarReporte(solDiario, TestContext.Current.CancellationToken);
        Assert.False(res1.EsFallo, res1.EsFallo ? res1.Error?.Mensaje : null);
        Assert.NotNull(res1.Datos);
        Assert.True(res1.Datos.Tabla.Filas.Count >= 2);
        Assert.NotNull(res1.Datos.ArchivoExportado);
        Assert.True(res1.Datos.ArchivoExportado.Contenido.Length > 0);

        // CA-2: Consulta repetida determinista y sin duplicar registros en base
        var res2 = await servicio.ConsultarReporte(solDiario, TestContext.Current.CancellationToken);
        Assert.False(res2.EsFallo);
        Assert.Equal(res1.Datos.Tabla.Filas.Count, res2.Datos!.Tabla.Filas.Count);

        // Plan de cuentas y saldos al corte
        var resPlan = await servicio.ConsultarReporte(
            new ConsultarOtroReporteContableSolicitud(TipoOtroReporteContable.PlanDeCuentas),
            TestContext.Current.CancellationToken);
        Assert.False(resPlan.EsFallo, resPlan.EsFallo ? resPlan.Error?.Mensaje : null);
        Assert.NotEmpty(resPlan.Datos!.Tabla.Filas);

        var resSaldos = await servicio.ConsultarReporte(
            new ConsultarOtroReporteContableSolicitud(
                TipoOtroReporteContable.SaldosAlCorte,
                FechaCorte: new DateOnly(2026, 3, 31),
                GruposContables: ["1", "2"]),
            TestContext.Current.CancellationToken);
        Assert.False(resSaldos.EsFallo, resSaldos.EsFallo ? resSaldos.Error?.Mensaje : null);

        var resPresupuesto = await servicio.ConsultarReporte(
            new ConsultarOtroReporteContableSolicitud(
                TipoOtroReporteContable.PresupuestoContraReal,
                EjercicioId: ejercicioId),
            TestContext.Current.CancellationToken);
        Assert.False(resPresupuesto.EsFallo, resPresupuesto.EsFallo ? resPresupuesto.Error?.Mensaje : null);

        // CA-1: No se guarda ningún registro en rep_reporte_emitido ni en aud_comando_procesado
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM rep_reporte_emitido;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado;"));

        // CA-3: Bitácora encadenada intacta
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioConsultarOtrosReportesContables CrearServicio(IExportadorReporte exportador)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 3, 31, 18, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        var consultasContables = new ConsultasContables(consultaSql);
        return new ServicioConsultarOtrosReportesContables(
            consultasContables,
            exportador,
            uow,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            reloj);
    }

    private Guid SembrarMovimientoAprobado()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();
        var d1 = Guid.CreateVersion7();
        var d2 = Guid.CreateVersion7();
        var hash = new string('a', 64);

        cn.Execute(
            """
            INSERT INTO con_ejercicio(ejercicio_id, anio, estado)
            VALUES(@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id, ejercicio_id, mes, estado)
            VALUES(@periodoId, @ejercicioId, 3, 'ABIERTO');
            INSERT INTO con_asiento_contable(
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro)
            VALUES(
                @asientoId, 'ASI-D101-001', @periodoId, '2026-03-15', 'DIARIO', 'AUTOMATICO',
                'Captacion de ahorro en efectivo', 50000, 50000, 'BORRADOR', @sistema, NULL, @hash);
            INSERT INTO con_asiento_detalle(detalle_id, asiento_id, cuenta_contable_id, debe, haber, referencia)
            VALUES(@d1, @asientoId, @cEfectivo, 50000, 0, 'REF-1'),
                  (@d2, @asientoId, @cAhorro, 0, 50000, 'REF-1');
            UPDATE con_asiento_contable
            SET estado = 'APROBADO', aprobado_por = @sistema
            WHERE asiento_id = @asientoId;
            """,
            new
            {
                ejercicioId,
                periodoId,
                asientoId,
                d1,
                d2,
                sistema = UsuarioSistemaId,
                cEfectivo = CuentaEfectivoId,
                cAhorro = CuentaDepositosAhorroId,
                hash,
            });

        return ejercicioId;
    }
}
