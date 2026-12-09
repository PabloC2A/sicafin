using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D8;

[Trait("Historia", "SCRUM-114")]
public sealed class ServicioCerrarEjercicioYAbrirElSiguientePruebas : BaseDePrueba
{
    private static readonly DateTimeOffset InstanteCierre = new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);

    public ServicioCerrarEjercicioYAbrirElSiguientePruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task AprobarCierre_RechazaDirectorioIndicadoPorCliente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, cerrarTodosLosPeriodos: false, ct);
        var respaldo = new RespaldoDePrueba();
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), respaldo);
        using var sesion = SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]);

        var respuesta = await servicio.AprobarCierre(new AprobarCierreEjercicioComando(Guid.CreateVersion7(), ctx.EjercicioId, DirectorioRespaldo: @"\\servidor\carpeta"), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-RUTA", respuesta.Error.Codigo);
        Assert.Equal(0, respaldo.Invocaciones);
    }
    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-1")]
    [Trait("Criterio", "SCRUM-114/CA-2")]
    [Trait("Criterio", "SCRUM-114/CA-3")]
    [Trait("Criterio", "SCRUM-114/CA-6")]
    [Trait("Criterio", "SCRUM-114/CA-7")]
    public async Task CerrarYAprobarEjercicio_DocePeriodosCerrados_CalculaExcedentesReserva30ReparteAlCentavoAbre2027YEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, cerrarTodosLosPeriodos: false, ct);
        await InsertarParametroReservaPctAsync(conexion, centesimasPorcentaje: 3000, ct);

        // Dos socios con bases de ahorro promedio USD 6.000 y USD 4.000 (CA-3).
        var socioA = await InsertarSocioConAhorroAsync(conexion, "1713175071", "SOC-114-A", "AHO-114-A", 600_000, ctx.PeriodoDiciembreId, ct);
        var socioB = await InsertarSocioConAhorroAsync(conexion, "1710034065", "SOC-114-B", "AHO-114-B", 400_000, ctx.PeriodoDiciembreId, ct);

        // Ingresos con socios USD 1.000 + ingresos con terceros USD 500 (CA-2), luego cerramos diciembre.
        await InsertarMovimientoContableAsync(conexion, ctx.PeriodoDiciembreId, new DateOnly(2026, 12, 20), "110110", "510450", 100_000, socioA, ct);
        await InsertarMovimientoContableAsync(conexion, ctx.PeriodoDiciembreId, new DateOnly(2026, 12, 21), "110110", "510315", 50_000, null, ct);
        await CerrarPeriodoDiciembreAsync(conexion, ctx, ct);

        var (resolucionId, auditoriaId) = await InsertarResolucionYAuditoriaAsync(conexion, ctx.Contador.PersonaId, ct);
        var carpetaRespaldos = Path.Combine(Path.GetDirectoryName(RutaBase)!, "respaldos_scrum114_ca1");
        var respaldoStub = new RespaldoDePrueba(crearArchivoEnDisco: true);
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), respaldoStub, directorioRespaldos: carpetaRespaldos);

        PropuestaCierreEjercicioDto propuesta;
        AprobarCierreEjercicioDto primero;
        AprobarCierreEjercicioDto repetido;
        var comandoAprobar = new AprobarCierreEjercicioComando(
            Guid.CreateVersion7(),
            ctx.EjercicioId,
            resolucionId,
            auditoriaId,
            "AHORRO_PROMEDIO");

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var rProp = await servicio.CerrarEjercicio(new CerrarEjercicioComando(ctx.EjercicioId, "AHORRO_PROMEDIO"), ct);
            Assert.True(rProp.Exito);
            propuesta = rProp.Datos!;

            var r1 = await servicio.AprobarCierre(comandoAprobar, ct);
            Assert.True(r1.Exito);
            primero = r1.Datos!;

            // CA-6: comando repetido con el mismo identificador devuelve el resultado original sin duplicar.
            var r2 = await servicio.AprobarCierre(comandoAprobar, ct);
            Assert.True(r2.Exito);
            repetido = r2.Datos!;
        }

        // CA-2 y CA-3: resultado 1.500, excedente_socios 1.000, utilidad_terceros 500, reserva 300, reparto 420 y 280.
        Assert.Equal(150_000L, propuesta.ResultadoCentavos);
        Assert.Equal(100_000L, propuesta.ExcedenteSociosCentavos);
        Assert.Equal(50_000L, propuesta.UtilidadTercerosCentavos);
        Assert.True(propuesta.EsExcedente);
        Assert.Equal(300_000L, propuesta.PctReservaAplicadoMillonesimas);
        Assert.Equal(30_000L, propuesta.ValorReservaLegalCentavos);
        Assert.Equal(70_000L, propuesta.MontoDistribuibleCentavos);
        Assert.Equal(42_000L, propuesta.Socios.Single(s => s.SocioId == socioA).ValorCentavos);
        Assert.Equal(28_000L, propuesta.Socios.Single(s => s.SocioId == socioB).ValorCentavos);

        // CA-1: ejercicio 2026 CERRADO, ejercicio 2027 ABIERTO con periodo 1 ABIERTO.
        Assert.Equal("CERRADO", primero.EstadoEjercicio);
        Assert.Equal(2027, primero.SiguienteAnio);
        Assert.NotNull(primero.AsientoCierreId);
        Assert.NotNull(primero.ReservaId);
        Assert.NotNull(primero.DistribucionId);
        Assert.Equal(42_000L, primero.Socios.Single(s => s.SocioId == socioA).ValorCentavos);
        Assert.Equal(28_000L, primero.Socios.Single(s => s.SocioId == socioB).ValorCentavos);

        Assert.Equal("CERRADO", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_ejercicio WHERE ejercicio_id = @id;",
            new { id = ctx.EjercicioId.ToString("D") },
            cancellationToken: ct)));

        Assert.Equal("ABIERTO", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_ejercicio WHERE ejercicio_id = @id;",
            new { id = primero.SiguienteEjercicioId.ToString("D") },
            cancellationToken: ct)));

        Assert.Equal("ABIERTO", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = @id;",
            new { id = primero.SiguientePrimerPeriodoId.ToString("D") },
            cancellationToken: ct)));

        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_cierre_ejercicio WHERE ejercicio_id = @id;",
            new { id = ctx.EjercicioId.ToString("D") },
            cancellationToken: ct)));

        // CA-6: idempotencia exacta (solo 1 respaldo generado).
        Assert.Equal(primero.CierreId, repetido.CierreId);
        Assert.Equal(primero.SiguienteEjercicioId, repetido.SiguienteEjercicioId);
        Assert.Equal(1, respaldoStub.Invocaciones);

        // CA-7: bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-1")]
    public async Task CerrarEjercicio_ConPeriodoAbierto_RetornaErrorFuncionalCon015()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, cerrarTodosLosPeriodos: false, ct);

        var servicio = CrearServicio(new RelojFijo(InstanteCierre), new RespaldoDePrueba());
        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var res = await servicio.CerrarEjercicio(new CerrarEjercicioComando(ctx.EjercicioId), ct);
            Assert.True(res.EsFallo);
            Assert.Equal(CodigosError.Con015, res.Error.Codigo);
            Assert.False(res.Error.EsTecnico);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-2")]
    public async Task AprobarCierre_BaseInteresesPagadosYReservaMenorAlParametro_ValidaNormaYRepartePorIntereses()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, cerrarTodosLosPeriodos: false, ct);
        await InsertarParametroReservaPctAsync(conexion, centesimasPorcentaje: 3000, ct);

        var socioA = await InsertarSocioConAhorroAsync(conexion, "1713175071", "SOC-114-I1", "AHO-114-I1", 100_000, ctx.PeriodoDiciembreId, ct);
        var socioB = await InsertarSocioConAhorroAsync(conexion, "1710034065", "SOC-114-I2", "AHO-114-I2", 100_000, ctx.PeriodoDiciembreId, ct);

        // Intereses en 510450 pagados por socioA ($750) y socioB ($250) -> total excedente socios $1.000.
        await InsertarMovimientoContableAsync(conexion, ctx.PeriodoDiciembreId, new DateOnly(2026, 12, 15), "110110", "510450", 75_000, socioA, ct);
        await InsertarMovimientoContableAsync(conexion, ctx.PeriodoDiciembreId, new DateOnly(2026, 12, 16), "110110", "510450", 25_000, socioB, ct);
        await CerrarPeriodoDiciembreAsync(conexion, ctx, ct);

        var (resolucionId, _) = await InsertarResolucionYAuditoriaAsync(conexion, ctx.Contador.PersonaId, ct);
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), new RespaldoDePrueba());

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var rechazoMinimo = await servicio.AprobarCierre(
                new AprobarCierreEjercicioComando(
                    Guid.CreateVersion7(),
                    ctx.EjercicioId,
                    resolucionId,
                    BaseReparto: "INTERESES_PAGADOS",
                    PctReservaAprobadoMillonesimas: 200_000),
                ct);

            Assert.True(rechazoMinimo.EsFallo);
            Assert.Equal("E-CON-RESERVA-MINIMA", rechazoMinimo.Error.Codigo);

            var ok = await servicio.AprobarCierre(
                new AprobarCierreEjercicioComando(
                    Guid.CreateVersion7(),
                    ctx.EjercicioId,
                    resolucionId,
                    BaseReparto: "INTERESES_PAGADOS"),
                ct);

            Assert.True(ok.Exito);
            Assert.Equal("INTERESES_PAGADOS", ok.Datos!.BaseReparto);
            Assert.Equal(52_500L, ok.Datos.Socios.Single(s => s.SocioId == socioA).ValorCentavos);
            Assert.Equal(17_500L, ok.Datos.Socios.Single(s => s.SocioId == socioB).ValorCentavos);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-4")]
    [Trait("Criterio", "SCRUM-114/CA-7")]
    public async Task AprobarCierre_ConPerdida_NoRegistraReservaNiDistribucionYDejaCadenaIntacta()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, cerrarTodosLosPeriodos: false, ct);

        // Gasto operativo $400 sin ingresos -> pérdida neta -$400.
        await InsertarMovimientoContableAsync(conexion, ctx.PeriodoDiciembreId, new DateOnly(2026, 12, 18), "450705", "110110", 40_000, null, ct);
        await CerrarPeriodoDiciembreAsync(conexion, ctx, ct);

        var (resolucionId, _) = await InsertarResolucionYAuditoriaAsync(conexion, ctx.Contador.PersonaId, ct);
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), new RespaldoDePrueba());

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var res = await servicio.AprobarCierre(
                new AprobarCierreEjercicioComando(Guid.CreateVersion7(), ctx.EjercicioId, resolucionId),
                ct);

            Assert.True(res.Exito);
            var dto = res.Datos!;
            Assert.False(dto.EsExcedente);
            Assert.Equal(-40_000L, dto.ResultadoCentavos);
            Assert.Null(dto.ReservaId);
            Assert.Null(dto.DistribucionId);
            Assert.Empty(dto.Socios);
            Assert.Equal("CERRADO", dto.EstadoEjercicio);
            Assert.Equal(2027, dto.SiguienteAnio);
        }

        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_reserva_legal;",
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_distribucion_excedente;",
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-5")]
    public async Task DisparadoresDeBase_SeTraducenAErrorFuncionalConCodigoSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, cerrarTodosLosPeriodos: false, ct);

        // 1) Servicio traduce SqliteException de disparador a error funcional E-... sin texto SQLite.
        var servicioTrg = CrearServicio(
            new RelojFijo(InstanteCierre),
            new RespaldoDePrueba(),
            asientosOverride: new AsientoRepoQueLanzaDisparador(
                "SQLite Error 19: 'E-CON-008: con_asiento_contable: el periodo contable no esta abierto'."));

        await InsertarMovimientoContableAsync(conexion, ctx.PeriodoDiciembreId, new DateOnly(2026, 12, 18), "450705", "110110", 10_000, null, ct);
        await CerrarPeriodoDiciembreAsync(conexion, ctx, ct);
        var (resolucionId, _) = await InsertarResolucionYAuditoriaAsync(conexion, ctx.Contador.PersonaId, ct);

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var rTrg = await servicioTrg.AprobarCierre(
                new AprobarCierreEjercicioComando(Guid.CreateVersion7(), ctx.EjercicioId, resolucionId),
                ct);
            Assert.True(rTrg.EsFallo);
            Assert.Equal(CodigosError.Con008, rTrg.Error.Codigo);
            Assert.False(rTrg.Error.EsTecnico);
            Assert.DoesNotContain("SQLite Error", rTrg.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        }

        // 2) Disparadores reales en SQLite: E-CON-008 al insertar en diciembre cerrado y E-DAT-002 al mutar con_cierre_ejercicio.
        var traductor = new TraductorErrores();
        var exPeriodoCerrado = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, hash_registro
                ) VALUES (
                    @id, 'AS-TRG-114', @periodoId, '2026-12-31', 'CIERRE', 'AUTOMATICO', 'Prueba disparador',
                    0, 0, 'BORRADOR', @sistema, sha256(@id)
                );
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    periodoId = ctx.PeriodoDiciembreId.ToString("D"),
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                cancellationToken: ct)));
        Assert.Equal(CodigosError.Con008, traductor.Traducir(exPeriodoCerrado).Codigo);

        var servicioReal = CrearServicio(new RelojFijo(InstanteCierre), new RespaldoDePrueba());
        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.anual", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var cerrado = await servicioReal.AprobarCierre(
                new AprobarCierreEjercicioComando(Guid.CreateVersion7(), ctx.EjercicioId, resolucionId),
                ct);
            Assert.True(cerrado.Exito);
        }

        var exInmutable = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE con_cierre_ejercicio SET resultado = resultado + 1 WHERE ejercicio_id = @id;",
                new { id = ctx.EjercicioId.ToString("D") },
                cancellationToken: ct)));
        var errInmutable = traductor.Traducir(exInmutable);
        Assert.Equal(CodigosError.Dat002, errInmutable.Codigo);
        Assert.Equal(TipoError.Funcional, errInmutable.Tipo);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioCerrarEjercicioYAbrirElSiguiente CrearServicio(
        TimeProvider reloj,
        IRespaldoBase respaldoBase,
        IAsientoCierreRepositorio? asientosOverride = null,
        string? directorioRespaldos = null)
    {
        var traductor = new TraductorErrores();
        var fabrica = CrearFabrica();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);

        return new ServicioCerrarEjercicioYAbrirElSiguiente(
            ejecutor,
            uow,
            traductor,
            new EjercicioRepositorio(),
            new PeriodoContableRepositorio(),
            new CierreEjercicioRepositorio(),
            asientosOverride ?? new AsientoContableRepositorio(),
            new ParametrosVigentes(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj,
            respaldoBase,
            new DirectorioRespaldos(directorioRespaldos));
    }

    private static async Task<EscenarioPrueba> PrepararEscenarioAsync(
        SqliteConnection conexion,
        bool cerrarTodosLosPeriodos,
        CancellationToken ct)
    {
        var rolContadorId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR' LIMIT 1;",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
            new { rolId = rolContadorId, permiso = ServicioCerrarEjercicioYAbrirElSiguiente.PermisoCerrarEjercicio },
            cancellationToken: ct));

        var contador = await CrearContadorConSesionAsync(conexion, rolContadorId, ct);

        var ejercicioId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026;",
            cancellationToken: ct));
        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, 2026, 'ABIERTO');",
                new { id = ejercicioId },
                cancellationToken: ct));
        }

        Guid periodoDiciembreId = Guid.Empty;
        for (var mes = 1; mes <= 12; mes++)
        {
            var existente = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
                "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes;",
                new { ejercicioId, mes },
                cancellationToken: ct));

            var estado = (cerrarTodosLosPeriodos || mes < 12) ? "CERRADO" : "ABIERTO";
            if (existente is null)
            {
                existente = Guid.CreateVersion7().ToString("D");
                await conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO con_periodo_contable (
                        periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre
                    ) VALUES (
                        @id, @ejercicioId, @mes, @estado, @cerradoPor, @fechaCierre
                    );
                    """,
                    new
                    {
                        id = existente,
                        ejercicioId,
                        mes,
                        estado,
                        cerradoPor = estado == "CERRADO" ? SesionActual.UsuarioSistemaId.ToString("D") : null,
                        fechaCierre = estado == "CERRADO" ? "2026-12-31T20:00:00.000Z" : null,
                    },
                    cancellationToken: ct));
            }
            else if (estado == "CERRADO")
            {
                await conexion.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE con_periodo_contable
                    SET estado = 'CERRADO',
                        cerrado_por = @cerradoPor,
                        fecha_cierre = '2026-12-31T20:00:00.000Z'
                    WHERE periodo_contable_id = @id AND estado = 'ABIERTO';
                    """,
                    new { id = existente, cerradoPor = SesionActual.UsuarioSistemaId.ToString("D") },
                    cancellationToken: ct));
            }

            if (mes == 12)
            {
                periodoDiciembreId = Guid.Parse(existente);
            }
        }

        return new EscenarioPrueba(contador, Guid.Parse(ejercicioId), periodoDiciembreId);
    }

    private static async Task<ActorPrueba> CrearContadorConSesionAsync(
        SqliteConnection conexion,
        string rolId,
        CancellationToken ct)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco());

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1710034001', 'Contador', 'Anual', NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-12-01T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'contador.anual', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-12-31T08:00:00.000Z', NULL, '127.0.0.1', 'ESTACION-CON', 'EXITO', @huella
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
            },
            cancellationToken: ct));

        return new ActorPrueba(personaId, usuarioId, sesionId);
    }

    private static async Task InsertarParametroReservaPctAsync(
        SqliteConnection conexion,
        long centesimasPorcentaje,
        CancellationToken ct)
    {
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO reg_parametro_normativo (
                parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en
            ) VALUES (
                @id, '86f115e5-28a0-5dd3-93bc-ed3533af385c', 'RESERVA_EXCEDENTES_PCT', @valor, 'PORCENTAJE_CENTESIMAS',
                '2025-01-01', '2026-12-01T00:00:00.000Z'
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), valor = centesimasPorcentaje },
            cancellationToken: ct));
    }

    private static async Task<Guid> InsertarSocioConAhorroAsync(
        SqliteConnection conexion,
        string identificacion,
        string numeroSocio,
        string numeroCuenta,
        long saldoPromedioCentavos,
        Guid periodoId,
        CancellationToken ct)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Socio', @numeroSocio, NULL,
                '1992-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-01-01T08:00:00.000Z'
            );
            INSERT INTO per_socio (
                socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador
            ) VALUES (
                @socioId, @personaId, @numeroSocio, '2026-01-01', 'ACTIVO', 0
            );
            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
            ) VALUES (
                @cuentaId, @socioId, @numeroCuenta, 'V', 'DA', '2026-01-01',
                @saldo, 0, 0, @saldo, 'ACTIVA'
            );
            INSERT INTO aho_corte_cuenta_ahorro (
                cuenta_ahorro_id, fecha_corte, periodo_contable_id, saldo_inicial, valor_ingresos, valor_egresos,
                numero_ingresos, numero_egresos, saldo_final, interes_por_pagar, tasa_vigente,
                fecha_ultima_transaccion, estado_operacion, estado_cuenta
            ) VALUES (
                @cuentaId, '2026-12-31', @periodoId, @saldo, 0, 0,
                0, 0, @saldo, 0, 50000,
                '2026-12-15', 'VG', 'ACTIVA'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                socioId = socioId.ToString("D"),
                cuentaId = cuentaId.ToString("D"),
                identificacion,
                numeroSocio,
                numeroCuenta,
                saldo = saldoPromedioCentavos,
                periodoId = periodoId.ToString("D"),
            },
            cancellationToken: ct));

        return socioId;
    }

    private static async Task InsertarMovimientoContableAsync(
        SqliteConnection conexion,
        Guid periodoAbiertoId,
        DateOnly fecha,
        string codigoCuentaDebe,
        string codigoCuentaHaber,
        long montoCentavos,
        Guid? socioId,
        CancellationToken ct)
    {
        var cuentaDebeId = await conexion.QuerySingleAsync<Guid>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = @codigo LIMIT 1;",
            new { codigo = codigoCuentaDebe },
            cancellationToken: ct));
        var cuentaHaberId = await conexion.QuerySingleAsync<Guid>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = @codigo LIMIT 1;",
            new { codigo = codigoCuentaHaber },
            cancellationToken: ct));

        var numero = $"AS-114-{Guid.CreateVersion7():N}"[..20];
        var asiento = AsientoContable.CrearBorrador(
            numero,
            periodoAbiertoId,
            fecha,
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Movimiento prueba cierre ejercicio",
            AsientoContable.UsuarioSistemaId).Valor;

        Assert.True(asiento.Debitar(cuentaDebeId, Dinero.DeCentavos(montoCentavos), socioId).EsExito);
        Assert.True(asiento.Acreditar(cuentaHaberId, Dinero.DeCentavos(montoCentavos), socioId).EsExito);
        Assert.True(asiento.Aprobar(AsientoContable.UsuarioSistemaId).EsExito);

        ManejadoresDeTipo.Registrar();
        using var tx = conexion.BeginTransaction();
        var txWrapper = new TransaccionPrueba(conexion, tx);
        var repo = new AsientoContableRepositorio();
        await repo.InsertarBorradorYDetalles(txWrapper, asiento, ct);
        await repo.Aprobar(txWrapper, asiento.AsientoId, AsientoContable.UsuarioSistemaId, ct);
        tx.Commit();
    }

    private static async Task CerrarPeriodoDiciembreAsync(
        SqliteConnection conexion,
        EscenarioPrueba ctx,
        CancellationToken ct) =>
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            UPDATE con_periodo_contable
            SET estado = 'CERRADO',
                cerrado_por = @cerradoPor,
                fecha_cierre = '2026-12-31T20:00:00.000Z'
            WHERE periodo_contable_id = @id;
            """,
            new
            {
                id = ctx.PeriodoDiciembreId.ToString("D"),
                cerradoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            cancellationToken: ct));

    private static async Task<(Guid ResolucionId, Guid AuditoriaId)> InsertarResolucionYAuditoriaAsync(
        SqliteConnection conexion,
        Guid personaId,
        CancellationToken ct)
    {
        var organoId = Guid.CreateVersion7().ToString("D");
        var sesionId = Guid.CreateVersion7().ToString("D");
        var resolucionId = Guid.CreateVersion7().ToString("D");
        var auditorId = Guid.CreateVersion7().ToString("D");
        var auditoriaId = Guid.CreateVersion7().ToString("D");

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'GOBIERNO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-12-30T14:00:00.000Z', '2026-12-30T16:00:00.000Z',
                20, 18, 1, 1
            );
            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto
            ) VALUES (
                @resolucionId, @sesionId, 'RES-ASAM-2026-01', 'EXCEDENTES',
                'Aprobar cierre de ejercicio 2026, reserva legal y distribución de excedentes.', 18, 0, 0, 0
            );
            INSERT INTO aud_auditor (auditor_id, persona_id, tipo, registro_calificacion_seps)
            VALUES (@auditorId, @personaId, 'ORGANO_DE_CONTROL', 'SEPS-OC-2026');
            INSERT INTO aud_auditoria (
                auditoria_id, auditor_id, resolucion_id, tipo, periodo_desde, periodo_hasta, opinion
            ) VALUES (
                @auditoriaId, @auditorId, @resolucionId, 'INTERNA', '2026-01-01', '2026-12-31', 'SIN_SALVEDADES'
            );
            """,
            new { organoId, sesionId, resolucionId, auditorId, personaId = personaId.ToString("D"), auditoriaId },
            cancellationToken: ct));

        return (Guid.Parse(resolucionId), Guid.Parse(auditoriaId));
    }

    private sealed class RelojFijo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private sealed class RespaldoDePrueba(bool crearArchivoEnDisco = false) : IRespaldoBase
    {
        public int Invocaciones { get; private set; }

        public Task<Resultado<RespaldoVerificado>> GenerarCopia(string destino, CancellationToken ct = default)
        {
            Invocaciones++;
            if (crearArchivoEnDisco)
            {
                var carpeta = Path.GetDirectoryName(destino);
                if (!string.IsNullOrEmpty(carpeta))
                {
                    Directory.CreateDirectory(carpeta);
                }

                File.WriteAllBytes(destino, [0xDE, 0xAD, 0xBE, 0xEF]);
            }

            return Task.FromResult(Resultado<RespaldoVerificado>.Exito(
                new RespaldoVerificado(destino, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", InstanteCierre, true)));
        }

        public Task<Resultado<bool>> VerificarCopia(string ruta, string huellaEsperada, CancellationToken ct = default) =>
            Task.FromResult(Resultado<bool>.Exito(true));

        public Task<Resultado> Restaurar(string ruta, string huellaEsperada, CancellationToken ct = default) =>
            Task.FromResult(Resultado.Exito());

        public Task<bool> HayRespaldoVigente(CancellationToken ct = default) =>
            Task.FromResult(true);
    }

    private sealed class AsientoRepoQueLanzaDisparador(string mensajeSqlite) : IAsientoCierreRepositorio
    {
        public Task<string> GenerarSiguienteNumeroAsiento(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct = default) =>
            Task.FromResult("ASI-202701-000001");

        public Task InsertarBorradorYDetalles(ITransaccionUnidadDeTrabajo tx, AsientoContable asiento, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);

        public Task Aprobar(ITransaccionUnidadDeTrabajo tx, Guid asientoId, Guid aprobadoPor, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class TransaccionPrueba(SqliteConnection conexion, SqliteTransaction transaccion) : ITransaccionUnidadDeTrabajo
    {
        public System.Data.IDbConnection Conexion => conexion;
        public System.Data.IDbTransaction Transaccion => transaccion;

        public Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacion, string? entidadTabla = null, CancellationToken ct = default) =>
            Task.FromResult(Resultado<ComandoProcesado?>.Exito(null));

        public Task<Resultado<T>> Confirmar<T>(Guid comandoId, string operacion, string entidadTabla, string registroId, T valor, CancellationToken ct = default) =>
            Task.FromResult(Resultado<T>.Exito(valor));

        public Task<Resultado> Confirmar(CancellationToken ct = default) =>
            Task.FromResult(Resultado.Exito());

        public Task Deshacer(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed record ActorPrueba(Guid PersonaId, Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(ActorPrueba Contador, Guid EjercicioId, Guid PeriodoDiciembreId);
}
