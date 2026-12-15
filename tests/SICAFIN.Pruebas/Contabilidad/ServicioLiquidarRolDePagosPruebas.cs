using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Nomina;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.Contabilidad;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Historia", "SCRUM-127")]
public sealed class ServicioLiquidarRolDePagosPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 25);
    private static readonly DateTimeOffset InstantePrueba = new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid TipoPagoNominaId = Guid.Parse("da908d70-8fa5-51f7-9fdf-9f71096a3038");

    public ServicioLiquidarRolDePagosPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-1")]
    public void Dominio_Liquidar_CalculaNominaEcuatorianaExactaConCarenciaYNoAfiliado()
    {
        var periodo = new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, true);
        var elaborador = Guid.CreateVersion7();

        var p1 = Persona.Reconstruir(Guid.CreateVersion7(), "N", "C", "1710034065", "Ana", "Perez", null);
        var p2 = Persona.Reconstruir(Guid.CreateVersion7(), "N", "C", "1713175071", "Luis", "Vera", null);
        var p3 = Persona.Reconstruir(Guid.CreateVersion7(), "N", "C", "0912345674", "Rosa", "Diaz", null);

        var empAntiguo = Empleado.Registrar(Guid.CreateVersion7(), p1, "Contadora", Dinero.DeCentavos(100_000), afiliadoIess: true, new DateOnly(2025, 11, 1)).Valor;
        var empNuevo = Empleado.Registrar(Guid.CreateVersion7(), p2, "Cajero", Dinero.DeCentavos(60_000), afiliadoIess: true, new DateOnly(2026, 6, 1)).Valor;
        var empSinIess = Empleado.Registrar(Guid.CreateVersion7(), p3, "Pasante", Dinero.DeCentavos(50_000), afiliadoIess: false, new DateOnly(2024, 1, 1)).Valor;

        var conceptos = CrearConceptosDominio();
        var parametros = CrearParametrosDominio();

        var resultado = RolPagos.Liquidar(
            Guid.CreateVersion7(),
            periodo,
            elaborador,
            [empAntiguo, empNuevo, empSinIess],
            conceptos,
            parametros);

        Assert.True(resultado.EsExito);
        var rol = resultado.Valor;
        Assert.Equal("2026-11", rol.Periodo);
        Assert.Equal(EstadoRolPagos.Borrador, rol.Estado);

        var rAntiguo = rol.ResumenPorEmpleado().Single(e => e.EmpleadoId == empAntiguo.EmpleadoId);
        Assert.Equal(100_000L, rAntiguo.Ingresos.Centavos);
        Assert.Equal(9_450L, rAntiguo.Descuentos.Centavos);
        Assert.Equal(90_550L, rAntiguo.NetoAPagar.Centavos);
        Assert.Equal(12_150L, rAntiguo.AportePatronal.Centavos);
        // Decimo tercero (8333) + Decimo cuarto (47000/12=3917) + Fondo reserva (8333) + Vacaciones (4167) = 24750
        Assert.Equal(24_750L, rAntiguo.Provisiones.Centavos);

        var rNuevo = rol.ResumenPorEmpleado().Single(e => e.EmpleadoId == empNuevo.EmpleadoId);
        Assert.Equal(60_000L, rNuevo.Ingresos.Centavos);
        Assert.Equal(5_670L, rNuevo.Descuentos.Centavos);
        Assert.Equal(54_330L, rNuevo.NetoAPagar.Centavos);
        Assert.DoesNotContain(rol.Detalles, d => d.EmpleadoId == empNuevo.EmpleadoId && d.CodigoConcepto == "FONDO_RESERVA");

        var rSinIess = rol.ResumenPorEmpleado().Single(e => e.EmpleadoId == empSinIess.EmpleadoId);
        Assert.Equal(0L, rSinIess.Descuentos.Centavos);
        Assert.Equal(0L, rSinIess.AportePatronal.Centavos);
        Assert.DoesNotContain(rol.Detalles, d => d.EmpleadoId == empSinIess.EmpleadoId && d.CodigoConcepto is "APORTE_PERSONAL_IESS" or "APORTE_PATRONAL_IESS" or "FONDO_RESERVA");

        Assert.Equal(54_330L + 90_550L + 50_000L, rol.NetoAPagar().Centavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-1")]
    [Trait("Criterio", "SCRUM-127/CA-2")]
    public void Dominio_RolPagos_ValidaTopeDescuentoYMaquinaDeEstados()
    {
        var periodo = new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, true);
        var elaborador = Guid.CreateVersion7();
        var persona = Persona.Reconstruir(Guid.CreateVersion7(), "N", "C", "1710034065", "Ana", "Perez", null);
        var emp = Empleado.Registrar(Guid.CreateVersion7(), persona, "Contadora", Dinero.DeCentavos(100_000), true, new(2025, 1, 1)).Valor;

        var conceptoAnticipoId = Guid.CreateVersion7();
        IReadOnlyList<ConceptoNominaVigente> conceptos =
        [
            .. CrearConceptosDominio(),
            new(conceptoAnticipoId, "ANTICIPO", "Anticipo sueldo", "DESCUENTO", "MANUAL", null),
        ];

        var excedeTope = RolPagos.Liquidar(
            Guid.CreateVersion7(),
            periodo,
            elaborador,
            [emp],
            conceptos,
            CrearParametrosDominio(),
            [new AjusteManualConcepto(emp.EmpleadoId, conceptoAnticipoId, Dinero.DeCentavos(30_000))]);

        Assert.True(excedeTope.EsFallo);
        Assert.Equal("E-CON-ROL-TOPE-DESCUENTO", excedeTope.Error.Codigo);

        var ok = RolPagos.Liquidar(Guid.CreateVersion7(), periodo, elaborador, [emp], conceptos, CrearParametrosDominio()).Valor;

        var sinAsiento = ok.Pagar(Guid.CreateVersion7());
        Assert.True(sinAsiento.EsFallo);
        Assert.Equal(CodigosError.Con018, sinAsiento.Error.Codigo);

        var mismaPersona = ok.Aprobar(elaborador);
        Assert.True(mismaPersona.EsFallo);
        Assert.Equal(CodigosError.Con006, mismaPersona.Error.Codigo);

        var aprobador = Guid.CreateVersion7();
        Assert.True(ok.Aprobar(aprobador).EsExito);
        Assert.Equal(EstadoRolPagos.Aprobado, ok.Estado);

        var pagarSinAsiento = ok.Pagar(Guid.CreateVersion7());
        Assert.True(pagarSinAsiento.EsFallo);
        Assert.Equal(CodigosError.Tes005, pagarSinAsiento.Error.Codigo);

        Assert.True(ok.Contabilizar(Guid.CreateVersion7()).EsExito);
        Assert.True(ok.Pagar(Guid.CreateVersion7()).EsExito);
        Assert.Equal(EstadoRolPagos.Pagado, ok.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-1")]
    [Trait("Criterio", "SCRUM-127/CA-4")]
    [Trait("Criterio", "SCRUM-127/CA-5")]
    [Trait("Criterio", "SCRUM-127/CA-6")]
    public async Task FlujoPrincipal_LiquidarYAprobarConDobleFirma_PagaRolContabilizaYEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        var cmdLiquidar = Guid.CreateVersion7();
        RolDePagosDto borrador;
        using (SesionActual.Establecer(ctx.Elaborador.UsuarioId, "contador.elabora", ctx.Elaborador.SesionId, ["CONTADOR"]))
        {
            var res = await servicio.LiquidarRol(new LiquidarRolComando(cmdLiquidar, ctx.PeriodoId), ct);
            Assert.True(res.Exito);
            borrador = res.Datos!;

            // idempotencia en liquidación.
            var repetido = await servicio.LiquidarRol(new LiquidarRolComando(cmdLiquidar, ctx.PeriodoId), ct);
            Assert.True(repetido.Exito);
            Assert.Equal(borrador.RolPagosId, repetido.Datos!.RolPagosId);
            Assert.Equal(borrador.NetoAPagarCentavos, repetido.Datos.NetoAPagarCentavos);
        }

        Assert.Equal("BORRADOR", borrador.Estado);
        Assert.Equal(160_000L, borrador.TotalIngresosCentavos);
        Assert.Equal(15_120L, borrador.TotalDescuentosCentavos);
        Assert.Equal(144_880L, borrador.NetoAPagarCentavos);
        Assert.Equal(2, borrador.Empleados.Count);

        // Verificar vista v_con_rol_pagos_totales consistente.
        var netoVista = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT sum(neto_a_pagar) FROM v_con_rol_pagos_totales WHERE rol_pagos_id = @id;",
            new { id = borrador.RolPagosId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal(borrador.NetoAPagarCentavos, netoVista);

        // Un usuario distinto aprueba el rol con solicitud de doble firma R-03.
        var solicitudAprobacionId = await CrearSolicitudAprobadaAsync(
            conexion,
            ctx.Aprobador,
            ctx.Supervisor,
            borrador.RolPagosId,
            ct);

        var cmdAprobar = Guid.CreateVersion7();
        RolDePagosDto pagado;
        using (SesionActual.Establecer(ctx.Aprobador.UsuarioId, "contador.aprueba", ctx.Aprobador.SesionId, ["CONTADOR"]))
        {
            var resAprobar = await servicio.AprobarRol(
                new AprobarRolComando(cmdAprobar, borrador.RolPagosId, solicitudAprobacionId),
                ct);
            Assert.True(resAprobar.Exito);
            pagado = resAprobar.Datos!;

            // idempotencia en aprobación y pago.
            var repetidoAprobar = await servicio.AprobarRol(
                new AprobarRolComando(cmdAprobar, borrador.RolPagosId, solicitudAprobacionId),
                ct);
            Assert.True(repetidoAprobar.Exito);
            Assert.Equal(pagado.AsientoId, repetidoAprobar.Datos!.AsientoId);
            Assert.Equal(pagado.TransaccionId, repetidoAprobar.Datos.TransaccionId);
        }

        // Rol PAGADO con su asiento aprobado y transacción vinculada.
        Assert.Equal("PAGADO", pagado.Estado);
        Assert.Equal(ctx.Aprobador.UsuarioId, pagado.AprobadoPor);
        Assert.NotNull(pagado.AsientoId);
        Assert.NotNull(pagado.TransaccionId);
        Assert.False(string.IsNullOrWhiteSpace(pagado.NumeroAsiento));
        Assert.False(string.IsNullOrWhiteSpace(pagado.Comprobante));

        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_rol_pagos WHERE rol_pagos_id = @id AND estado = 'PAGADO' AND asiento_id = @asiento AND transaccion_id = @tx;",
            new
            {
                id = pagado.RolPagosId.ToString("D"),
                asiento = pagado.AsientoId!.Value.ToString("D"),
                tx = pagado.TransaccionId!.Value.ToString("D"),
            },
            cancellationToken: ct)));

        Assert.Equal("APROBADO", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_asiento_contable WHERE asiento_id = @id;",
            new { id = pagado.AsientoId!.Value.ToString("D") },
            cancellationToken: ct)));

        // v_tes_no_contabilizadas vacía.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_tes_no_contabilizadas;",
            cancellationToken: ct)));

        // bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-3")]
    [Trait("Criterio", "SCRUM-127/CA-4")]
    public async Task AprobarRol_SinDobleFirmaCuandoTipoLaExige_RechazaConTes013YNoGrabaNada()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        RolDePagosDto borrador;
        using (SesionActual.Establecer(ctx.Elaborador.UsuarioId, "contador.elabora", ctx.Elaborador.SesionId, ["CONTADOR"]))
        {
            var res = await servicio.LiquidarRol(new LiquidarRolComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(res.Exito);
            borrador = res.Datos!;
        }

        using (SesionActual.Establecer(ctx.Aprobador.UsuarioId, "contador.aprueba", ctx.Aprobador.SesionId, ["CONTADOR"]))
        {
            var fallo = await servicio.AprobarRol(
                new AprobarRolComando(Guid.CreateVersion7(), borrador.RolPagosId, SolicitudAprobacionId: null),
                ct);
            Assert.True(fallo.EsFallo);
            Assert.Equal(CodigosError.Tes013, fallo.Error!.Codigo);
            Assert.False(fallo.Error.EsTecnico);
        }

        // rollback atómico completo (rol sigue BORRADOR, sin asiento ni transacción).
        Assert.Equal("BORRADOR", await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_rol_pagos WHERE rol_pagos_id = @id;",
            new { id = borrador.RolPagosId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM tes_transaccion;",
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_asiento_contable;",
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_tes_no_contabilizadas;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-2")]
    public async Task LiquidarYAprobarRol_RechazosYDisparadores_RetornanErrorFuncionalSinSql()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        RolDePagosDto borrador;
        using (SesionActual.Establecer(ctx.Elaborador.UsuarioId, "contador.elabora", ctx.Elaborador.SesionId, ["CONTADOR"]))
        {
            var res = await servicio.LiquidarRol(new LiquidarRolComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(res.Exito);
            borrador = res.Datos!;

            // El mismo usuario que elaboró no puede aprobar.
            var mismoUsuario = await servicio.AprobarRol(new AprobarRolComando(Guid.CreateVersion7(), borrador.RolPagosId), ct);
            Assert.True(mismoUsuario.EsFallo);
            Assert.Equal(CodigosError.Con006, mismoUsuario.Error!.Codigo);
        }

        var solicitudId = await CrearSolicitudAprobadaAsync(conexion, ctx.Aprobador, ctx.Supervisor, borrador.RolPagosId, ct);
        using (SesionActual.Establecer(ctx.Aprobador.UsuarioId, "contador.aprueba", ctx.Aprobador.SesionId, ["CONTADOR"]))
        {
            // Tipo PAGO_NOMINA con permitida_norma = 0 -> E-TES-010 funcional sin SQL.
            var tipoNoPermitido = await servicio.AprobarRol(
                new AprobarRolComando(Guid.CreateVersion7(), borrador.RolPagosId, solicitudId, TipoPagoNominaId),
                ct);
            Assert.True(tipoNoPermitido.EsFallo);
            Assert.Equal(CodigosError.Tes010, tipoNoPermitido.Error!.Codigo);
            Assert.DoesNotContain("SQLite", tipoNoPermitido.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

            // Aprobación válida para probar luego triggers de estado congelado.
            var ok = await servicio.AprobarRol(
                new AprobarRolComando(Guid.CreateVersion7(), borrador.RolPagosId, solicitudId),
                ct);
            Assert.True(ok.Exito);
        }

        // Verificación directa contra SQLite + TraductorErrores de los disparadores de la especificación.
        var traductor = new TraductorErrores();
        var rolIdTxt = borrador.RolPagosId.ToString("D");

        // trg_con_rol_pagos__estado (PAGADO -> BORRADOR => E-CON-018)
        var exRolEstado = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE con_rol_pagos SET estado = 'BORRADOR' WHERE rol_pagos_id = @id;",
            new { id = rolIdTxt },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con018, traductor.Traducir(exRolEstado).Codigo);

        // trg_con_rol_pagos__aprobado_congelado (E-CON-019)
        var exRolAprobador = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE con_rol_pagos SET aprobado_por = @otro WHERE rol_pagos_id = @id;",
            new { id = rolIdTxt, otro = ctx.Supervisor.UsuarioId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con019, traductor.Traducir(exRolAprobador).Codigo);

        // trg_con_rol_pagos_detalle__borrador (E-CON-020)
        var conceptoExtraId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT concepto_nomina_id FROM con_concepto_nomina WHERE codigo = 'DECIMO_CUARTO' LIMIT 1;",
            cancellationToken: ct));
        var exDetalle = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            "INSERT INTO con_rol_pagos_detalle (rol_pagos_id, empleado_id, concepto_nomina_id, base, valor) VALUES (@id, @emp, @conc, 100, 100);",
            new { id = rolIdTxt, emp = ctx.EmpleadoAntiguoId.ToString("D"), conc = conceptoExtraId },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con020, traductor.Traducir(exDetalle).Codigo);

        // trg_tes_transaccion__tipo_permitido (E-TES-010) y trg_tes_transaccion__contabilizacion_atomica (E-TES-005)
        var asientoPagadoId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT asiento_id FROM con_rol_pagos WHERE rol_pagos_id = @id;",
            new { id = rolIdTxt },
            cancellationToken: ct));
        var exTipo = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
            ) VALUES (
                @txId, 'CMP-TEST-010', NULL, @tipoId, NULL, NULL,
                NULL, '2026-11-25', '2026-11-25T15:00:00.000Z', 100, 'V',
                NULL, NULL, @reg, NULL, @asiento, sha256(@txId)
            );
            """,
            new
            {
                txId = Guid.CreateVersion7().ToString("D"),
                tipoId = TipoPagoNominaId.ToString("D"),
                reg = ctx.Aprobador.UsuarioId.ToString("D"),
                asiento = asientoPagadoId,
            },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Tes010, traductor.Traducir(exTipo).Codigo);

        // Asiento en borrador -> trg_tes_transaccion__contabilizacion_atomica (E-TES-005) & trg_con_asiento_contable__*
        var asientoBorrId = Guid.CreateVersion7().ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, hash_registro
            ) VALUES (
                @id, 'ASI-TEST-BORR', @per, '2026-11-25', 'DIARIO', 'AUTOMATICO', 'Borrador prueba',
                0, 0, 'BORRADOR', @sis, sha256(@id)
            );
            """,
            new { id = asientoBorrId, per = ctx.PeriodoId.ToString("D"), sis = SesionActual.UsuarioSistemaId.ToString("D") },
            cancellationToken: ct));

        var exAtomica = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
            ) VALUES (
                @txId, 'CMP-TEST-005', NULL, @tipoId, NULL, NULL,
                NULL, '2026-11-25', '2026-11-25T15:00:00.000Z', 100, 'V',
                NULL, NULL, @reg, NULL, @asiento, sha256(@txId)
            );
            """,
            new
            {
                txId = Guid.CreateVersion7().ToString("D"),
                tipoId = ServicioLiquidarRolDePagos.TipoOrdenPagoPorDefectoId.ToString("D"),
                reg = ctx.Aprobador.UsuarioId.ToString("D"),
                asiento = asientoBorrId,
            },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Tes005, traductor.Traducir(exAtomica).Codigo);

        // trg_con_asiento_contable__partida_doble (E-CON-005)
        var exPartida = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sis WHERE asiento_id = @id;",
            new { id = asientoBorrId, sis = SesionActual.UsuarioSistemaId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con005, traductor.Traducir(exPartida).Codigo);

        // trg_con_asiento_contable__estado (APROBADO -> BORRADOR => E-CON-002)
        var exAsientoEstado = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE con_asiento_contable SET estado = 'BORRADOR' WHERE asiento_id = @id;",
            new { id = asientoPagadoId },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con002, traductor.Traducir(exAsientoEstado).Codigo);

        // trg_con_asiento_contable__fecha_en_periodo (E-CON-017)
        var exFechaPeriodo = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, hash_registro
            ) VALUES (
                @id, 'ASI-TEST-017', @per, '2026-10-15', 'DIARIO', 'AUTOMATICO', 'Fuera periodo',
                0, 0, 'BORRADOR', @sis, sha256(@id)
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), per = ctx.PeriodoId.ToString("D"), sis = SesionActual.UsuarioSistemaId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con017, traductor.Traducir(exFechaPeriodo).Codigo);

        // trg_con_asiento_contable__periodo_abierto (E-CON-008)
        var periodoCerradoId = Guid.CreateVersion7().ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre) VALUES (@id, @ej, 10, 'CERRADO', @usr, '2026-10-31T23:59:59.000Z');",
            new { id = periodoCerradoId, ej = ctx.EjercicioId.ToString("D"), usr = SesionActual.UsuarioSistemaId.ToString("D") },
            cancellationToken: ct));
        var exPeriodoCerrado = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, hash_registro
            ) VALUES (
                @id, 'ASI-TEST-008', @per, '2026-10-15', 'DIARIO', 'AUTOMATICO', 'Periodo cerrado',
                0, 0, 'BORRADOR', @sis, sha256(@id)
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), per = periodoCerradoId, sis = SesionActual.UsuarioSistemaId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(CodigosError.Con008, traductor.Traducir(exPeriodoCerrado).Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-1")]
    public async Task LiquidarRol_ParametroNormativoFaltante_RetornaErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct, insertarParametrosNomina: false);
        var servicio = CrearServicio();

        using (SesionActual.Establecer(ctx.Elaborador.UsuarioId, "contador.elabora", ctx.Elaborador.SesionId, ["CONTADOR"]))
        {
            var fallo = await servicio.LiquidarRol(new LiquidarRolComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(fallo.EsFallo);
            Assert.Equal("E-REG-PARAMETRO-FALTANTE", fallo.Error!.Codigo);
            Assert.False(fallo.Error.EsTecnico);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-127/CA-1")]
    public void ModuloContabilidadYCierre_ResuelveServicioYGrpc()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, configuracion);
        servicios.AddSingleton(_ => CrearFabricaOperativaConSesionActual());
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, configuracion);
        new ModuloContabilidadYCierre().RegistrarServicios(servicios, configuracion);
        servicios.AddScoped<ContabilidadYCierreGrpc>();

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IRolPagosRepositorio>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ServicioLiquidarRolDePagos>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ContabilidadYCierreGrpc>());
    }

    private ServicioLiquidarRolDePagos CrearServicio()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojFijo(InstantePrueba);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var contabilizar = new Contabilizar(
            uow,
            new SesionActual(),
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        return new ServicioLiquidarRolDePagos(
            new EjecutorComandoIdempotente(uow, traductor),
            new RolPagosRepositorio(),
            new ParametrosVigentes(consultas),
            contabilizar,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            new SICAFIN.Aplicacion.ControlAcceso.EvaluadorCapacidadInstitucional(
                new SICAFIN.Infraestructura.Datos.Repositorios.Regulacion.CapacidadInstitucionalRepositorio(
                    consultas)));
    }

    private static async Task<EscenarioPrueba> PrepararEscenarioAsync(
        SqliteConnection conexion,
        CancellationToken ct,
        bool insertarParametrosNomina = true)
    {
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            UPDATE cfg_capacidad_institucion
            SET estado = 'ACTIVA', modalidad = 'INTERNA'
            WHERE capacidad_id = (SELECT capacidad_id FROM cfg_capacidad WHERE codigo = 'NOMINA');
            """,
            cancellationToken: ct));

        var rolContadorId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR' LIMIT 1;",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
            new { rolId = rolContadorId, permiso = ServicioLiquidarRolDePagos.PermisoLiquidarRolDePagos },
            cancellationToken: ct));

        var elaborador = await CrearActorAsync(conexion, rolContadorId, "1710034065", "contador.elabora", ct);
        var aprobador = await CrearActorAsync(conexion, rolContadorId, "1713175071", "contador.aprueba", ct);
        var supervisor = await CrearActorAsync(conexion, rolContadorId, "0912345674", "supervisor.rol", ct);

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO reg_fecha_operativa (fecha_negocio, estado, abierta_por)
            VALUES (@fecha, 'ABIERTA', @abiertaPor);
            """,
            new
            {
                fecha = FechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                abiertaPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            cancellationToken: ct));

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');
            """,
            new { ejercicioId = ejercicioId.ToString("D"), periodoId = periodoId.ToString("D") },
            cancellationToken: ct));

        if (insertarParametrosNomina)
        {
            var articuloId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
                """
                SELECT a.articulo_id
                FROM reg_articulo_norma a
                JOIN reg_norma n ON n.norma_id = a.norma_id
                WHERE n.vigente_desde <= '2026-11-01'
                LIMIT 1;
                """,
                cancellationToken: ct));

            var parametrosSeed = new (string Codigo, long Valor, string Unidad)[]
            {
                ("IESS_APORTE_PERSONAL_PCT", 945, "PORCENTAJE_CENTESIMAS"),
                ("IESS_APORTE_PATRONAL_PCT", 1215, "PORCENTAJE_CENTESIMAS"),
                ("SALARIO_BASICO_UNIFICADO", 47_000, "USD_CENTAVOS"),
                ("DECIMO_TERCERO_PCT", 83_333, "MILLONESIMAS"),
                ("FONDO_RESERVA_PCT", 83_333, "MILLONESIMAS"),
                ("MESES_CARENCIA_FONDO_RESERVA", 12, "MESES"),
                ("PROVISION_VACACIONES_PCT", 41_667, "MILLONESIMAS"),
            };

            foreach (var (codigo, valor, unidad) in parametrosSeed)
            {
                await conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO reg_parametro_normativo (
                        parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en
                    ) VALUES (
                        @id, @articuloId, @codigo, @valor, @unidad, '2026-11-01', '2026-11-01T00:00:00.000Z'
                    );
                    """,
                    new { id = Guid.CreateVersion7().ToString("D"), articuloId, codigo, valor, unidad },
                    cancellationToken: ct));
            }
        }

        // Conceptos de nómina vigentes (cuentas de movimiento reales de caja-inicial.db).
        const string cuentaDebeId = "c227169a-2b7a-5b9b-aa9a-8ea002c27121";
        const string cuentaHaberId = "78dc2aeb-e9f4-5b62-bbbc-ae209eea5c64";
        var conceptosSeed = new (string Codigo, string Nombre, string Tipo, string Calculo, long? Porcentaje)[]
        {
            ("SUELDO", "Sueldo unificado", "INGRESO", "FIJO", null),
            ("APORTE_PERSONAL_IESS", "Aporte personal IESS", "DESCUENTO", "PORCENTAJE", 94_500),
            ("APORTE_PATRONAL_IESS", "Aporte patronal IESS", "APORTE_PATRONAL", "PORCENTAJE", 121_500),
            ("DECIMO_TERCERO", "Décimo tercer sueldo", "PROVISION", "PORCENTAJE", 83_333),
            ("DECIMO_CUARTO", "Décimo cuarto sueldo", "PROVISION", "FIJO", null),
            ("FONDO_RESERVA", "Fondos de reserva", "PROVISION", "PORCENTAJE", 83_333),
            ("PROVISION_VACACIONES", "Provisión vacaciones", "PROVISION", "PORCENTAJE", 41_667),
        };

        foreach (var (codigo, nombre, tipo, calculo, porcentaje) in conceptosSeed)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO con_concepto_nomina (
                    concepto_nomina_id, codigo, nombre, tipo, calculo, porcentaje,
                    cuenta_debe_id, cuenta_haber_id, articulo_id, vigente_desde, registrado_en
                ) VALUES (
                    @id, @codigo, @nombre, @tipo, @calculo, @porcentaje,
                    @debe, @haber, NULL, '2025-01-01', '2026-11-01T00:00:00.000Z'
                );
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    codigo,
                    nombre,
                    tipo,
                    calculo,
                    porcentaje,
                    debe = cuentaDebeId,
                    haber = cuentaHaberId,
                },
                cancellationToken: ct));
        }

        var empAntiguoId = await InsertarEmpleadoAsync(conexion, "1718493021", "Maria", "Gomez", 100_000, true, "2025-11-01", ct);
        await InsertarEmpleadoAsync(conexion, "1722940132", "Carlos", "Mora", 60_000, true, "2026-06-01", ct);

        return new EscenarioPrueba(elaborador, aprobador, supervisor, ejercicioId, periodoId, empAntiguoId);
    }

    private static async Task<ActorPrueba> CrearActorAsync(
        SqliteConnection conexion,
        string rolId,
        string identificacion,
        string nombreUsuario,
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
                @personaId, 'N', 'C', @identificacion, @nombreUsuario, 'Prueba', NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-01T08:00:00.000Z'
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
                @sesionId, @usuarioId, '2026-11-25T08:00:00.000Z', NULL, '127.0.0.1', 'ESTACION-CON', 'EXITO', @huella
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                nombreUsuario,
                usuarioId = usuarioId.ToString("D"),
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
            },
            cancellationToken: ct));

        return new ActorPrueba(usuarioId, sesionId);
    }

    private static async Task<Guid> InsertarEmpleadoAsync(
        SqliteConnection conexion,
        string identificacion,
        string nombres,
        string apellidos,
        long sueldoCentavos,
        bool afiliadoIess,
        string fechaIngreso,
        CancellationToken ct)
    {
        var personaId = Guid.CreateVersion7();
        var empleadoId = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombres, @apellidos, NULL,
                '1991-03-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', @sueldo, 0, '2026-11-01T08:00:00.000Z'
            );
            INSERT INTO per_empleado (
                empleado_id, persona_id, cargo, sueldo_mensual, afiliado_iess, fecha_ingreso, fecha_salida
            ) VALUES (
                @empleadoId, @personaId, 'Operativo', @sueldo, @afiliado, @fechaIngreso, NULL
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                nombres,
                apellidos,
                empleadoId = empleadoId.ToString("D"),
                sueldo = sueldoCentavos,
                afiliado = afiliadoIess ? 1L : 0L,
                fechaIngreso,
            },
            cancellationToken: ct));

        return empleadoId;
    }

    private async Task<Guid> CrearSolicitudAprobadaAsync(
        SqliteConnection conexion,
        ActorPrueba solicitante,
        ActorPrueba supervisor,
        Guid rolPagosId,
        CancellationToken ct)
    {
        var solicitudId = Guid.CreateVersion7();
        var sesionAnterior = SesionDePrueba;
        try
        {
            SesionDePrueba = solicitante.SesionId;
            using var cnSolicitante = AbrirConexion();
            await cnSolicitante.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO aud_solicitud_aprobacion (
                    solicitud_aprobacion_id, operacion, tabla, registro_id,
                    solicitante_id, aprobador_id, estado, fecha_solicitud, fecha_resolucion
                ) VALUES (
                    @id, 'D8.AprobarRolDePagos', 'con_rol_pagos', @regId,
                    @solicitante, NULL, 'PENDIENTE', '2026-11-25T14:00:00.000Z', NULL
                );
                """,
                new
                {
                    id = solicitudId.ToString("D"),
                    regId = rolPagosId.ToString("D"),
                    solicitante = solicitante.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));

            SesionDePrueba = supervisor.SesionId;
            using var cnSupervisor = AbrirConexion();
            await cnSupervisor.ExecuteAsync(new CommandDefinition(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA',
                    aprobador_id = @aprobador,
                    fecha_resolucion = '2026-11-25T14:30:00.000Z'
                WHERE solicitud_aprobacion_id = @id;
                """,
                new
                {
                    id = solicitudId.ToString("D"),
                    aprobador = supervisor.UsuarioId.ToString("D"),
                },
                cancellationToken: ct));
        }
        finally
        {
            SesionDePrueba = sesionAnterior;
        }

        return solicitudId;
    }

    private static IReadOnlyList<ConceptoNominaVigente> CrearConceptosDominio() =>
    [
        new(Guid.CreateVersion7(), "SUELDO", "Sueldo", "INGRESO", "FIJO", null),
        new(Guid.CreateVersion7(), "APORTE_PERSONAL_IESS", "Aporte personal IESS", "DESCUENTO", "PORCENTAJE", 94_500),
        new(Guid.CreateVersion7(), "APORTE_PATRONAL_IESS", "Aporte patronal IESS", "APORTE_PATRONAL", "PORCENTAJE", 121_500),
        new(Guid.CreateVersion7(), "DECIMO_TERCERO", "Décimo tercero", "PROVISION", "PORCENTAJE", 83_333),
        new(Guid.CreateVersion7(), "DECIMO_CUARTO", "Décimo cuarto", "PROVISION", "FIJO", null),
        new(Guid.CreateVersion7(), "FONDO_RESERVA", "Fondos de reserva", "PROVISION", "PORCENTAJE", 83_333),
        new(Guid.CreateVersion7(), "PROVISION_VACACIONES", "Vacaciones", "PROVISION", "PORCENTAJE", 41_667),
    ];

    private static ParametrosNominaVigentes CrearParametrosDominio() =>
        new(
            Tasa.DePorcentaje(9.45m),
            Tasa.DePorcentaje(12.15m),
            Dinero.DeCentavos(47_000),
            Tasa.DeMillonesimas(83_333),
            Tasa.DeMillonesimas(83_333),
            12,
            Tasa.DeMillonesimas(41_667),
            Tasa.DePorcentaje(25m));

    private sealed class RelojFijo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(
        ActorPrueba Elaborador,
        ActorPrueba Aprobador,
        ActorPrueba Supervisor,
        Guid EjercicioId,
        Guid PeriodoId,
        Guid EmpleadoAntiguoId);
}
