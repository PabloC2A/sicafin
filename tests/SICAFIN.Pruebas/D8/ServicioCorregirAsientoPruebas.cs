using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D8;

[Trait("Historia", "SCRUM-54")]
public sealed class ServicioCorregirAsientoPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaNoviembre = new(2026, 11, 26);

    public ServicioCorregirAsientoPruebas() =>
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

    [Fact]
    [Trait("Criterio", "SCRUM-54/CA-1")]
    [Trait("Criterio", "SCRUM-54/CA-3")]
    [Trait("Criterio", "SCRUM-54/CA-4")]
    public async Task CorregirAsiento_BorradorLoAnulaConIdempotenciaYBitacoraEncadenada()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var manual = CrearServicioManual();
        var servicio = CrearServicioCorreccion();

        AsientoManualDto borrador;
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var registro = await manual.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    FechaNoviembre,
                    "DIARIO",
                    "Borrador con monto equivocado",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, 4000, 0, Referencia: "Debe"),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, 4000, Referencia: "Haber"),
                    ],
                    ctx.PeriodoAbiertoId),
                ct);
            Assert.True(registro.Exito, registro.EsFallo ? registro.Error.Mensaje : string.Empty);
            borrador = registro.Datos!;

            var cmdId = Guid.CreateVersion7();
            var solicitud = new CorregirAsientoComando(cmdId, borrador.AsientoId, "Monto digitado por error");

            var primero = await servicio.CorregirAsiento(solicitud, ct);
            Assert.True(primero.Exito, primero.EsFallo ? primero.Error.Mensaje : string.Empty);
            Assert.Equal("ANULADO", primero.Datos!.Accion);
            Assert.Equal("ANULADO", primero.Datos.Estado);
            Assert.Equal(borrador.AsientoId, primero.Datos.AsientoOriginalId);
            Assert.Equal(borrador.AsientoId, primero.Datos.AsientoResultanteId);

            // CA-3: comando repetido devuelve el resultado original sin duplicar.
            var repetido = await servicio.CorregirAsiento(solicitud, ct);
            Assert.True(repetido.Exito);
            Assert.Equal(primero.Datos.AsientoResultanteId, repetido.Datos!.AsientoResultanteId);
            Assert.Equal("ANULADO", repetido.Datos.Estado);

            // Un borrador ya anulado no puede volver a corregirse (E-CON-002).
            var segundoIntento = await servicio.CorregirAsiento(
                new CorregirAsientoComando(Guid.CreateVersion7(), borrador.AsientoId, "Reintento"),
                ct);
            Assert.True(segundoIntento.EsFallo);
            Assert.Equal(CodigosError.Con002, segundoIntento.Error.Codigo);
        }

        Assert.Equal("ANULADO", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;",
            new { id = borrador.AsientoId.ToString("D") },
            cancellationToken: ct)));

        // CA-4: bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-54/CA-1")]
    [Trait("Criterio", "SCRUM-54/CA-3")]
    [Trait("Criterio", "SCRUM-54/CA-4")]
    public async Task CorregirAsiento_AprobadoGeneraReversoEspejoYAprobacionPorSegundaPersona()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var manual = CrearServicioManual();
        var servicio = CrearServicioCorreccion();

        var original = await CrearYAprobarAsientoAsync(manual, ctx, 6500, ct);

        CorreccionAsientoDto reversoBorrador;
        var cmdRevertir = Guid.CreateVersion7();
        var solicitudRevertir = new CorregirAsientoComando(
            cmdRevertir,
            original.AsientoId,
            "Cuenta contable incorrecta en asiento aprobado",
            FechaNoviembre,
            ctx.PeriodoAbiertoId);

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var creado = await servicio.CorregirAsiento(solicitudRevertir, ct);
            Assert.True(creado.Exito, creado.EsFallo ? creado.Error.Mensaje : string.Empty);
            reversoBorrador = creado.Datos!;

            Assert.Equal("REVERSO_CREADO", reversoBorrador.Accion);
            Assert.Equal("REVERSO", reversoBorrador.Tipo);
            Assert.Equal("BORRADOR", reversoBorrador.Estado);
            Assert.Equal(original.AsientoId, reversoBorrador.RevierteAsientoId);
            Assert.Equal(original.TotalHaberCentavos, reversoBorrador.TotalDebeCentavos);
            Assert.Equal(original.TotalDebeCentavos, reversoBorrador.TotalHaberCentavos);
            Assert.True(reversoBorrador.Cuadra);
            Assert.Equal(2, reversoBorrador.Lineas.Count);

            // CA-3: comando repetido devuelve el mismo reverso sin duplicar.
            var repetido = await servicio.CorregirAsiento(solicitudRevertir, ct);
            Assert.True(repetido.Exito);
            Assert.Equal(reversoBorrador.AsientoResultanteId, repetido.Datos!.AsientoResultanteId);

            // Con exige_aprobacion_asiento = 1, el mismo contador no puede aprobar su reverso (R-05).
            var autoAprobacion = await servicio.AprobarAsiento(
                new AprobarReversoAsientoComando(Guid.CreateVersion7(), reversoBorrador.AsientoResultanteId),
                ct);
            Assert.True(autoAprobacion.EsFallo);
            Assert.Equal(CodigosError.Con006, autoAprobacion.Error.Codigo);
        }

        // Un contador distinto aprueba el reverso (CA-1).
        var cmdAprobar = Guid.CreateVersion7();
        var solicitudAprobar = new AprobarReversoAsientoComando(cmdAprobar, reversoBorrador.AsientoResultanteId);
        using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
        {
            var aprobado = await servicio.AprobarAsiento(solicitudAprobar, ct);
            Assert.True(aprobado.Exito, aprobado.EsFallo ? aprobado.Error.Mensaje : string.Empty);
            Assert.Equal("REVERSO_APROBADO", aprobado.Datos!.Accion);
            Assert.Equal("APROBADO", aprobado.Datos.Estado);
            Assert.Equal(ctx.Contador2.UsuarioId, aprobado.Datos.AprobadoPor);
            Assert.False(aprobado.Datos.ExcepcionSinSegundaPersona);

            // CA-3: repetir aprobación devuelve el resultado original.
            var aprobadoRepetido = await servicio.AprobarAsiento(solicitudAprobar, ct);
            Assert.True(aprobadoRepetido.Exito);
            Assert.Equal(aprobado.Datos.AsientoResultanteId, aprobadoRepetido.Datos!.AsientoResultanteId);
            Assert.Equal("APROBADO", aprobadoRepetido.Datos.Estado);
        }

        // Verificar que solo existe un reverso aprobado y el original sigue aprobado.
        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_asiento_contable WHERE revierte_asiento_id = @orig AND estado = 'APROBADO';",
            new { orig = original.AsientoId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal("APROBADO", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_asiento_contable WHERE asiento_id = @orig;",
            new { orig = original.AsientoId.ToString("D") },
            cancellationToken: ct)));

        // CA-4: bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-54/CA-1")]
    [Trait("Criterio", "SCRUM-54/CA-4")]
    public async Task AprobarReverso_ConExcepcionR05Desactivada_ExigeJustificacionYRegistraBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct, exigeAprobacionAsiento: false);
        var manual = CrearServicioManual();
        var servicio = CrearServicioCorreccion();

        var original = await CrearYAprobarAsientoAsync(manual, ctx, 3200, ct);

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var reverso = await servicio.CorregirAsiento(
                new CorregirAsientoComando(
                    Guid.CreateVersion7(),
                    original.AsientoId,
                    "Corrección en caja unipersonal",
                    FechaNoviembre,
                    ctx.PeriodoAbiertoId),
                ct);
            Assert.True(reverso.Exito, reverso.EsFallo ? reverso.Error.Mensaje : string.Empty);

            var sinJustificacion = await servicio.AprobarAsiento(
                new AprobarReversoAsientoComando(Guid.CreateVersion7(), reverso.Datos!.AsientoResultanteId, " "),
                ct);
            Assert.True(sinJustificacion.EsFallo);
            Assert.Equal("E-CON-EXCEPCION-JUSTIFICACION", sinJustificacion.Error.Codigo);

            var conJustificacion = await servicio.AprobarAsiento(
                new AprobarReversoAsientoComando(
                    Guid.CreateVersion7(),
                    reverso.Datos.AsientoResultanteId,
                    "Caja comunitaria con único contador autorizado por consejo"),
                ct);
            Assert.True(conJustificacion.Exito, conJustificacion.EsFallo ? conJustificacion.Error.Mensaje : string.Empty);
            Assert.Equal("APROBADO", conJustificacion.Datos!.Estado);
            Assert.True(conJustificacion.Datos.ExcepcionSinSegundaPersona);
            Assert.Equal(ctx.Contador1.UsuarioId, conJustificacion.Datos.AprobadoPor);

            Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
                """
                SELECT count(*)
                FROM aud_bitacora_auditoria
                WHERE tabla = 'con_asiento_contable'
                  AND registro_id = @id
                  AND valor_nuevo LIKE '%R-05_APROBACION_ASIENTO_MISMO_USUARIO%';
                """,
                new { id = reverso.Datos.AsientoResultanteId.ToString("D") },
                cancellationToken: ct)));
        }

        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-54/CA-2")]
    [Trait("Criterio", "SCRUM-54/CA-4")]
    public async Task DisparadoresDeAsientoYGenericos_TraducenCadaRechazoACodigoFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var manual = CrearServicioManual();
        var servicio = CrearServicioCorreccion();
        var traductor = new TraductorErrores();

        var aprobado = await CrearYAprobarAsientoAsync(manual, ctx, 5000, ct);

        // Rechazos de servicio con códigos funcionales para periodo cerrado (E-CON-008) y fecha fuera de periodo (E-CON-017).
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var enCerrado = await servicio.CorregirAsiento(
                new CorregirAsientoComando(
                    Guid.CreateVersion7(),
                    aprobado.AsientoId,
                    "Intento en periodo cerrado",
                    new DateOnly(2026, 10, 15),
                    ctx.PeriodoCerradoId),
                ct);
            Assert.True(enCerrado.EsFallo);
            Assert.Equal(CodigosError.Con008, enCerrado.Error.Codigo);

            var fechaFuera = await servicio.CorregirAsiento(
                new CorregirAsientoComando(
                    Guid.CreateVersion7(),
                    aprobado.AsientoId,
                    "Intento fecha fuera de periodo",
                    new DateOnly(2026, 10, 15),
                    ctx.PeriodoAbiertoId),
                ct);
            Assert.True(fechaFuera.EsFallo);
            Assert.Equal(CodigosError.Con017, fechaFuera.Error.Codigo);
        }

        // Provocar directamente cada disparador listado en SCRUM-54/CA-2 y verificar traducción E-…
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            using var cn = CrearFabrica().AbrirSinVerificar();
            var hashDummy = new string('a', 64);

            // 1. trg_con_asiento_contable__estado -> E-CON-002 (aprobado -> anulado).
            var exEstado = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "UPDATE con_asiento_contable SET estado = 'ANULADO' WHERE asiento_id = @id;",
                    new { id = aprobado.AsientoId.ToString("D") }));
            Assert.Equal(CodigosError.Con002, traductor.Traducir(exEstado).Codigo);

            // 2. trg_con_asiento_contable__periodo_abierto -> E-CON-008.
            var exPeriodo = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO con_asiento_contable (
                        asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                        total_debe, total_haber, estado, elaborado_por, hash_registro
                    ) VALUES (
                        @id, 'ASI-TRG-54-001', @periodo, '2026-10-15', 'DIARIO', 'MANUAL', 'Periodo cerrado',
                        1000, 1000, 'BORRADOR', @usuario, @hash
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        periodo = ctx.PeriodoCerradoId.ToString("D"),
                        usuario = ctx.Contador1.UsuarioId.ToString("D"),
                        hash = hashDummy,
                    }));
            Assert.Equal(CodigosError.Con008, traductor.Traducir(exPeriodo).Codigo);

            // 3. trg_con_asiento_contable__fecha_en_periodo -> E-CON-017.
            var exFecha = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO con_asiento_contable (
                        asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                        total_debe, total_haber, estado, elaborado_por, hash_registro
                    ) VALUES (
                        @id, 'ASI-TRG-54-002', @periodo, '2026-10-15', 'DIARIO', 'MANUAL', 'Fecha fuera',
                        1000, 1000, 'BORRADOR', @usuario, @hash
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        periodo = ctx.PeriodoAbiertoId.ToString("D"),
                        usuario = ctx.Contador1.UsuarioId.ToString("D"),
                        hash = hashDummy,
                    }));
            Assert.Equal(CodigosError.Con017, traductor.Traducir(exFecha).Codigo);

            // Crear un borrador para probar reverso de no aprobado y partida doble.
            var borradorId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, hash_registro
                ) VALUES (
                    @id, 'ASI-TRG-54-003', @periodo, '2026-11-26', 'DIARIO', 'MANUAL', 'Borrador sin lineas',
                    1000, 1000, 'BORRADOR', @usuario, @hash
                );
                """,
                new
                {
                    id = borradorId,
                    periodo = ctx.PeriodoAbiertoId.ToString("D"),
                    usuario = ctx.Contador1.UsuarioId.ToString("D"),
                    hash = hashDummy,
                });

            // 4. trg_con_asiento_contable__reverso_de_aprobado -> E-CON-003.
            var exReversoNoAprobado = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO con_asiento_contable (
                        asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                        total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro
                    ) VALUES (
                        @id, 'ASI-TRG-54-004', @periodo, '2026-11-26', 'REVERSO', 'MANUAL', 'Reverso de borrador',
                        1000, 1000, 'BORRADOR', @orig, 'Motivo', @usuario, @hash
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        periodo = ctx.PeriodoAbiertoId.ToString("D"),
                        orig = borradorId,
                        usuario = ctx.Contador1.UsuarioId.ToString("D"),
                        hash = hashDummy,
                    }));
            Assert.Equal(CodigosError.Con003, traductor.Traducir(exReversoNoAprobado).Codigo);

            // 5. trg_con_asiento_contable__reverso_espejo -> E-CON-004.
            var reversoMaloId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro
                ) VALUES (
                    @id, 'ASI-TRG-54-005', @periodo, '2026-11-26', 'REVERSO', 'MANUAL', 'Reverso no espejo',
                    5000, 5000, 'BORRADOR', @orig, 'Motivo espejo', @usuario, @hash
                );
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
                VALUES (@d1, @id, @cDebe, NULL, 5000, 0, NULL),
                       (@d2, @id, @cHaber, NULL, 0, 5000, NULL);
                """,
                new
                {
                    id = reversoMaloId,
                    periodo = ctx.PeriodoAbiertoId.ToString("D"),
                    orig = aprobado.AsientoId.ToString("D"),
                    usuario = ctx.Contador1.UsuarioId.ToString("D"),
                    hash = hashDummy,
                    d1 = Guid.CreateVersion7().ToString("D"),
                    d2 = Guid.CreateVersion7().ToString("D"),
                    cDebe = ctx.CuentaMovimientoDebeId.ToString("D"),
                    cHaber = ctx.CuentaMovimientoHaberId.ToString("D"),
                });

            using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
            {
                var exEspejo = Assert.Throws<SqliteException>(() =>
                    cn.Execute(
                        "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @usuario WHERE asiento_id = @id;",
                        new { id = reversoMaloId, usuario = ctx.Contador2.UsuarioId.ToString("D") }));
                Assert.Equal(CodigosError.Con004, traductor.Traducir(exEspejo).Codigo);

                // 6. trg_con_asiento_contable__partida_doble -> E-CON-005.
                var exPartida = Assert.Throws<SqliteException>(() =>
                    cn.Execute(
                        "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @usuario WHERE asiento_id = @id;",
                        new { id = borradorId, usuario = ctx.Contador2.UsuarioId.ToString("D") }));
                Assert.Equal(CodigosError.Con005, traductor.Traducir(exPartida).Codigo);
            }

            // 7. Genérico «Sin borrado» -> E-DAT-001.
            var exBorrado = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "DELETE FROM con_asiento_contable WHERE asiento_id = @id;",
                    new { id = aprobado.AsientoId.ToString("D") }));
            Assert.Equal(CodigosError.Dat001, traductor.Traducir(exBorrado).Codigo);

            // 8. Genérico «Inmutable» -> E-DAT-002.
            var exInmutable = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    "UPDATE con_asiento_contable SET glosa = 'Alterada' WHERE asiento_id = @id;",
                    new { id = aprobado.AsientoId.ToString("D") }));
            Assert.Equal(CodigosError.Dat002, traductor.Traducir(exInmutable).Codigo);
        }

        // CA-4: bitácora encadenada intacta.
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

    private ServicioRegistrarAsientoManual CrearServicioManual()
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

    private ServicioCorregirAsiento CrearServicioCorreccion()
    {
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(CrearFabrica(), traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(unidad, traductor);
        return new ServicioCorregirAsiento(
            ejecutor,
            new AsientoContableRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            TimeProvider.System);
    }

    private static async Task<AsientoManualDto> CrearYAprobarAsientoAsync(
        ServicioRegistrarAsientoManual manual,
        EscenarioPrueba ctx,
        long montoCentavos,
        CancellationToken ct)
    {
        AsientoManualDto borrador;
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador-1", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var reg = await manual.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    FechaNoviembre,
                    "AJUSTE",
                    "Asiento original aprobado para corrección",
                    [
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoDebeId, montoCentavos, 0, Referencia: "Debe"),
                        new LineaAsientoManualEntrada(ctx.CuentaMovimientoHaberId, 0, montoCentavos, Referencia: "Haber"),
                    ],
                    ctx.PeriodoAbiertoId),
                ct);
            Assert.True(reg.Exito, reg.EsFallo ? reg.Error.Mensaje : string.Empty);
            borrador = reg.Datos!;
        }

        using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador-2", ctx.Contador2.SesionId, ["CONTADOR"]))
        {
            var apr = await manual.AprobarAsiento(
                new AprobarAsientoManualComando(Guid.CreateVersion7(), borrador.AsientoId),
                ct);
            Assert.True(apr.Exito, apr.EsFallo ? apr.Error.Mensaje : string.Empty);
            return apr.Datos!;
        }
    }

    private static async Task<EscenarioPrueba> PrepararEscenarioAsync(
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
            VALUES (@rolId, @permisoManual, 0),
                   (@rolId, @permisoCorregir, 0);
            """,
            new
            {
                rolId = rolContadorId,
                permisoManual = ServicioRegistrarAsientoManual.PermisoRegistrarAsientoManual,
                permisoCorregir = ServicioCorregirAsiento.PermisoCorregirAsiento,
            },
            cancellationToken: ct));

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

        return new EscenarioPrueba(
            contador1,
            contador2,
            Guid.Parse(periodoAbiertoId),
            Guid.Parse(periodoCerradoId),
            Guid.Parse(cuentasMovimiento[0]),
            Guid.Parse(cuentasMovimiento[1]));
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

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(
        ActorPrueba Contador1,
        ActorPrueba Contador2,
        Guid PeriodoAbiertoId,
        Guid PeriodoCerradoId,
        Guid CuentaMovimientoDebeId,
        Guid CuentaMovimientoHaberId);
}
