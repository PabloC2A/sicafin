using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Reportes;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Historia", "SCRUM-93")]
[Trait("Modulo", "Reportes")]
public sealed class ServicioEmitirEstadosFinancierosPruebas : BaseDePrueba
{
    private const string UsuarioSistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
    private const string CuentaEfectivoId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string CuentaDepositosAhorroId = "27b70578-b359-529a-ba71-b7841e92c041";
    private const string CuentaIngresosInteresId = "6fb67619-b9f8-59ff-b3be-4bbb614cfb8f";
    private const string CuentaReservaLegalId = "7b95d1a0-50b0-527c-8860-a9a1f2df85d7";

    [Fact]
    [Trait("Criterio", "SCRUM-93/CA-1")]
    [Trait("Criterio", "SCRUM-93/CA-2")]
    [Trait("Criterio", "SCRUM-93/CA-3")]
    [Trait("Criterio", "SCRUM-93/CA-4")]
    [Trait("Criterio", "SCRUM-93/CA-5")]
    [Trait("Criterio", "SCRUM-93/CA-6")]
    [Trait("Criterio", "SCRUM-93/CA-7")]
    public async Task FlujoCompleto_EmiteCincoEstadosFirmaInmutableReemplazaYValidaDisparadores()
    {
        using var sesion = new SesionActual().AmbitoSistema();
        var esc = SembrarPeriodoCerradoYFirmantes();
        var servicio = CrearServicio();

        // Rechaza tipos excluidos en V1 (BALANCE_SOCIAL, APORTES)
        var excluido = await servicio.EmitirEstado(
            new EmitirEstadoFinancieroComando(Guid.CreateVersion7(), esc.PeriodoCerradoId, "BALANCE_SOCIAL"),
            TestContext.Current.CancellationToken);
        Assert.True(excluido.EsFallo);
        Assert.Equal("E-REP-TIPO-ESTADO", excluido.Error.Codigo);

        // Emite el juego completo de los 5 EEFF NIIF/SEPS
        var cmdJuego = Guid.CreateVersion7();
        var juego = await servicio.EmitirJuegoCompleto(
            new EmitirJuegoEstadosFinancierosComando(cmdJuego, esc.PeriodoCerradoId),
            TestContext.Current.CancellationToken);
        Assert.False(juego.EsFallo, juego.EsFallo ? juego.Error?.Mensaje : null);
        Assert.Equal(5, juego.Datos!.Estados.Count);

        // Idempotencia
        var juegoRepetido = await servicio.EmitirJuegoCompleto(
            new EmitirJuegoEstadosFinancierosComando(cmdJuego, esc.PeriodoCerradoId),
            TestContext.Current.CancellationToken);
        Assert.False(juegoRepetido.EsFallo);
        Assert.Equal(juego.Datos.Estados[0].ReporteEmitidoId, juegoRepetido.Datos!.Estados[0].ReporteEmitidoId);

        var situacion = Assert.Single(juego.Datos.Estados, static e => e.TipoEstado == "SITUACION_FINANCIERA");
        Assert.Equal("VALIDADO", situacion.Estado);
        Assert.Equal(4, situacion.CantidadLineas);
        var lineaResultado = Assert.Single(
            situacion.Lineas,
            static l => l.CuentaContableId == Guid.Parse("56123167-971d-5f56-9e3b-2235842f2ae6"));
        Assert.Equal(20_000L, lineaResultado.ValorCentavos);

        // Misma persona como contador y representante legal es rechazada con E-REP-003
        var mismaPersona = await servicio.Firmar(
            new FirmarEstadoFinancieroComando(
                Guid.CreateVersion7(),
                situacion.ReporteEmitidoId,
                esc.DignatarioRepresentanteDistintoId,
                ContadorUsuarioId: esc.UsuarioMismaPersonaRepresentanteId),
            TestContext.Current.CancellationToken);
        Assert.True(mismaPersona.EsFallo);
        Assert.Equal("E-REP-003", mismaPersona.Error.Codigo);

        // &: Firma válida con personas distintas -> FIRMADO, no aprobado
        var firmado = await servicio.Firmar(
            new FirmarEstadoFinancieroComando(
                Guid.CreateVersion7(),
                situacion.ReporteEmitidoId,
                esc.DignatarioRepresentanteDistintoId),
            TestContext.Current.CancellationToken);
        Assert.False(firmado.EsFallo, firmado.EsFallo ? firmado.Error?.Mensaje : null);
        Assert.Equal("FIRMADO", firmado.Datos!.Estado);
        Assert.False(firmado.Datos.AprobadoPorAsamblea);

        // Re-firmar una emisión firmada falla con E-REP-005
        var refirmar = await servicio.Firmar(
            new FirmarEstadoFinancieroComando(
                Guid.CreateVersion7(),
                situacion.ReporteEmitidoId,
                esc.DignatarioRepresentanteDistintoId),
            TestContext.Current.CancellationToken);
        Assert.True(refirmar.EsFallo);
        Assert.Equal("E-REP-005", refirmar.Error.Codigo);

        // Reemplazar un estado firmado crea versión 2 y marca versión 1 como REEMPLAZADO
        var reemplazo = await servicio.Reemplazar(
            new ReemplazarEstadoFinancieroComando(Guid.CreateVersion7(), situacion.ReporteEmitidoId),
            TestContext.Current.CancellationToken);
        Assert.False(reemplazo.EsFallo, reemplazo.EsFallo ? reemplazo.Error?.Mensaje : null);
        Assert.Equal(2, reemplazo.Datos!.Version);
        Assert.Equal(situacion.ReporteEmitidoId, reemplazo.Datos.ReemplazaEmisionId);

        using var cn = AbrirConexion();
        var estadoAnterior = cn.ExecuteScalar<string>(
            "SELECT estado FROM rep_reporte_emitido WHERE reporte_emitido_id = @id;",
            new { id = situacion.ReporteEmitidoId });
        Assert.Equal("REEMPLAZADO", estadoAnterior);

        // H-19: Un usuario autenticado sin permiso NO debe obtener el resultado persistido al reenviar el mismo ComandoId.
        var sesionSinPermisoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T12:00:00.000Z', '127.0.0.1', 'Pruebas', 'EXITO', @huella);
            """,
            new
            {
                usuarioId = esc.UsuarioMismaPersonaRepresentanteId.ToString("D"),
                sesionId = sesionSinPermisoId.ToString("D"),
                huella = new string('a', 64),
            });

        using (SesionActual.Establecer(esc.UsuarioMismaPersonaRepresentanteId, "rep.sinpermiso", sesionSinPermisoId, []))
        {
            var replaySinPermiso = await servicio.EmitirJuegoCompleto(
                new EmitirJuegoEstadosFinancierosComando(cmdJuego, esc.PeriodoCerradoId),
                TestContext.Current.CancellationToken);
            Assert.True(replaySinPermiso.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", replaySinPermiso.Error.Codigo);
            Assert.Null(replaySinPermiso.Datos);
        }

        // Líneas persistidas en rep_reporte_emitido_linea
        var totalLineas = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM rep_reporte_emitido_linea WHERE reporte_emitido_id = @id;",
            new { id = situacion.ReporteEmitidoId });
        Assert.Equal(situacion.CantidadLineas, totalLineas);

        // Bitácora encadenada intacta
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServicioEmitirEstadosFinancieros CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 4, 2, 14, 0, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        return new ServicioEmitirEstadosFinancieros(
            ejecutor,
            new ReportesEIndicadoresRepositorio(),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            reloj);
    }

    private (Guid PeriodoCerradoId, Guid DignatarioRepresentanteDistintoId, Guid UsuarioMismaPersonaRepresentanteId)
        SembrarPeriodoCerradoYFirmantes()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();
        var personaRep = Guid.CreateVersion7();
        var socioRep = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var digDistinto = Guid.CreateVersion7();
        var usuarioMismaPersona = Guid.CreateVersion7();
        var hash = new string('c', 64);

        cn.Execute(
            """
            INSERT INTO con_ejercicio(ejercicio_id, anio, estado) VALUES(@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable(periodo_contable_id, ejercicio_id, mes, estado)
            VALUES(@periodoId, @ejercicioId, 3, 'ABIERTO');

            INSERT INTO con_asiento_contable(
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro)
            VALUES(@asientoId, 'ASI-D103-001', @periodoId, '2026-03-15', 'DIARIO', 'AUTOMATICO',
                'Saldos de prueba para estados financieros', 150000, 150000, 'BORRADOR', @sistema, NULL, @hash);
            INSERT INTO con_asiento_detalle(detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES(@d1, @asientoId, @cEfectivo, 150000, 0),
                  (@d2, @asientoId, @cAhorro, 0, 80000),
                  (@d3, @asientoId, @cReserva, 0, 50000),
                  (@d4, @asientoId, @cIngresos, 0, 20000);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sistema WHERE asiento_id = @asientoId;

            UPDATE con_periodo_contable
            SET estado = 'CERRADO', cerrado_por = @sistema, fecha_cierre = '2026-03-31T23:55:00.000Z'
            WHERE periodo_contable_id = @periodoId;

            INSERT INTO per_persona(persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES(@personaRep, 'N', 'C', '1790001234', 'Elena', 'Representante',
                '1985-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'DIRECTIVO', 'FINANCIERO', 200000, 0, '2025-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES(@socioRep, @personaRep, 'SOC-D103-1', '2025-01-10', 'ACTIVO', 1);
            INSERT INTO gob_organo(organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES(@organoId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_dignatario(dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
            VALUES(@digDistinto, @organoId, @socioRep, 'REPRESENTANTE_LEGAL', 'PRINCIPAL', '2025-01-15');
            INSERT INTO aud_usuario(usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES(@usuarioMismaPersona, @personaRep, 'rep_mismo_d103',
                '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2025-01-15');
            """,
            new
            {
                ejercicioId,
                periodoId,
                asientoId,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                d3 = Guid.CreateVersion7(),
                d4 = Guid.CreateVersion7(),
                sistema = UsuarioSistemaId,
                cEfectivo = CuentaEfectivoId,
                cAhorro = CuentaDepositosAhorroId,
                cReserva = CuentaReservaLegalId,
                cIngresos = CuentaIngresosInteresId,
                personaRep,
                socioRep,
                organoId,
                digDistinto,
                usuarioMismaPersona,
                hash,
            });

        return (periodoId, digDistinto, usuarioMismaPersona);
    }
}
