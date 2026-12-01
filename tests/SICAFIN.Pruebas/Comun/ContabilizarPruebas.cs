using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Comun;

[Trait("Historia", "SCRUM-83")]
public sealed class ContabilizarPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    private static readonly Guid CuentaEfectivo = Guid.Parse("e8cbb0d6-5969-5ede-9fee-e2cac0bee255");     // 110105 movimiento=1
    private static readonly Guid CuentaAhorro = Guid.Parse("27b70578-b359-529a-ba71-b7841e92c041");       // 210135 movimiento=1
    private static readonly Guid CuentaGrupoSinMov = Guid.Parse("a5059515-9d9b-5a35-8445-67e76b4581fa");  // 1 ACTIVO movimiento=0

    private static readonly Guid TipoDepositoAhorro = Guid.Parse("2dd7baee-1f47-547f-a714-53cb4ad3d8e7");  // DEP_AHO efectivo=1
    private static readonly Guid TipoRetiroAhorro = Guid.Parse("b2b741e1-404d-5647-8ca0-f06f78a8189f");    // RET_AHO efectivo=1 doble_firma=1
    private static readonly Guid TipoCapitalizacion = Guid.Parse("3a1d7d2a-3dda-5e6b-8272-dfc0c5c10c32");  // CAPITALIZACION efectivo=0

    private (Contabilizar Servicio, UnidadDeTrabajo Unidad, SesionActual Sesion, List<string> LogsMotor) CrearServicio(TimeProvider? reloj = null)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var logsMotor = new List<string>();
        var relojReal = reloj ?? new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
        var traductor = new TraductorErrores((c, m, d) => logsMotor.Add($"{c} ({m}): {d}"));
        var unidad = new UnidadDeTrabajo(fabrica, traductor, relojReal);
        var sesion = new SesionActual();
        var servicio = new Contabilizar(
            unidad,
            sesion,
            traductor,
            relojReal,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        return (servicio, unidad, sesion, logsMotor);
    }

    private EscenarioBase SembrarEscenario(string estadoPeriodo = "ABIERTO", Guid? cuentaDebeMatriz = null)
    {
        var personaCajeroId = Guid.CreateVersion7();
        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var institucionId = Guid.CreateVersion7();
        var oficinaId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var matrizDepId = Guid.CreateVersion7();
        var matrizCapId = Guid.CreateVersion7();

        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);

            var ahoraUtc = "2026-11-26T10:00:00.000Z";
            var hCajero = Convert.ToHexStringLower(SHA256.HashData(sesionCajeroId.ToByteArray()));
            cn.Execute(
                """
                INSERT INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170101', '1701', 'Centro', 'URBANA');

                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
                ) VALUES (
                    @institucionId, '1790000000001', 'Caja Comunal Prueba', 'COMUNAL', 'SEPS-PRB-001', '2023-01-01',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec'
                );

                INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
                VALUES (@oficinaId, @institucionId, '170101', 'OF-001', 'Calle Principal 123', 1);

                INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
                VALUES (@cajaId, @oficinaId, 'VENTANILLA', 5000000);

                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaCajeroId, 'N', 'C', '1710000001', 'Ana', 'Cajero',
                    '1992-03-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 90000, 0, @ahoraUtc
                );

                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @cajeroId, @personaCajeroId, @nombreCajero, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, 'ACTIVO', '2026-01-01'
                );

                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesionCajeroId, @cajeroId, @ahoraUtc, '127.0.0.1', 'Caja-1', 'EXITO', @hCajero);

                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turnoId, @cajaId, @cajeroId, '2026-11-26', 10000, 10000, 'ABIERTO');

                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaSocioId, 'N', 'C', '1710000002', 'Luis', 'Socio',
                    '1988-07-15', 'M', 'CASADO', 'ECU', 'ECU', 'SECUNDARIA',
                    'AGRICULTOR', 'AGRICULTURA', 60000, 0, @ahoraUtc
                );

                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socioId, @personaSocioId, 'SOC-0001', '2024-01-15', 'ACTIVO', 0);

                INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
                VALUES (@ejercicioId, 2026, 'ABIERTO');

                INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre)
                VALUES (
                    @periodoId, @ejercicioId, 11, @estadoPeriodo,
                    CASE WHEN @estadoPeriodo = 'ABIERTO' THEN NULL ELSE @usuarioSistema END,
                    CASE WHEN @estadoPeriodo = 'ABIERTO' THEN NULL ELSE @ahoraUtc END
                );

                INSERT INTO con_matriz_contable (
                    matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                    cuenta_debe_id, cuenta_haber_id, vigente_desde
                ) VALUES (
                    @matrizDepId, @tipoDep, NULL, NULL, NULL, NULL,
                    @cuentaDebe, @cuentaAhorro, '2026-01-01'
                );

                INSERT INTO con_matriz_contable (
                    matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                    cuenta_debe_id, cuenta_haber_id, vigente_desde
                ) VALUES (
                    @matrizCapId, @tipoCap, NULL, NULL, NULL, NULL,
                    @cuentaEfectivo, @cuentaAhorro, '2026-01-01'
                );
                """,
                new
                {
                    institucionId = institucionId.ToString("D"),
                    oficinaId = oficinaId.ToString("D"),
                    cajaId = cajaId.ToString("D"),
                    personaCajeroId = personaCajeroId.ToString("D"),
                    cajeroId = cajeroId.ToString("D"),
                    nombreCajero = "cajero_" + cajeroId.ToString("N")[..8],
                    sesionCajeroId = sesionCajeroId.ToString("D"),
                    hCajero,
                    turnoId = turnoId.ToString("D"),
                    personaSocioId = personaSocioId.ToString("D"),
                    socioId = socioId.ToString("D"),
                    ejercicioId = ejercicioId.ToString("D"),
                    periodoId = periodoId.ToString("D"),
                    estadoPeriodo,
                    matrizDepId = matrizDepId.ToString("D"),
                    matrizCapId = matrizCapId.ToString("D"),
                    tipoDep = TipoDepositoAhorro.ToString("D"),
                    tipoCap = TipoCapitalizacion.ToString("D"),
                    cuentaDebe = (cuentaDebeMatriz ?? CuentaEfectivo).ToString("D"),
                    cuentaEfectivo = CuentaEfectivo.ToString("D"),
                    cuentaAhorro = CuentaAhorro.ToString("D"),
                    usuarioSistema = UsuarioSistema.ToString("D"),
                    ahoraUtc,
                },
                tx);

            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }

        return new EscenarioBase(cajeroId, sesionCajeroId, turnoId, socioId, periodoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-1")]
    public async Task Ejecutar_InsertaAsientoYApruebaAntesDeTransaccion_EsIdempotenteYDejaVistaVacia()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenario();
        var (servicio, _, sesion, logsMotor) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.CajeroId, "cajero", escenario.SesionCajeroId, ["CAJERO"]);

        var comandoId = Guid.CreateVersion7();
        var comando = new ComandoContabilizacion(
            comandoId,
            "DepositarAhorroPrueba",
            new SolicitudContabilizacion(
                TipoDepositoAhorro,
                Dinero.DeDolares(125.50m),
                "Depósito inicial en efectivo | libre",
                TurnoId: escenario.TurnoId,
                SocioId: escenario.SocioId,
                DocumentoSoporte: "PAP-001"),
            HuellaEfectos: "{\"cuenta\":\"CTA-001\",\"monto\":12550}");

        var vioAsientoYTransaccionEnTx = false;
        Guid? sesionDentroDeEfectos = null;

        var primero = await servicio.Ejecutar(
            comando,
            async (tx, res, token) =>
            {
                sesionDentroDeEfectos = sesion.SesionId;
                var asientoEstado = await tx.Conexion.QuerySingleAsync<string>(
                    new CommandDefinition(
                        "SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;",
                        new { id = res.AsientoId.ToString("D") },
                        tx.Transaccion,
                        cancellationToken: token));
                var txEstado = await tx.Conexion.QuerySingleAsync<string>(
                    new CommandDefinition(
                        "SELECT estado FROM tes_transaccion WHERE transaccion_id = @id;",
                        new { id = res.TransaccionId.ToString("D") },
                        tx.Transaccion,
                        cancellationToken: token));
                await tx.Conexion.ExecuteAsync(
                    new CommandDefinition(
                        "UPDATE tes_turno_caja SET saldo_sistema = saldo_sistema + @monto WHERE turno_id = @turnoId;",
                        new { monto = res.ValorCentavos, turnoId = escenario.TurnoId.ToString("D") },
                        tx.Transaccion,
                        cancellationToken: token));
                vioAsientoYTransaccionEnTx = asientoEstado == "APROBADO" && txEstado == "V";
                return Resultado.Exito();
            },
            ct);

        Assert.True(primero.EsExito, primero.EsFallo ? $"{primero.Error.Codigo}: {primero.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
        Assert.True(vioAsientoYTransaccionEnTx);
        Assert.Equal(escenario.SesionCajeroId, sesionDentroDeEfectos);
        Assert.Equal(FechaOperativaSemilla, primero.Valor.FechaContable);
        Assert.Equal(12_550L, primero.Valor.ValorCentavos);

        // Reintento idempotente con mismo ComandoId e intención idéntica devuelve el resultado original sin duplicar.
        var repetido = await servicio.Ejecutar(comando, ct: ct);
        Assert.True(repetido.EsExito);
        Assert.Equal(primero.Valor, repetido.Valor);

        // Reutilizar el mismo ComandoId con distinta intención o distinta huella de efectos se rechaza.
        var conflictoEfectos = await servicio.Ejecutar(
            comando with { HuellaEfectos = "{\"cuenta\":\"CTA-002\",\"monto\":12550}" },
            ct: ct);
        Assert.True(conflictoEfectos.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoEfectos.Error.Codigo);

        var distinto = new ComandoContabilizacion(
            comandoId,
            "DepositarAhorroPrueba",
            comando.Solicitud with { Valor = Dinero.DeDolares(200m) },
            comando.HuellaEfectos);
        var conflicto = await servicio.Ejecutar(distinto, ct: ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        var tipoAsientoDistinto = new ComandoContabilizacion(
            comandoId,
            "DepositarAhorroPrueba",
            comando.Solicitud with { TipoAsiento = TipoAsiento.Ajuste },
            comando.HuellaEfectos);
        var conflictoTipo = await servicio.Ejecutar(tipoAsientoDistinto, ct: ct);
        Assert.True(conflictoTipo.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoTipo.Error.Codigo);

        // Operación sin efectivo acepta turno_id nulo.
        var sinEfectivo = await servicio.Ejecutar(
            new ComandoContabilizacion(
                Guid.CreateVersion7(),
                "CapitalizarPrueba",
                new SolicitudContabilizacion(
                    TipoCapitalizacion,
                    Dinero.DeDolares(15m),
                    "Capitalización mensual",
                    TurnoId: null,
                    SocioId: escenario.SocioId)),
            ct: ct);
        Assert.True(sinEfectivo.EsExito);

        using var cn = AbrirConexion();
        Assert.Equal(22_550L, await cn.ExecuteScalarAsync<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @turnoId;",
            new { turnoId = escenario.TurnoId.ToString("D") }));
        Assert.Equal(2L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_contable;"));
        Assert.Equal(4L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_detalle;"));
        Assert.Equal(2L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public async Task Ejecutar_PeriodoCerradoFalloDeDisparadorOFalloEnEfectos_RevierteTodoYRestauraSesion()
    {
        var ct = TestContext.Current.CancellationToken;

        // 1) Periodo contable cerrado -> E-CON-008 y cero escrituras.
        var escenarioCerrado = SembrarEscenario(estadoPeriodo: "CERRADO");
        var (servicio, _, sesion, _) = CrearServicio();
        using (SesionActual.Establecer(escenarioCerrado.CajeroId, "cajero", escenarioCerrado.SesionCajeroId, ["CAJERO"]))
        {
            var resCerrado = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "DepositoPeriodoCerrado",
                    new SolicitudContabilizacion(
                        TipoDepositoAhorro,
                        Dinero.DeDolares(10m),
                        "Periodo cerrado",
                        TurnoId: escenarioCerrado.TurnoId,
                        SocioId: escenarioCerrado.SocioId)),
                ct: ct);

            Assert.True(resCerrado.EsFallo);
            Assert.Equal(CodigosError.Con008, resCerrado.Error.Codigo);
            Assert.Equal(escenarioCerrado.SesionCajeroId, sesion.SesionId);
            Assert.False(sesion.EsSistema);
        }

        using (var cnCerrado = AbrirConexion())
        {
            Assert.Equal(0L, await cnCerrado.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_contable;"));
            Assert.Equal(0L, await cnCerrado.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
            Assert.Equal(0L, await cnCerrado.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado;"));
        }

        // 2) Fallo en registrarEfectos posterior a escribir en BD y a insertar tes_transaccion -> rollback de los 4.
        using (var otraCopia = new ContabilizarPruebas())
        {
            var esc = otraCopia.SembrarEscenario();
            var (srv2, _, ses2, _) = otraCopia.CrearServicio();
            using var amb2 = SesionActual.Establecer(esc.CajeroId, "cajero", esc.SesionCajeroId, ["CAJERO"]);

            var fallido = await srv2.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "DepositoConFalloEnEfecto",
                    new SolicitudContabilizacion(
                        TipoDepositoAhorro,
                        Dinero.DeDolares(25m),
                        "Fallo posterior",
                        TurnoId: esc.TurnoId,
                        SocioId: esc.SocioId)),
                async (tx, res, token) =>
                {
                    await tx.Conexion.ExecuteAsync(
                        new CommandDefinition(
                            "UPDATE tes_turno_caja SET saldo_sistema = saldo_sistema + @monto WHERE turno_id = @turnoId;",
                            new { monto = res.ValorCentavos, turnoId = esc.TurnoId.ToString("D") },
                            tx.Transaccion,
                            cancellationToken: token));
                    return Error.Funcional("E-PRB-EFECTO", "Fallo inducido");
                },
                ct);

            Assert.True(fallido.EsFallo);
            Assert.Equal("E-PRB-EFECTO", fallido.Error.Codigo);
            Assert.Equal(esc.SesionCajeroId, ses2.SesionId);
            Assert.False(ses2.EsSistema);

            using var cn2 = otraCopia.AbrirConexion();
            Assert.Equal(10_000L, await cn2.ExecuteScalarAsync<long>(
                "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @turnoId;",
                new { turnoId = esc.TurnoId.ToString("D") }));
            Assert.Equal(0L, await cn2.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_contable;"));
            Assert.Equal(0L, await cn2.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_detalle;"));
            Assert.Equal(0L, await cn2.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
            Assert.Equal(0L, await cn2.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado;"));
        }

        // 3) Rechazo real de SQLite DENTRO del ámbito sistema (cuenta sin movimiento -> E-CON-014):
        //    el bloque finally debe restablecer ctx_sesion() al cajero humano y revertir la tx.
        using var copiaTrigger = new ContabilizarPruebas();
        var escTrig = copiaTrigger.SembrarEscenario(cuentaDebeMatriz: CuentaGrupoSinMov);
        var (srv3, _, ses3, _) = copiaTrigger.CrearServicio();
        using var amb3 = SesionActual.Establecer(escTrig.CajeroId, "cajero", escTrig.SesionCajeroId, ["CAJERO"]);

        var rechazoMotor = await srv3.Ejecutar(
            new ComandoContabilizacion(
                Guid.CreateVersion7(),
                "DepositoCuentaSinMovimiento",
                new SolicitudContabilizacion(
                    TipoDepositoAhorro,
                    Dinero.DeDolares(30m),
                    "Cuenta sin movimiento",
                    TurnoId: escTrig.TurnoId,
                    SocioId: escTrig.SocioId)),
            ct: ct);

        Assert.True(rechazoMotor.EsFallo);
        Assert.Equal(CodigosError.Con014, rechazoMotor.Error.Codigo);
        Assert.Equal(escTrig.SesionCajeroId, ses3.SesionId);
        Assert.Equal(escTrig.SesionCajeroId, SesionActual.ObtenerSesionSql());
        Assert.False(ses3.EsSistema);

        using var cn3 = copiaTrigger.AbrirConexion();
        Assert.Equal(0L, await cn3.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, await cn3.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_detalle;"));
        Assert.Equal(0L, await cn3.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
        Assert.Equal(0L, await cn3.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado;"));
        Assert.Equal(0L, await cn3.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-3")]
    public async Task EjecutarEnTransaccion_ConmutaSoloParaAsiento_YNoConfirmaPorCuentaPropia()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenario();
        var (servicio, unidad, sesion, logsMotor) = CrearServicio();

        // Sin sesión humana activa rechaza con E-SEG-SESION.
        var sinSesion = await servicio.Ejecutar(
            new ComandoContabilizacion(
                Guid.CreateVersion7(),
                "SinSesion",
                new SolicitudContabilizacion(TipoDepositoAhorro, Dinero.DeDolares(10m), "Sin sesión", TurnoId: escenario.TurnoId)),
            ct: ct);
        Assert.True(sinSesion.EsFallo);
        Assert.Equal("E-SEG-SESION", sinSesion.Error.Codigo);

        // Si ya viene en AmbitoSistema directamente, tampoco acepta invocación externa.
        using (sesion.AmbitoSistema())
        {
            var bajoSistema = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "BajoSistema",
                    new SolicitudContabilizacion(TipoDepositoAhorro, Dinero.DeDolares(10m), "Sistema", TurnoId: escenario.TurnoId)),
                ct: ct);
            Assert.True(bajoSistema.EsFallo);
            Assert.Equal("E-SEG-SESION", bajoSistema.Error.Codigo);

            await using var txDirecta = await unidad.Iniciar(ct);
            var enTxBajoSistema = await servicio.EjecutarEnTransaccion(
                txDirecta,
                new SolicitudContabilizacion(TipoDepositoAhorro, Dinero.DeDolares(10m), "Sistema directo", TurnoId: escenario.TurnoId),
                ct);
            Assert.True(enTxBajoSistema.EsFallo);
            Assert.Equal("E-SEG-SESION", enTxBajoSistema.Error.Codigo);
        }

        // EjecutarEnTransaccion bajo sesión de cajero NO hace commit: si el llamador deshace, nada queda grabado.
        using var ambito = SesionActual.Establecer(escenario.CajeroId, "cajero", escenario.SesionCajeroId, ["CAJERO"]);
        await using (var tx = await unidad.Iniciar(ct))
        {
            var res = await servicio.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    TipoDepositoAhorro,
                    Dinero.DeDolares(40m),
                    "Control caller commit",
                    TurnoId: escenario.TurnoId,
                    SocioId: escenario.SocioId),
                ct);

            Assert.True(res.EsExito, res.EsFallo ? $"{res.Error.Codigo}: {res.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
            Assert.Equal(escenario.SesionCajeroId, sesion.SesionId);
            Assert.False(sesion.EsSistema);

            // Al no confirmar tx, DisposeAsync ejecuta ROLLBACK.
        }

        using var cn = AbrirConexion();
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-4")]
    public async Task DepositoDeCajeroAutenticado_AtribuyeAsientoASistemaYTransaccionACajeroEnBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenario();
        var (servicio, _, sesion, logsMotor) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.CajeroId, "cajero", escenario.SesionCajeroId, ["CAJERO"]);

        var comando = new ComandoContabilizacion(
            Guid.CreateVersion7(),
            "DepositarAhorroVentanilla",
            new SolicitudContabilizacion(
                TipoDepositoAhorro,
                Dinero.DeDolares(75m),
                "Depósito de ahorro en ventanilla",
                TurnoId: escenario.TurnoId,
                SocioId: escenario.SocioId,
                DocumentoSoporte: "BOL-2026-0001"));

        var resultado = await servicio.Ejecutar(comando, ct: ct);

        Assert.True(resultado.EsExito, resultado.EsFallo ? $"{resultado.Error.Codigo}: {resultado.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
        Assert.Equal(escenario.SesionCajeroId, sesion.SesionId);
        Assert.False(sesion.EsSistema);

        var r = resultado.Valor;
        using var cn = AbrirConexion();

        // Verificar asiento automático emitido y aprobado por sistema.
        var asiento = await cn.QuerySingleAsync<(string Origen, string Estado, string ElaboradoPor, string AprobadoPor)>(
            """
            SELECT origen AS Origen, estado AS Estado, elaborado_por AS ElaboradoPor, aprobado_por AS AprobadoPor
            FROM con_asiento_contable
            WHERE asiento_id = @id;
            """,
            new { id = r.AsientoId.ToString("D") });
        Assert.Equal("AUTOMATICO", asiento.Origen);
        Assert.Equal("APROBADO", asiento.Estado);
        Assert.Equal(UsuarioSistema.ToString("D"), asiento.ElaboradoPor);
        Assert.Equal(UsuarioSistema.ToString("D"), asiento.AprobadoPor);

        // Verificar transacción vinculada registrada por el cajero humano.
        var txFila = await cn.QuerySingleAsync<(string RegistradoPor, string AsientoId, string TurnoId, long Valor)>(
            """
            SELECT registrado_por AS RegistradoPor, asiento_id AS AsientoId, turno_id AS TurnoId, valor AS Valor
            FROM tes_transaccion
            WHERE transaccion_id = @id;
            """,
            new { id = r.TransaccionId.ToString("D") });
        Assert.Equal(escenario.CajeroId.ToString("D"), txFila.RegistradoPor);
        Assert.Equal(r.AsientoId.ToString("D"), txFila.AsientoId);
        Assert.Equal(escenario.TurnoId.ToString("D"), txFila.TurnoId);
        Assert.Equal(7_500L, txFila.Valor);

        // Verificar bitácora: con_asiento_contable atribuido a la sesión técnica de sistema,
        // y tes_transaccion atribuida a la sesión del cajero humano.
        var sesionesAsiento = (await cn.QueryAsync<string>(
            """
            SELECT sesion_usuario_id
            FROM aud_bitacora_auditoria
            WHERE tabla = 'con_asiento_contable' AND registro_id = @id;
            """,
            new { id = r.AsientoId.ToString("D") })).ToArray();
        Assert.Equal(2, sesionesAsiento.Length); // INSERT BORRADOR + UPDATE APROBADO
        Assert.All(sesionesAsiento, s => Assert.Equal(SesionSistema.ToString("D"), s));

        var sesionesDetalle = (await cn.QueryAsync<string>(
            """
            SELECT b.sesion_usuario_id
            FROM aud_bitacora_auditoria b
            JOIN con_asiento_detalle d ON d.detalle_id = b.registro_id
            WHERE b.tabla = 'con_asiento_detalle' AND d.asiento_id = @id;
            """,
            new { id = r.AsientoId.ToString("D") })).ToArray();
        Assert.Equal(2, sesionesDetalle.Length);
        Assert.All(sesionesDetalle, s => Assert.Equal(SesionSistema.ToString("D"), s));

        var sesionesTransaccion = (await cn.QueryAsync<string>(
            """
            SELECT sesion_usuario_id
            FROM aud_bitacora_auditoria
            WHERE tabla = 'tes_transaccion' AND registro_id = @id;
            """,
            new { id = r.TransaccionId.ToString("D") })).ToArray();
        Assert.Single(sesionesTransaccion);
        Assert.Equal(escenario.SesionCajeroId.ToString("D"), sesionesTransaccion[0]);

        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-4")]
    public void ModuloComun_RegistraContabilizarYSusDependencias()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, new ConfigurationBuilder().Build());

        Assert.Contains(servicios, d => d.ServiceType == typeof(IAsientoContableRepositorio) && d.ImplementationType == typeof(AsientoContableRepositorio));
        Assert.Contains(servicios, d => d.ServiceType == typeof(ITransaccionRepositorio) && d.ImplementationType == typeof(TransaccionRepositorio));
        Assert.Contains(servicios, d => d.ServiceType == typeof(Contabilizar) && d.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public async Task Ejecutar_ReglasSeguridadFechaOperativaTipoAsientoDobleFirmaYErrorAlIniciar_RechazanCorrectamente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenario();
        var (servicio, _, _, _) = CrearServicio();

        using (SesionActual.Establecer(escenario.CajeroId, "cajero", escenario.SesionCajeroId, ["CAJERO"]))
        {
            // 1) FechaContable distinta de reg_fecha_operativa (ADR-036).
            var fechaDistinta = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "FechaDistinta",
                    new SolicitudContabilizacion(
                        TipoDepositoAhorro,
                        Dinero.DeDolares(20m),
                        "Fecha fuera de operativa",
                        TurnoId: escenario.TurnoId,
                        SocioId: escenario.SocioId,
                        FechaContable: FechaOperativaSemilla.AddDays(-1))),
                ct: ct);
            Assert.True(fechaDistinta.EsFallo);
            Assert.Equal(CodigosError.Reg013, fechaDistinta.Error.Codigo);

            // 2) TipoAsiento distinto de Diario bloqueado bajo AmbitoSistema().
            var tipoNoDiario = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "AjusteNoPermitido",
                    new SolicitudContabilizacion(
                        TipoDepositoAhorro,
                        Dinero.DeDolares(20m),
                        "Ajuste en operativa",
                        TurnoId: escenario.TurnoId,
                        SocioId: escenario.SocioId,
                        TipoAsiento: TipoAsiento.Cierre)),
                ct: ct);
            Assert.True(tipoNoDiario.EsFallo);
            Assert.Equal(CodigosError.PersistenciaValidacion, tipoNoDiario.Error.Codigo);

            // 3) Doble firma (RET_AHO): sin solicitud -> E-TES-013; solicitud de otro solicitante -> E-TES-013; con solicitud propia aprobada por supervisor != cajero -> éxito; reutilizar -> E-TES-013.
            var supervisorId = Guid.CreateVersion7();
            var sesionSupervisorId = Guid.CreateVersion7();
            var otroCajeroId = Guid.CreateVersion7();
            var sesionOtroCajeroId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var solicitudAjenaId = Guid.CreateVersion7();
            var previa = SesionDePrueba;
            try
            {
                SesionDePrueba = SesionSistema;
                using (var cnSys = AbrirConexion())
                {
                    await cnSys.ExecuteAsync(
                        """
                        INSERT INTO con_matriz_contable (matriz_id, tipo_id, cuenta_debe_id, cuenta_haber_id, vigente_desde)
                        VALUES (@matrizId, @tipoRet, @cuentaAhorro, @cuentaEfectivo, '2026-01-01');
                        INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                            fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                            actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
                        VALUES (@perSup, 'N', 'C', '1710000009', 'Luis', 'Supervisor', '1985-05-05', 'M', 'SOLTERO', 'ECU', 'ECU',
                            'SUPERIOR', 'DIRECTIVO', 'GESTION', 120000, 0, '2026-11-26T10:00:00.000Z'),
                               (@perOtro, 'N', 'C', '1710000010', 'Ana', 'Cajera', '1991-03-10', 'F', 'SOLTERO', 'ECU', 'ECU',
                            'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-11-26T10:00:00.000Z');
                        INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
                        VALUES (@supId, @perSup, 'supervisor.prb', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA', 0, 'ACTIVO', '2026-01-01'),
                               (@otroId, @perOtro, 'cajero.otro.prb', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA', 0, 'ACTIVO', '2026-01-01');
                        INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                        VALUES (@sesSup, @supId, '2026-11-26T10:00:00.000Z', '127.0.0.1', 'Supervisor-1', 'EXITO', @huellaSup),
                               (@sesOtro, @otroId, '2026-11-26T10:00:00.000Z', '127.0.0.1', 'Caja-2', 'EXITO', @huellaOtro);
                        """,
                        new
                        {
                            matrizId = Guid.CreateVersion7().ToString("D"),
                            tipoRet = TipoRetiroAhorro.ToString("D"),
                            cuentaAhorro = CuentaAhorro.ToString("D"),
                            cuentaEfectivo = CuentaEfectivo.ToString("D"),
                            perSup = Guid.CreateVersion7().ToString("D"),
                            perOtro = Guid.CreateVersion7().ToString("D"),
                            supId = supervisorId.ToString("D"),
                            otroId = otroCajeroId.ToString("D"),
                            sesSup = sesionSupervisorId.ToString("D"),
                            sesOtro = sesionOtroCajeroId.ToString("D"),
                            huellaSup = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                            huellaOtro = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                        });
                }

                SesionDePrueba = escenario.SesionCajeroId;
                using (var cnCaj = AbrirConexion())
                {
                    await cnCaj.ExecuteAsync(
                        """
                        INSERT INTO aud_solicitud_aprobacion (
                            solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id, estado, fecha_solicitud
                        ) VALUES (
                            @solId, 'RetiroAhorro', 'tes_transaccion', 'N/A', @cajeroId, 'PENDIENTE', '2026-11-26T10:05:00.000Z'
                        );
                        """,
                        new { solId = solicitudId.ToString("D"), cajeroId = escenario.CajeroId.ToString("D") });
                }

                SesionDePrueba = sesionOtroCajeroId;
                using (var cnOtro = AbrirConexion())
                {
                    await cnOtro.ExecuteAsync(
                        """
                        INSERT INTO aud_solicitud_aprobacion (
                            solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id, estado, fecha_solicitud
                        ) VALUES (
                            @solId, 'RetiroAhorro', 'tes_transaccion', 'N/A', @otroId, 'PENDIENTE', '2026-11-26T10:05:30.000Z'
                        );
                        """,
                        new { solId = solicitudAjenaId.ToString("D"), otroId = otroCajeroId.ToString("D") });
                }

                SesionDePrueba = sesionSupervisorId;
                using (var cnSup = AbrirConexion())
                {
                    await cnSup.ExecuteAsync(
                        """
                        UPDATE aud_solicitud_aprobacion
                        SET estado = 'APROBADA', aprobador_id = @supId, fecha_resolucion = '2026-11-26T10:06:00.000Z'
                        WHERE solicitud_aprobacion_id IN (@solId, @solAjenaId);
                        """,
                        new { solId = solicitudId.ToString("D"), solAjenaId = solicitudAjenaId.ToString("D"), supId = supervisorId.ToString("D") });
                }
            }
            finally
            {
                SesionDePrueba = previa;
            }

            var sinDobleFirma = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "RetiroSinDobleFirma",
                    new SolicitudContabilizacion(
                        TipoRetiroAhorro,
                        Dinero.DeDolares(15m),
                        "Retiro sin aprobación",
                        TurnoId: escenario.TurnoId,
                        SocioId: escenario.SocioId)),
                ct: ct);
            Assert.True(sinDobleFirma.EsFallo);
            Assert.Equal(CodigosError.Tes013, sinDobleFirma.Error.Codigo);

            var solicitudDeOtroActor = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "RetiroSolicitudAjena",
                    new SolicitudContabilizacion(
                        TipoRetiroAhorro,
                        Dinero.DeDolares(15m),
                        "Retiro con solicitud ajena",
                        TurnoId: escenario.TurnoId,
                        SocioId: escenario.SocioId,
                        SolicitudAprobacionId: solicitudAjenaId)),
                ct: ct);
            Assert.True(solicitudDeOtroActor.EsFallo);
            Assert.Equal(CodigosError.Tes013, solicitudDeOtroActor.Error.Codigo);

            var conDobleFirma = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "RetiroConDobleFirma",
                    new SolicitudContabilizacion(
                        TipoRetiroAhorro,
                        Dinero.DeDolares(15m),
                        "Retiro con doble firma",
                        TurnoId: escenario.TurnoId,
                        SocioId: escenario.SocioId,
                        SolicitudAprobacionId: solicitudId)),
                ct: ct);
            Assert.True(conDobleFirma.EsExito, conDobleFirma.EsFallo ? conDobleFirma.Error.Mensaje : "");

            var solicitudReutilizada = await servicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "RetiroReutilizaFirma",
                    new SolicitudContabilizacion(
                        TipoRetiroAhorro,
                        Dinero.DeDolares(15m),
                        "Intento reutilizar aprobación",
                        TurnoId: escenario.TurnoId,
                        SocioId: escenario.SocioId,
                        SolicitudAprobacionId: solicitudId)),
                ct: ct);
            Assert.True(solicitudReutilizada.EsFallo);
            Assert.Equal(CodigosError.Tes013, solicitudReutilizada.Error.Codigo);
        }

        // 4) Error en unidadDeTrabajo.Iniciar devuelve Error tipado y OperationCanceledException se propaga.
        var sesionActiva = new SesionActual();
        var srvConFalloInicio = new Contabilizar(
            new UnidadFallaAlIniciar(lanzarCancelacion: false),
            sesionActiva,
            new TraductorErrores(),
            TimeProvider.System,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        using (SesionActual.Establecer(escenario.CajeroId, "cajero", escenario.SesionCajeroId, ["CAJERO"]))
        {
            var falloInicio = await srvConFalloInicio.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "FalloInicio",
                    new SolicitudContabilizacion(TipoDepositoAhorro, Dinero.DeDolares(10m), "Fallo inicio")),
                ct: ct);
            Assert.True(falloInicio.EsFallo);
            Assert.Equal(CodigosError.PersistenciaMotor, falloInicio.Error.Codigo);

            var srvCancelado = new Contabilizar(
                new UnidadFallaAlIniciar(lanzarCancelacion: true),
                sesionActiva,
                new TraductorErrores(),
                TimeProvider.System,
                new AsientoContableRepositorio(),
                new TransaccionRepositorio());
            await Assert.ThrowsAsync<OperationCanceledException>(() => srvCancelado.Ejecutar(
                new ComandoContabilizacion(
                    Guid.CreateVersion7(),
                    "Cancelado",
                    new SolicitudContabilizacion(TipoDepositoAhorro, Dinero.DeDolares(10m), "Cancelado")),
                ct: ct));
        }
    }

    private sealed class UnidadFallaAlIniciar(bool lanzarCancelacion) : IUnidadDeTrabajo
    {
        public Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default) => Task.FromResult<ComandoProcesado?>(null);
        public Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacionEsperada, CancellationToken ct = default) =>
            Task.FromResult(Resultado<ComandoProcesado?>.Exito(null));
        public Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default) =>
            lanzarCancelacion
                ? Task.FromException<ITransaccionUnidadDeTrabajo>(new OperationCanceledException())
                : Task.FromException<ITransaccionUnidadDeTrabajo>(new Microsoft.Data.Sqlite.SqliteException("No se pudo abrir la base.", 14));
        public Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
            ITransaccionUnidadDeTrabajo transaccionRechazada,
            Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<T>>> registroSecuencial,
            CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed record EscenarioBase(
        Guid CajeroId,
        Guid SesionCajeroId,
        Guid TurnoId,
        Guid SocioId,
        Guid PeriodoId);
}
