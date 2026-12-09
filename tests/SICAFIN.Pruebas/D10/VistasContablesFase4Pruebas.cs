using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Dominio.CajaOperativa;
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

public sealed class VistasContablesFase4Pruebas : BaseDePrueba
{
    private const string UsuarioSistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
    private const string CuentaIngresosInteresId = "6fb67619-b9f8-59ff-b3be-4bbb614cfb8f";
    private const string CuentaGastosAhorroId = "475ef03f-d9b9-5593-b891-4d4f2abbc0d6";
    private const string CuentaResultadoEjercicioId = "56123167-971d-5f56-9e3b-2235842f2ae6";

    [Fact]
    public async Task MayorGeneral_FiltradoPorCuentaPadre_ExpandeAuxiliaresDescendientes()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var ct = TestContext.Current.CancellationToken;
        var padreId = Guid.CreateVersion7();
        var aux1Id = Guid.CreateVersion7();
        var aux2Id = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoFebId = Guid.CreateVersion7();
        var periodoMarId = Guid.CreateVersion7();

        using (var cn = AbrirConexion())
        {
            var grupo1Id = cn.ExecuteScalar<Guid>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '1' AND nivel = 1;");
            var sub11Id = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, naturaleza, movimiento, padre_id, reportable_seps, usada_por_caja, vigente_desde)
                VALUES
                  (@sub11Id, '1.1', 'Fondos Disponibles Puntos', 2, 'D', 0, @grupo1Id, 1, 1, '2026-01-01'),
                  (@padreId, '1.1.01', 'Caja General', 3, 'D', 0, @sub11Id, 1, 1, '2026-01-01'),
                  (@aux1Id,  '1.1.01.001', 'Caja Ventanilla 1', 4, 'D', 1, @padreId, 1, 1, '2026-01-01'),
                  (@aux2Id,  '1.1.01.002', 'Caja Ventanilla 2', 4, 'D', 1, @padreId, 1, 1, '2026-01-01');

                INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicioId, 2027, 'ABIERTO');
                INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
                VALUES
                  (@periodoFebId, @ejercicioId, 2, 'ABIERTO'),
                  (@periodoMarId, @ejercicioId, 3, 'ABIERTO');
                """,
                new { grupo1Id, sub11Id, padreId, aux1Id, aux2Id, ejercicioId, periodoFebId, periodoMarId });

            InsertarAsientoAprobado(cn, periodoFebId, "2027-02-20", "AS-F4-001", "DIARIO", aux1Id, Guid.Parse(CuentaIngresosInteresId), 50_000L);
            InsertarAsientoAprobado(cn, periodoMarId, "2027-03-05", "AS-F4-002", "DIARIO", aux1Id, Guid.Parse(CuentaIngresosInteresId), 20_000L);
            InsertarAsientoAprobado(cn, periodoMarId, "2027-03-10", "AS-F4-003", "DIARIO", aux2Id, Guid.Parse(CuentaIngresosInteresId), 30_000L);
        }

        using var sesion = new SesionActual().AmbitoSistema();
        using var exportador = new ExportadorReporte();
        var servicio = CrearServicio(new DateOnly(2027, 3, 31), exportador);

        var res = await servicio.ConsultarReporteBasico(
            new ConsultarReporteContableBasicoSolicitud(
                TipoReporteContableBasico.MayorGeneral,
                new DateOnly(2027, 3, 31),
                FechaDesde: new DateOnly(2027, 3, 1),
                CuentaContableId: padreId),
            ct);

        Assert.False(res.EsFallo, res.EsFallo ? res.Error?.Mensaje : null);
        var filas = res.Datos!.Tabla.Filas;
        Assert.Contains(filas, static f =>
            string.Equals(f["codigo"]?.ToString(), "1.1.01.001", StringComparison.Ordinal)
            && Equals(f["saldo"], Dinero.DeCentavos(70_000L)));
        Assert.Contains(filas, static f =>
            string.Equals(f["codigo"]?.ToString(), "1.1.01.002", StringComparison.Ordinal)
            && Equals(f["saldo"], Dinero.DeCentavos(30_000L)));
    }

    [Fact]
    public void FlujoEfectivoYPresupuesto_CodigosConPuntosYAsientoCierre_ClasificanYPreservanEjecutado()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var ejercicioId = Guid.CreateVersion7();
        var periodoMarId = Guid.CreateVersion7();
        var ctaEfectivoPuntos = Guid.CreateVersion7();
        var ctaInversionPuntos = Guid.CreateVersion7();
        var ctaFinanciamientoPuntos = Guid.CreateVersion7();

        using var cn = AbrirConexion();
        var grupo1Id = cn.ExecuteScalar<Guid>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '1' AND nivel = 1;");
        var grupo2Id = cn.ExecuteScalar<Guid>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '2' AND nivel = 1;");
        var sub11Id = Guid.CreateVersion7();
        var sub1101Id = Guid.CreateVersion7();
        var sub13Id = Guid.CreateVersion7();
        var sub1301Id = Guid.CreateVersion7();
        var sub26Id = Guid.CreateVersion7();
        var sub2601Id = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, naturaleza, movimiento, padre_id, reportable_seps, usada_por_caja, vigente_desde)
            VALUES
              (@sub11Id,                 '1.1',        'Fondos Puntos',         2, 'D', 0, @grupo1Id,  1, 1, '2026-01-01'),
              (@sub1101Id,               '1.1.01',     'Caja Grupo Puntos',     3, 'D', 0, @sub11Id,   1, 1, '2026-01-01'),
              (@ctaEfectivoPuntos,       '1.1.01.002', 'Caja Puntos',           4, 'D', 1, @sub1101Id, 1, 1, '2026-01-01'),
              (@sub13Id,                 '1.3',        'Inversiones Grupo',     2, 'D', 0, @grupo1Id,  1, 1, '2026-01-01'),
              (@sub1301Id,               '1.3.01',     'Inversiones Subgrupo',  3, 'D', 0, @sub13Id,   1, 1, '2026-01-01'),
              (@ctaInversionPuntos,      '1.3.01.001', 'Inversiones Puntos',    4, 'D', 1, @sub1301Id, 1, 1, '2026-01-01'),
              (@sub26Id,                 '2.6',        'Obligaciones Grupo',    2, 'A', 0, @grupo2Id,  1, 1, '2026-01-01'),
              (@sub2601Id,               '2.6.01',     'Obligaciones Subgrupo', 3, 'A', 0, @sub26Id,   1, 1, '2026-01-01'),
              (@ctaFinanciamientoPuntos, '2.6.01.001', 'Obligaciones Puntos',   4, 'A', 1, @sub2601Id, 1, 1, '2026-01-01');

            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicioId, 2028, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoMarId, @ejercicioId, 3, 'ABIERTO');
            """,
            new
            {
                grupo1Id,
                grupo2Id,
                sub11Id,
                sub1101Id,
                sub13Id,
                sub1301Id,
                sub26Id,
                sub2601Id,
                ejercicioId,
                periodoMarId,
                ctaEfectivoPuntos,
                ctaInversionPuntos,
                ctaFinanciamientoPuntos,
            });

        var actividades = cn.Query<(string Cuenta, string Actividad)>(
            """
            SELECT cuenta, actividad
            FROM v_con_flujo_efectivo
            WHERE periodo_contable_id = @periodoMarId
              AND cuenta IN ('1.1.01.002', '1.3.01.001', '2.6.01.001');
            """,
            new { periodoMarId }).ToDictionary(static x => x.Cuenta, static x => x.Actividad);

        Assert.Equal("EFECTIVO", actividades["1.1.01.002"]);
        Assert.Equal("INVERSION", actividades["1.3.01.001"]);
        Assert.Equal("FINANCIAMIENTO", actividades["2.6.01.001"]);

        var presupuestoId = Guid.CreateVersion7();
        var gastoId = Guid.Parse(CuentaGastosAhorroId);
        var resultadoId = Guid.Parse(CuentaResultadoEjercicioId);
        cn.Execute(
            """
            INSERT INTO con_presupuesto (presupuesto_id, ejercicio_id, mes, cuenta_contable_id, valor)
            VALUES (@presupuestoId, @ejercicioId, 3, @gastoId, 50000);
            """,
            new { presupuestoId, ejercicioId, gastoId });

        InsertarAsientoAprobado(cn, periodoMarId, "2028-03-15", "AS-F4-P1", "DIARIO", gastoId, ctaEfectivoPuntos, 12_000L);
        InsertarAsientoAprobado(cn, periodoMarId, "2028-03-31", "AS-F4-P2", "CIERRE", resultadoId, gastoId, 12_000L);

        var ejecutado = cn.ExecuteScalar<long>(
            """
            SELECT ejecutado
            FROM v_con_presupuesto_real
            WHERE ejercicio_id = @ejercicioId AND mes = 3 AND cuenta_contable_id = @gastoId;
            """,
            new { ejercicioId, gastoId });

        Assert.Equal(12_000L, ejecutado);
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

    private static void InsertarAsientoAprobado(
        System.Data.IDbConnection cn,
        Guid periodoId,
        string fecha,
        string numero,
        string tipo,
        Guid cuentaDebeId,
        Guid cuentaHaberId,
        long montoCentavos)
    {
        var asientoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, estado,
                elaborado_por, aprobado_por, total_debe, total_haber, hash_registro
            ) VALUES (
                @asientoId, @numero, @periodoId, @fecha, @tipo, 'AUTOMATICO', @numero, 'BORRADOR',
                @sys, NULL, @montoCentavos, @montoCentavos, @hash
            );
            INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES
              (@d1, @asientoId, @cuentaDebeId, @montoCentavos, 0),
              (@d2, @asientoId, @cuentaHaberId, 0, @montoCentavos);
            UPDATE con_asiento_contable
            SET estado = 'APROBADO', aprobado_por = @sys
            WHERE asiento_id = @asientoId;
            """,
            new
            {
                asientoId,
                numero,
                periodoId,
                fecha,
                tipo,
                sys = UsuarioSistemaId,
                montoCentavos,
                hash = new string('a', 64),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                cuentaDebeId,
                cuentaHaberId,
            });
    }
}
