using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D8;

[Trait("Historia", "SCRUM-53")]
public sealed class ServicioRegistrarAsientoManualPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaNoviembre = new(2026, 11, 26);

    public ServicioRegistrarAsientoManualPruebas() =>
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

    [Fact]
    [Trait("Criterio", "SCRUM-53/CA-1")]
    [Trait("Criterio", "SCRUM-53/CA-6")]
    [Trait("Criterio", "SCRUM-53/CA-7")]
    public async Task FlujoPrincipal_AprobacionSegundaPersonaArqueoEIdempotencia_ApruebaYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        var cmdRegistro = Guid.CreateVersion7();
        var solicitudRegistro = new RegistrarAsientoManualComando(
            cmdRegistro,
            FechaNoviembre,
            "AJUSTE",
            "Regularización de diferencia de arqueo de caja",
            [
                new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 2500, 0, Referencia: "Faltante"),
                new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 2500, Referencia: "Caja"),
            ],
            ctx.PeriodoAbiertoId);

        AsientoManualDto borrador;
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var primero = await servicio.RegistrarAsiento(solicitudRegistro, ct);
            Assert.True(primero.Exito, primero.EsFallo ? primero.Error.Mensaje : string.Empty);
            borrador = primero.Datos!;
            Assert.Equal("BORRADOR", borrador.Estado);
            Assert.True(borrador.Cuadra);
            Assert.Equal(2500L, borrador.TotalDebeCentavos);
            Assert.Equal(2500L, borrador.TotalHaberCentavos);
            Assert.Equal(ctx.Contador1.UsuarioId, borrador.ElaboradoPor);

            // CA-6: comando repetido devuelve el resultado original y no duplica nada.
            var repetido = await servicio.RegistrarAsiento(solicitudRegistro, ct);
            Assert.True(repetido.Exito);
            Assert.Equal(borrador.AsientoId, repetido.Datos!.AsientoId);
            Assert.Equal(borrador.Numero, repetido.Datos.Numero);

            // Con exige_aprobacion_asiento = 1, el mismo contador no puede aprobar su propio asiento.
            var autoAprobacion = await servicio.AprobarAsiento(
                new AprobarAsientoManualComando(Guid.CreateVersion7(), borrador.AsientoId),
                ct);
            Assert.True(autoAprobacion.EsFallo);
            Assert.Equal(CodigosError.Con006, autoAprobacion.Error.Codigo);
        }

        // Un contador distinto aprueba y vincula el arqueo con diferencia (CA-1).
        var cmdAprobar = Guid.CreateVersion7();
        var solicitudAprobar = new AprobarAsientoManualComando(cmdAprobar, borrador.AsientoId, ctx.ArqueoConDiferenciaId);
        using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
        {
            var aprobado = await servicio.AprobarAsiento(solicitudAprobar, ct);
            Assert.True(aprobado.Exito, aprobado.EsFallo ? aprobado.Error.Mensaje : string.Empty);
            Assert.Equal("APROBADO", aprobado.Datos!.Estado);
            Assert.Equal(ctx.Contador2.UsuarioId, aprobado.Datos.AprobadoPor);
            Assert.False(aprobado.Datos.ExcepcionSinSegundaPersona);
            Assert.Equal(ctx.ArqueoConDiferenciaId, aprobado.Datos.ArqueoId);

            // CA-6: repetir la aprobación con el mismo ComandoId devuelve el original.
            var aprobadoRepetido = await servicio.AprobarAsiento(solicitudAprobar, ct);
            Assert.True(aprobadoRepetido.Exito);
            Assert.Equal(aprobado.Datos.AsientoId, aprobadoRepetido.Datos!.AsientoId);
            Assert.Equal("APROBADO", aprobadoRepetido.Datos.Estado);
        }

        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_asiento_contable WHERE asiento_id = @id AND estado = 'APROBADO';",
            new { id = borrador.AsientoId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(2L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_asiento_detalle WHERE asiento_id = @id;",
            new { id = borrador.AsientoId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(borrador.AsientoId.ToString("D"), await conexion.QuerySingleAsync<string?>(new CommandDefinition(
            "SELECT asiento_id FROM tes_arqueo_caja WHERE arqueo_id = @arqueoId;",
            new { arqueoId = ctx.ArqueoConDiferenciaId.ToString("D") },
            cancellationToken: ct)));

        // CA-7: bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-53/CA-2")]
    [Trait("Criterio", "SCRUM-53/CA-7")]
    public async Task AsientoDescuadrado_NoSeDejaAprobarYPermaneceEnBorrador()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        AsientoManualDto borrador;
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var registro = await servicio.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    FechaNoviembre,
                    "DIARIO",
                    "Asiento descuadrado para prueba",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 5000, 0),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 3000),
                    ],
                    ctx.PeriodoAbiertoId,
                    DocumentoSoporte: "DOC-DESC-001"),
                ct);
            Assert.True(registro.Exito, registro.EsFallo ? registro.Error.Mensaje : string.Empty);
            borrador = registro.Datos!;
            Assert.False(borrador.Cuadra);
        }

        using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
        {
            var aprobacion = await servicio.AprobarAsiento(
                new AprobarAsientoManualComando(Guid.CreateVersion7(), borrador.AsientoId),
                ct);
            Assert.True(aprobacion.EsFallo);
            Assert.Equal(CodigosError.Con005, aprobacion.Error.Codigo);
        }

        Assert.Equal("BORRADOR", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;",
            new { id = borrador.AsientoId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-53/CA-3")]
    [Trait("Criterio", "SCRUM-53/CA-7")]
    public async Task RechazarAsiento_MantieneEstadoBorradorYRegistraMotivoEnBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        Guid asientoId;
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var registro = await servicio.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    FechaNoviembre,
                    "DIARIO",
                    "Asiento sujeto a revisión",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 1000, 0),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 1000),
                    ],
                    ctx.PeriodoAbiertoId,
                    DocumentoSoporte: "DOC-REV-001"),
                ct);
            Assert.True(registro.Exito);
            asientoId = registro.Datos!.AsientoId;
        }

        using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
        {
            var rechazo = await servicio.RechazarAsiento(
                new RechazarAsientoManualComando(Guid.CreateVersion7(), asientoId, "Corregir glosa y respaldo"),
                ct);
            Assert.True(rechazo.Exito, rechazo.EsFallo ? rechazo.Error.Mensaje : string.Empty);
            Assert.Equal("BORRADOR", rechazo.Datos!.Estado);
            Assert.Null(rechazo.Datos.AprobadoPor);
        }

        Assert.Equal("BORRADOR", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;",
            new { id = asientoId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'con_asiento_contable' AND registro_id = @id AND motivo = 'Corregir glosa y respaldo';",
            new { id = asientoId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-53/CA-4")]
    [Trait("Criterio", "SCRUM-53/CA-7")]
    public async Task SinExigenciaSegundaPersona_MismoContadorApruebaConExcepcionR05EnBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct, exigeAprobacionAsiento: false);
        var servicio = CrearServicio();

        using var alcance = SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]);
        var registro = await servicio.RegistrarAsiento(
            new RegistrarAsientoManualComando(
                Guid.CreateVersion7(),
                FechaNoviembre,
                "DIARIO",
                "Asiento en caja sin segundo contador",
                [
                    new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 4000, 0),
                    new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 4000),
                ],
                ctx.PeriodoAbiertoId,
                DocumentoSoporte: "DOC-R05-001"),
            ct);
        Assert.True(registro.Exito);
        var asientoId = registro.Datos!.AsientoId;

        var sinJustificacion = await servicio.AprobarAsiento(
            new AprobarAsientoManualComando(Guid.CreateVersion7(), asientoId),
            ct);
        Assert.True(sinJustificacion.EsFallo);
        Assert.Equal("E-CON-EXCEPCION-JUSTIFICACION", sinJustificacion.Error.Codigo);

        const string justificacion = "Excepción R-05: contador único habilitado por resolución del consejo";
        var aprobado = await servicio.AprobarAsiento(
            new AprobarAsientoManualComando(Guid.CreateVersion7(), asientoId, JustificacionExcepcion: justificacion),
            ct);
        Assert.True(aprobado.Exito, aprobado.EsFallo ? aprobado.Error.Mensaje : string.Empty);
        Assert.Equal("APROBADO", aprobado.Datos!.Estado);
        Assert.Equal(ctx.Contador1.UsuarioId, aprobado.Datos.AprobadoPor);
        Assert.True(aprobado.Datos.ExcepcionSinSegundaPersona);

        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            """
            SELECT count(*)
            FROM aud_bitacora_auditoria
            WHERE tabla = 'con_asiento_contable'
              AND registro_id = @id
              AND motivo = @justificacion
              AND json_extract(valor_nuevo, '$.excepcion') = 'R-05_APROBACION_ASIENTO_MISMO_USUARIO'
              AND json_extract(valor_nuevo, '$.usuario_id') = @usuarioId
              AND json_extract(valor_nuevo, '$.fecha_asiento') = '2026-11-26';
            """,
            new
            {
                id = asientoId.ToString("D"),
                justificacion,
                usuarioId = ctx.Contador1.UsuarioId.ToString("D"),
            },
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-53/CA-5")]
    [Trait("Criterio", "SCRUM-53/CA-7")]
    public async Task DisparadoresYReglasContables_DevuelvenCodigoFuncionalYSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();
        var traductor = new TraductorErrores();

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            // Periodo cerrado (E-CON-008).
            var periodoCerrado = await servicio.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    new DateOnly(2026, 10, 15),
                    "DIARIO",
                    "Intento en periodo cerrado",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 1000, 0),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 1000),
                    ],
                    ctx.PeriodoCerradoId,
                    DocumentoSoporte: "DOC-ERR-001"),
                ct);
            Assert.True(periodoCerrado.EsFallo);
            Assert.Equal(CodigosError.Con008, periodoCerrado.Error.Codigo);
            Assert.DoesNotContain("con_asiento_contable", periodoCerrado.Error.Mensaje, StringComparison.Ordinal);

            // Fecha fuera del mes del periodo (E-CON-017).
            var fechaFueraPeriodo = await servicio.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    new DateOnly(2026, 10, 15),
                    "DIARIO",
                    "Fecha fuera de periodo",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 1000, 0),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 1000),
                    ],
                    ctx.PeriodoAbiertoId,
                    DocumentoSoporte: "DOC-REV-001"),
                ct);
            Assert.True(fechaFueraPeriodo.EsFallo);
            Assert.Equal(CodigosError.Con017, fechaFueraPeriodo.Error.Codigo);

            // Cuenta de grupo sin movimiento (E-CON-014).
            var cuentaGrupo = await servicio.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    FechaNoviembre,
                    "DIARIO",
                    "Cuenta no imputable",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaGrupoId, 1000, 0),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 1000),
                    ],
                    ctx.PeriodoAbiertoId,
                    DocumentoSoporte: "DOC-ERR-003"),
                ct);
            Assert.True(cuentaGrupo.EsFallo);
            Assert.Equal(CodigosError.Con014, cuentaGrupo.Error.Codigo);

            // Sin documento soporte en cabecera ni referencia en partidas -> E-CON-SOPORTE-REQUERIDO (CON-05).
            var sinSoporte = await servicio.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    FechaNoviembre,
                    "DIARIO",
                    "Asiento sin respaldo documental",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 1000, 0),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 1000),
                    ],
                    ctx.PeriodoAbiertoId),
                ct);
            Assert.True(sinSoporte.EsFallo);
            Assert.Equal("E-CON-SOPORTE-REQUERIDO", sinSoporte.Error.Codigo);
        }

        // Verificar que los disparadores SQLite reales traducen a códigos E-CON-* sin texto SQL.
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            using var cnDisparador = CrearFabrica().AbrirSinVerificar();
            var hashPrueba = new string('a', 64);

            var exPeriodo = Assert.Throws<SqliteException>(() =>
            {
                cnDisparador.Execute(
                    """
                    INSERT INTO con_asiento_contable (
                        asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                        total_debe, total_haber, estado, elaborado_por, hash_registro
                    ) VALUES (
                        @id, 'ASI-TRG-001', @periodo, '2026-10-15', 'DIARIO', 'MANUAL', 'Disparador periodo',
                        100, 100, 'BORRADOR', @usuario, @hash
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        periodo = ctx.PeriodoCerradoId.ToString("D"),
                        usuario = ctx.Contador1.UsuarioId.ToString("D"),
                        hash = hashPrueba,
                    });
            });
            var errPeriodo = traductor.Traducir(exPeriodo);
            Assert.Equal(CodigosError.Con008, errPeriodo.Codigo);
            Assert.Equal(TipoError.Funcional, errPeriodo.Tipo);
            Assert.DoesNotContain("con_asiento_contable", errPeriodo.Mensaje, StringComparison.Ordinal);

            var exFecha = Assert.Throws<SqliteException>(() =>
            {
                cnDisparador.Execute(
                    """
                    INSERT INTO con_asiento_contable (
                        asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                        total_debe, total_haber, estado, elaborado_por, hash_registro
                    ) VALUES (
                        @id, 'ASI-TRG-002', @periodo, '2026-10-15', 'DIARIO', 'MANUAL', 'Disparador fecha',
                        100, 100, 'BORRADOR', @usuario, @hash
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        periodo = ctx.PeriodoAbiertoId.ToString("D"),
                        usuario = ctx.Contador1.UsuarioId.ToString("D"),
                        hash = hashPrueba,
                    });
            });
            var errFecha = traductor.Traducir(exFecha);
            Assert.Equal(CodigosError.Con017, errFecha.Codigo);
            Assert.Equal(TipoError.Funcional, errFecha.Tipo);

            var asientoTrgId = Guid.CreateVersion7().ToString("D");
            cnDisparador.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, hash_registro
                ) VALUES (
                    @id, 'ASI-TRG-003', @periodo, '2026-11-26', 'DIARIO', 'MANUAL', 'Disparador partida doble',
                    100, 100, 'BORRADOR', @usuario, @hash
                );
                """,
                new
                {
                    id = asientoTrgId,
                    periodo = ctx.PeriodoAbiertoId.ToString("D"),
                    usuario = ctx.Contador1.UsuarioId.ToString("D"),
                    hash = hashPrueba,
                });

            var exSegregacion = Assert.Throws<SqliteException>(() =>
            {
                cnDisparador.Execute(
                    "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @usuario WHERE asiento_id = @id;",
                    new { id = asientoTrgId, usuario = ctx.Contador1.UsuarioId.ToString("D") });
            });
            var errSegregacion = traductor.Traducir(exSegregacion);
            Assert.Equal(CodigosError.Con006, errSegregacion.Codigo);
            Assert.Equal(TipoError.Funcional, errSegregacion.Tipo);

            using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
            {
                var exPartida = Assert.Throws<SqliteException>(() =>
                {
                    cnDisparador.Execute(
                        "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @usuario WHERE asiento_id = @id;",
                        new { id = asientoTrgId, usuario = ctx.Contador2.UsuarioId.ToString("D") });
                });
                var errPartida = traductor.Traducir(exPartida);
                Assert.Equal(CodigosError.Con005, errPartida.Codigo);
                Assert.Equal(TipoError.Funcional, errPartida.Tipo);
            }
        }

        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioRegistrarAsientoManual CrearServicio()
    {
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(CrearFabrica(), traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(unidad, traductor);
        return new ServicioRegistrarAsientoManual(
            ejecutor,
            new AsientoContableRepositorio(),
            new ArqueoCajaRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            TimeProvider.System);
    }

    private async Task<EscenarioPrueba> PrepararEscenarioAsync(
        SqliteConnection conexion,
        CancellationToken ct,
        bool exigeAprobacionAsiento = true)
    {
        var rolContadorId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR';",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                rolId = rolContadorId,
                permiso = ServicioRegistrarAsientoManual.PermisoRegistrarAsientoManual,
            },
            cancellationToken: ct));

        // Configurar parámetro institucional exige_aprobacion_asiento.
        var institucionExiste = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM reg_institucion;",
            cancellationToken: ct));
        if (institucionExiste == 0)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                    telefono, correo_electronico, regla_socio_garante, exige_aprobacion_asiento, exige_testigo_arqueo
                ) VALUES (
                    @id, '1790012345001', 'Caja de Ahorro Prueba', 'AHORRO', 'SEPS-2026-001', '2026-01-01',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', 0,
                    '022123456', 'contacto@cajaprueba.ec', 'RECHAZAR_BAJA', @exige, 1
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D"), exige = exigeAprobacionAsiento ? 1L : 0L },
                cancellationToken: ct));
        }
        else
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE reg_institucion SET exige_aprobacion_asiento = @exige;",
                new { exige = exigeAprobacionAsiento ? 1L : 0L },
                cancellationToken: ct));
        }

        var contador1 = await CrearContadorConSesionAsync(conexion, rolContadorId, "contador.uno", "1710034065", ct);
        var contador2 = await CrearContadorConSesionAsync(conexion, rolContadorId, "contador.dos", "1713175071", ct);

        // Ejercicio y periodos (octubre cerrado, noviembre abierto).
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

        var periodoAbiertoId = await AsegurarPeriodoAsync(conexion, ejercicioId, 11, "ABIERTO", ct);
        var periodoCerradoId = await AsegurarPeriodoAsync(conexion, ejercicioId, 10, "CERRADO", ct);

        var cuentasMovimiento = (await conexion.QueryAsync<string>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE movimiento = 1 ORDER BY codigo ASC LIMIT 2;",
            cancellationToken: ct))).ToArray();
        var cuentaGrupoId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE movimiento = 0 ORDER BY codigo ASC LIMIT 1;",
            cancellationToken: ct));

        // Crear un arqueo cerrado con faltante pendiente de regularizar.
        var arqueoId = await CrearArqueoConDiferenciaAsync(conexion, contador1, contador2, ct);

        return new EscenarioPrueba(
            contador1,
            contador2,
            Guid.Parse(periodoAbiertoId),
            Guid.Parse(periodoCerradoId),
            Guid.Parse(cuentasMovimiento[0]),
            Guid.Parse(cuentasMovimiento[1]),
            Guid.Parse(cuentaGrupoId),
            arqueoId);
    }

    private static async Task<ActorPrueba> CrearContadorConSesionAsync(
        SqliteConnection conexion,
        string rolId,
        string nombreUsuario,
        string cedula,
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
                @personaId, 'N', 'C', @cedula, 'Contador', 'Prueba', NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-11-26T08:00:00.000Z', NULL, '127.0.0.1', 'ESTACION-CON', 'EXITO', @huella
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
            },
            cancellationToken: ct));

        return new ActorPrueba(usuarioId, sesionId);
    }

    private static async Task<string> AsegurarPeriodoAsync(
        SqliteConnection conexion,
        string ejercicioId,
        int mes,
        string estado,
        CancellationToken ct)
    {
        var existente = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes;",
            new { ejercicioId, mes },
            cancellationToken: ct));

        if (existente is not null)
        {
            return existente;
        }

        var id = Guid.CreateVersion7().ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@id, @ejercicioId, @mes, @estado);
            """,
            new { id, ejercicioId, mes, estado },
            cancellationToken: ct));
        return id;
    }

    private async Task<Guid> CrearArqueoConDiferenciaAsync(
        SqliteConnection conexion,
        ActorPrueba realizador,
        ActorPrueba testigo,
        CancellationToken ct)
    {
        var cajaId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT caja_id FROM tes_caja LIMIT 1;",
            cancellationToken: ct));
        if (cajaId is null)
        {
            var institucionId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
                "SELECT institucion_id FROM reg_institucion LIMIT 1;",
                cancellationToken: ct));
            var oficinaId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
                "SELECT oficina_id FROM reg_oficina LIMIT 1;",
                cancellationToken: ct));
            if (oficinaId is null)
            {
                oficinaId = Guid.CreateVersion7().ToString("D");
                var parroquiaId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
                    "SELECT parroquia_id FROM reg_parroquia LIMIT 1;",
                    cancellationToken: ct));
                if (parroquiaId is null)
                {
                    parroquiaId = "170150";
                    await conexion.ExecuteAsync(new CommandDefinition(
                        """
                        INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                        INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                        INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170150', '1701', 'Quito', 'URBANA');
                        """,
                        cancellationToken: ct));
                }

                await conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
                    VALUES (@oficinaId, @institucionId, @parroquiaId, 'OF-001', 'Av. Principal 123', 1);
                    """,
                    new { oficinaId, institucionId, parroquiaId },
                    cancellationToken: ct));
            }

            cajaId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
                VALUES (@cajaId, @oficinaId, 'VENTANILLA', 1000000);
                """,
                new { cajaId, oficinaId },
                cancellationToken: ct));
        }

        var arqueoId = Guid.CreateVersion7();
        using (SesionActual.Establecer(realizador.UsuarioId, "contador-1", realizador.SesionId, ["CONTADOR"]))
        {
            using var cnArqueo = CrearFabrica().AbrirSinVerificar();
            await cnArqueo.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO tes_arqueo_caja (
                    arqueo_id, caja_id, turno_id, tipo, fecha_hora,
                    total_sistema, total_fisico, diferencia, resultado,
                    realizado_por, testigo_id, archivo_id, asiento_id, justificacion
                ) VALUES (
                    @arqueoId, @cajaId, NULL, 'SORPRESIVO', '2026-11-26T18:00:00.000Z',
                    10000, 7500, -2500, 'FALTANTE',
                    @realizadoPor, @testigoId, NULL, NULL, 'Faltante detectado en arqueo sorpresivo'
                );
                """,
                new
                {
                    arqueoId = arqueoId.ToString("D"),
                    cajaId,
                    realizadoPor = realizador.UsuarioId.ToString("D"),
                    testigoId = testigo.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));
        }

        return arqueoId;
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(
        ActorPrueba Contador1,
        ActorPrueba Contador2,
        Guid PeriodoAbiertoId,
        Guid PeriodoCerradoId,
        Guid CuentaMovimientoDebeId,
        Guid CuentaMovimientoHaberId,
        Guid CuentaGrupoId,
        Guid ArqueoConDiferenciaId);
}
