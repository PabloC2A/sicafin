using System.Reflection;
using System.Security.Cryptography;
using Dapper;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Socios;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-77")]
public sealed class ServicioLiquidarHaberesPruebas : BaseDePrueba
{
    private const string RolSecretarioId = "9ebd01bb-dc09-51e1-a43c-21ce36f442ea";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolSupervisorId = "6a31bf94-9685-5d93-bf99-96592be6a4ce";
    private const string TipoCapitalizacionSeedId = "3a1d7d2a-3dda-5e6b-8272-dfc0c5c10c32";
    private const string TipoRetAhoId = "b2b741e1-404d-5647-8ca0-f06f78a8189f";
    private const string CuentaDebeSemillaId = "27b70578-b359-529a-ba71-b7841e92c041";
    private const string CuentaHaberSemillaId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string Fecha = "2026-11-26";
    private const string FechaSemillaAnterior = "2026-10-15";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private const string HashClavePrueba = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SemillaIncluyeCompensacionSinEfectivoSinImponerCuentas()
    {
        using var cn = AbrirConexion();
        var tipos = cn.Query<string>(
            """
            SELECT tipo_id FROM tes_tipo_transaccion
            WHERE codigo = @codigo AND modulo = 'AHO' AND naturaleza = 'E'
              AND afecta_efectivo = 0 AND permitida_norma = 1
              AND requiere_doble_firma = 1 AND monto_doble_firma = 0;
            """, new { codigo = TipoTransaccion.CompensacionCargos });
        var tipo = Assert.Single(tipos);
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM con_matriz_contable WHERE tipo_id = @tipo;", new { tipo }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-77/CA-1")]
    [Trait("Criterio", "SCRUM-77/CA-5")]
    [Trait("Criterio", "SCRUM-77/CA-9")]
    [Trait("Criterio", "SCRUM-77/CA-10")]
    [Trait("Criterio", "SCRUM-77/CA-11")]
    public async Task LiquidarYPagarEnEfectivo_FlujoPrincipalConInteresDevengadoEIdempotencia_CapitalizaPagaYCancelaCuenta()
    {
        var esc = Preparar(
            saldoInicialCentavos: 120_000L,
            interesDevengadoCentavos: 5_000L,
            cargoPendienteCentavos: 10_000L,
            conTurnoAbierto: true,
            requiereDobleFirma: false);
        var exportador = new ExportadorStub();
        var servicio = CrearServicio(exportador);
        var ct = TestContext.Current.CancellationToken;

        LiquidacionHaberesDto liq;
        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var cmdLiq = new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId, PlazoDiasEstatuto: 30);
            var resLiq = await servicio.LiquidarParaServicio(cmdLiq, ct);
            Assert.True(resLiq.Exito, resLiq.EsFallo ? resLiq.Error.Mensaje : string.Empty);

            liq = resLiq.Datos!;
            Assert.Equal(120_000L, liq.SaldoAhorroCentavos);
            Assert.Equal(5_000L, liq.InteresCapitalizadoCentavos);
            Assert.Equal(125_000L, liq.HaberesBrutosCentavos);
            Assert.Equal(10_000L, liq.DeudasCompensadasCentavos);
            Assert.Equal(115_000L, liq.ValorNetoCentavos);
            Assert.Equal("PENDIENTE", liq.Estado);
            Assert.NotNull(liq.TransaccionCapitalizacionId);
            Assert.NotNull(liq.AsientoCapitalizacionId);

            // idempotencia de cálculo y rechazo ante carga distinta.
            var reenvioLiq = await servicio.LiquidarParaServicio(cmdLiq, ct);
            Assert.True(reenvioLiq.Exito, reenvioLiq.EsFallo ? reenvioLiq.Error.Mensaje : string.Empty);
            Assert.Equal(liq.LiquidacionId, reenvioLiq.Datos!.LiquidacionId);

            var conflictoLiq = await servicio.LiquidarParaServicio(cmdLiq with { PlazoDiasEstatuto = 15 }, ct);
            Assert.True(conflictoLiq.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoLiq.Error.Codigo);
        }

        using (Establecer(esc.Cajero, "CAJERO"))
        {
            var cmdPago = new PagarLiquidacionHaberesComando(
                Guid.CreateVersion7(),
                liq.LiquidacionId,
                MedioPago: "EFECTIVO",
                TurnoId: esc.TurnoId,
                DocumentoSoporte: "LIQ-0001");

            var resPago = await servicio.PagarLiquidacionParaServicio(cmdPago, ct);
            Assert.True(resPago.Exito, resPago.EsFallo ? resPago.Error.Mensaje : string.Empty);

            var pago = resPago.Datos!;
            Assert.False(pago.PendienteDobleFirma);
            Assert.Equal("CANCELADA", pago.EstadoCuenta);
            Assert.Equal(115_000L, pago.ValorNetoPagadoCentavos);
            Assert.NotNull(pago.TransaccionId);
            Assert.NotNull(pago.AsientoId);
            Assert.NotNull(pago.ComprobantePdf);
            Assert.Equal(1, exportador.Invocaciones);

            // idempotencia de pago.
            var reenvioPago = await servicio.PagarLiquidacionParaServicio(cmdPago, ct);
            Assert.True(reenvioPago.Exito, reenvioPago.EsFallo ? reenvioPago.Error.Mensaje : string.Empty);
            Assert.Equal(pago.TransaccionId, reenvioPago.Datos!.TransaccionId);
        }

        using var cn = AbrirConexion();
        Assert.Equal("CANCELADA", cn.ExecuteScalar<string>(
            "SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT interes_acumulado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_capitalizacion_ahorro WHERE cuenta_ahorro_id = @id AND interes_total = 5000;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aho_interes_ahorro_diario WHERE cuenta_ahorro_id = @id AND capitalizacion_id IS NULL;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal("PAGADO", cn.ExecuteScalar<string>(
            "SELECT estado FROM per_cargo_socio WHERE socio_id = @id LIMIT 1;",
            new { id = esc.SocioId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-77/CA-2")]
    [Trait("Criterio", "SCRUM-77/CA-11")]
    public async Task LiquidarYPagar_DeudasSuperanHaberes_NetoEsCeroYDeudaRestanteSigueEnCobranza()
    {
        var esc = Preparar(
            saldoInicialCentavos: 30_000L,
            interesDevengadoCentavos: 0L,
            cargoPendienteCentavos: 50_000L,
            conTurnoAbierto: false,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        // Verificación de dominio puro sin base.
        var desgloseDom = LiquidacionHaberes.CalcularDesglose(
            Dinero.DeCentavos(30_000L),
            Dinero.Cero,
            Dinero.Cero,
            Dinero.DeCentavos(50_000L),
            Dinero.Cero);
        Assert.True(desgloseDom.EsExito);
        Assert.Equal(0L, desgloseDom.Valor.ValorNeto.Centavos);
        Assert.Equal(30_000L, desgloseDom.Valor.DeudasCompensadas.Centavos);
        Assert.Equal(20_000L, desgloseDom.Valor.SaldoDeudaEnCobranza.Centavos);

        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var resLiq = await servicio.Liquidar(new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId), ct);
            Assert.True(resLiq.EsExito);
            Assert.Equal(0L, resLiq.Valor.ValorNetoCentavos);
            Assert.Equal(30_000L, resLiq.Valor.DeudasCompensadasCentavos);
            Assert.Equal(20_000L, resLiq.Valor.SaldoDeudaEnCobranzaCentavos);

            var resPago = await servicio.PagarLiquidacion(
                new PagarLiquidacionHaberesComando(Guid.CreateVersion7(), resLiq.Valor.LiquidacionId, MedioPago: "EFECTIVO"),
                ct);
            Assert.True(resPago.EsExito, resPago.EsFallo ? resPago.Error.Mensaje : null);
            Assert.Equal(0L, resPago.Valor.ValorNetoPagadoCentavos);
            Assert.Null(resPago.Valor.TransaccionId);
            Assert.Equal("CANCELADA", resPago.Valor.EstadoCuenta);
        }

        using var cn = AbrirConexion();
        var cargo = cn.QuerySingle<(long Pagado, string Estado)>(
            "SELECT pagado, estado FROM per_cargo_socio WHERE socio_id = @id LIMIT 1;",
            new { id = esc.SocioId.ToString("D") });
        Assert.Equal((30_000L, "PENDIENTE"), cargo);
        var movimiento = cn.QuerySingle<(long Debito, long ValorTransaccion, long SaldoFinal, string Estado)>(
            """
            SELECT m.valor, t.valor, m.saldo_resultante, a.estado
            FROM aho_movimiento_ahorro m
            JOIN tes_transaccion t ON t.transaccion_id = m.transaccion_id
            JOIN tes_tipo_transaccion tipo ON tipo.tipo_id = t.tipo_id
            JOIN con_asiento_contable a ON a.asiento_id = t.asiento_id
            WHERE m.cuenta_ahorro_id = @id AND m.naturaleza = 'D'
              AND tipo.codigo = 'COMPENSACION_CARGOS' AND t.turno_id IS NULL;
            """, new { id = esc.CuentaId.ToString("D") });
        Assert.Equal((30_000L, 30_000L, 0L, "APROBADO"), movimiento);
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT SUM(saldo_contable) FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Theory]
    [InlineData("DIAS", 90, null, true)]
    [InlineData("DIAS", 90, 90, true)]
    [InlineData("DIAS", 90, 120, false)]
    [InlineData("DIAS", 0, null, false)]
    [InlineData("DIAS_TERMINO", 90, null, false)]
    public async Task PlazoConfiguradoRigeDesdeLaSalidaSinSustitucionesSilenciosas(
        string unidad, int valor, int? solicitado, bool valido)
    {
        var esc = Preparar(30_000, 0, 0, false, false);
        using var cn = AbrirConexion();
        var agregado = cn.Execute(
            """
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde)
            SELECT @id, articulo_id, @codigo, @valor, @unidad, '2026-01-01'
            FROM reg_parametro_normativo WHERE codigo = 'EFECTIVO_MAXIMO' LIMIT 1;
            """, new
            {
                id = Guid.CreateVersion7().ToString("D"),
                codigo = ServicioLiquidarHaberes.CodigoPlazoLiquidacion,
                valor,
                unidad,
            });
        Assert.Equal(1, agregado);
        cn.Execute(
            """
            UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo = @codigo;
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde)
            SELECT @id, articulo_id, codigo, 45, 'DIAS', '2026-11-26'
            FROM reg_parametro_normativo WHERE codigo = @codigo;
            """, new { id = Guid.CreateVersion7().ToString("D"), codigo = ServicioLiquidarHaberes.CodigoPlazoLiquidacion });

        using var sesion = Establecer(esc.Secretario, "SECRETARIO");
        var resultado = await CrearServicio().Liquidar(
            new(Guid.CreateVersion7(), esc.SocioId, solicitado), TestContext.Current.CancellationToken);
        var fecha = cn.ExecuteScalar<string>("SELECT fecha_limite FROM per_liquidacion_haberes WHERE socio_id = @socio;",
            new { socio = esc.SocioId.ToString("D") });
        if (valido)
        {
            Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : null);
            Assert.Equal(new DateOnly(2026, 11, 25), resultado.Valor.FechaPerdidaCalidad);
            Assert.Equal(new DateOnly(2027, 2, 23), resultado.Valor.FechaLimite);
            Assert.Equal("2027-02-23", fecha);
        }
        else
        {
            Assert.True(resultado.EsFallo);
            Assert.Equal("E-PER-LIQ-PLAZO-INVALIDO", resultado.Error.Codigo);
            Assert.Null(fecha);
        }
    }

    [Theory]
    [InlineData("GARANTE")]
    [InlineData("ENCAJE_CREDITO")]
    public async Task RetencionVigenteNoCongelaUnaLiquidacionImpagableYPermiteReintentoTrasLiberacion(string tipo)
    {
        var esc = Preparar(30_000, 500, 12_000, false, false);
        using var cn = AbrirConexion();
        var ids = new { id = Guid.CreateVersion7().ToString("D"), tipo, cuenta = esc.CuentaId.ToString("D"), socio = esc.SocioId.ToString("D") };
        cn.Execute(
            """
            INSERT INTO aho_bloqueo_ahorro (bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, estado)
            VALUES (@id, @cuenta, @tipo, 1000, '2026-11-20', 'VIGENTE');
            """, ids);

        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var sesion = Establecer(esc.Secretario, "SECRETARIO");
        var comando = new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId);
        var bloqueada = await servicio.Liquidar(comando, ct);
        Assert.True(bloqueada.EsFallo);
        Assert.Equal("E-PER-LIQ-RETENCION-VIGENTE", bloqueada.Error.Codigo);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_liquidacion_haberes WHERE socio_id = @socio;", ids));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_capitalizacion_ahorro;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT pagado FROM per_cargo_socio WHERE socio_id = @socio;", ids));
        Assert.Equal(30_000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cuenta;", ids));

        Assert.Equal(1, cn.Execute(
            "UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-26' WHERE bloqueo_id = @id;", ids));
        var reintento = await servicio.Liquidar(comando, ct);
        Assert.True(reintento.EsExito, reintento.EsFallo ? reintento.Error.Mensaje : null);
        Assert.Equal(18_500L, reintento.Valor.ValorNetoCentavos);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    public async Task FirmaDeCompensacionVinculaElDesgloseYSeConsumeUnaSolaVezSinTurno()
    {
        var esc = Preparar(30_000, 500, 12_000, false, false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        cn.Execute("UPDATE tes_tipo_transaccion SET requiere_doble_firma = 1 WHERE codigo = 'COMPENSACION_CARGOS';");
        var comando = new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId) { AdmiteFirmaCompensacion = true };
        Guid solicitud;
        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var pendiente = await servicio.Liquidar(comando, ct);
            Assert.True(pendiente.EsExito, pendiente.EsFallo ? pendiente.Error.Mensaje : null);
            Assert.Equal("PENDIENTE_FIRMA", pendiente.Valor.Estado);
            Assert.Equal(Guid.Empty, pendiente.Valor.LiquidacionId);
            Assert.Null(pendiente.Valor.TransaccionCapitalizacionId);
            solicitud = Assert.IsType<Guid>(pendiente.Valor.SolicitudCompensacionPendienteId);
            var grpc = new SociosGrpc(null!, null!, servicioLiquidarHaberes: servicio);
            var solicitudGrpc = CrearMensajeGrpc(
                "SICAFIN.Contratos.Socios.LiquidarHaberesSolicitud",
                ("ComandoId", CrearComandoIdGrpc(comando.ComandoId)),
                ("SocioId", esc.SocioId.ToString("D")),
                ("AdmiteFirmaCompensacion", true));
            var respuesta = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.LiquidarHaberes), solicitudGrpc, new ContextoGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respuesta, "Exito")!);
            var resumen = ObtenerPropiedad(respuesta, "Liquidacion")!;
            Assert.Equal(solicitud.ToString("D"), ObtenerPropiedad(resumen, "SolicitudCompensacionPendienteId"));
            Assert.Equal(string.Empty, ObtenerPropiedad(resumen, "LiquidacionId"));
            var sinResolver = await servicio.Liquidar(comando with
            {
                ComandoId = Guid.CreateVersion7(),
                SolicitudCompensacionId = solicitud,
            }, ct);
            Assert.Equal("E-TES-013", sinResolver.Error.Codigo);
        }

        var ids = new { socio = esc.SocioId.ToString("D"), sol = solicitud.ToString("D"), sup = esc.Supervisor.Id.ToString("D") };
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_liquidacion_haberes WHERE socio_id = @socio;", ids));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_capitalizacion_ahorro;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT pagado FROM per_cargo_socio WHERE socio_id = @socio;", ids));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_intencion_financiera WHERE monto_centavos = 12000 AND turno_id IS NULL;"));

        cn.Execute("INSERT OR IGNORE INTO aud_rol_permiso(rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new { rol = RolSupervisorId, permiso = ServicioAprobarOperacionConDobleFirma.Permiso });
        using (Establecer(esc.Supervisor, "SUPERVISOR"))
        {
            var fabrica = new FabricaConexiones(
                new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
                SesionActual.ObtenerSesionSql);
            Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
            var reloj = new FakeTimeProvider(AhoraBaseUtc);
            var traductor = new TraductorErrores();
            var supervisor = new ServicioAprobarOperacionConDobleFirma(
                new UnidadDeTrabajo(fabrica, traductor, reloj), new SolicitudAprobacionRepositorio(),
                new SesionUsuarioRepositorio(), new SesionActual(), traductor, reloj);
            var consulta = await supervisor.ConsultarSolicitud(solicitud, ct);
            Assert.True(consulta.EsExito, consulta.EsFallo ? consulta.Error.Mensaje : null);
            Assert.Equal(12_000L, consulta.Valor.MontoCentavos);
            var aprobacion = await supervisor.Resolver(new(Guid.CreateVersion7(), solicitud, Aprobar: true), ct);
            Assert.True(aprobacion.EsExito, aprobacion.EsFallo ? aprobacion.Error.Mensaje : null);
        }

        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var ejecutar = comando with { ComandoId = Guid.CreateVersion7(), SolicitudCompensacionId = solicitud };
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO",
                (await servicio.Liquidar(ejecutar with { ComandoId = comando.ComandoId }, ct)).Error.Codigo);
            var alterado = await servicio.Liquidar(ejecutar with { ComandoId = Guid.CreateVersion7(), PlazoDiasEstatuto = 45 }, ct);
            Assert.Equal("E-AUD-INTENCION-DISTINTA", alterado.Error.Codigo);
            cn.Execute("UPDATE per_cargo_socio SET pagado = 1 WHERE socio_id = @socio;", ids);
            var montoDistinto = await servicio.Liquidar(ejecutar with { ComandoId = Guid.CreateVersion7() }, ct);
            Assert.Equal("E-AUD-INTENCION-DISTINTA", montoDistinto.Error.Codigo);
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_capitalizacion_ahorro;"));
            cn.Execute("UPDATE per_cargo_socio SET pagado = 0 WHERE socio_id = @socio;", ids);
            const string cambiarVigencia = """
                UPDATE con_matriz_contable SET vigente_desde = @desde
                WHERE tipo_id IN (SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'COMPENSACION_CARGOS');
                """;
            Assert.Equal(1, cn.Execute(cambiarVigencia, new { desde = "2026-02-01" }));
            var cambioMatriz = await servicio.Liquidar(ejecutar with { ComandoId = Guid.CreateVersion7() }, ct);
            Assert.Equal("E-AUD-INTENCION-DISTINTA", cambioMatriz.Error.Codigo);
            Assert.Equal(1, cn.Execute(cambiarVigencia, new { desde = "2026-01-01" }));
            var final = await servicio.Liquidar(ejecutar, ct);
            Assert.True(final.EsExito, final.EsFallo ? final.Error.Mensaje : null);
            Assert.Null(final.Valor.SolicitudCompensacionPendienteId);
            Assert.Equal(18_500L, final.Valor.ValorNetoCentavos);
            Assert.Equal(final.Valor.LiquidacionId, (await servicio.Liquidar(ejecutar, ct)).Valor.LiquidacionId);
            Assert.Equal("E-PER-LIQ-DUPLICADA",
                (await servicio.Liquidar(ejecutar with { ComandoId = Guid.CreateVersion7() }, ct)).Error.Codigo);
        }

        Assert.Equal(1L, cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*) FROM tes_transaccion WHERE solicitud_aprobacion_id = @sol
              AND aprobado_por = @sup AND turno_id IS NULL AND valor = 12000;
            """, ids));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_capitalizacion_ahorro;"));
        Assert.Equal(12_000L, cn.ExecuteScalar<long>("SELECT pagado FROM per_cargo_socio WHERE socio_id = @socio;", ids));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Theory]
    [InlineData(false, false, "E-TES-TIPO-NO-CONFIGURADO")]
    [InlineData(true, false, "E-CON-021")]
    [InlineData(true, true, "E-TES-013")]
    public async Task CompensacionSinAutorizacionRevierteCapitalizacionLiquidacionYCargos(
        bool configurarTipo, bool dobleFirma, string codigo)
    {
        var esc = Preparar(30_000, 500, 50_000, false, false, configurarCompensacion: configurarTipo);
        using var cn = AbrirConexion();
        if (!configurarTipo)
        {
            // Reproduce el catálogo anterior en la copia aislada, sin eliminar filas de auditoría.
            Assert.Equal(1, cn.Execute(
                "UPDATE tes_tipo_transaccion SET codigo = 'TIPO_ANTERIOR' WHERE codigo = 'COMPENSACION_CARGOS';"));
        }
        else
        {
            cn.Execute(dobleFirma
                ? "UPDATE tes_tipo_transaccion SET requiere_doble_firma = 1 WHERE codigo = 'COMPENSACION_CARGOS';"
                : """
                  UPDATE con_matriz_contable SET vigente_desde = '2027-01-01'
                  WHERE tipo_id IN (SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'COMPENSACION_CARGOS');
                  """);
        }

        using var sesion = Establecer(esc.Secretario, "SECRETARIO");
        var resultado = await CrearServicio().Liquidar(new(Guid.CreateVersion7(), esc.SocioId), TestContext.Current.CancellationToken);
        Assert.True(resultado.EsFallo);
        Assert.Equal(codigo, resultado.Error.Codigo);

        var ids = new { socio = esc.SocioId.ToString("D"), cuenta = esc.CuentaId.ToString("D") };
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_liquidacion_haberes WHERE socio_id = @socio;", ids));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT pagado FROM per_cargo_socio WHERE socio_id = @socio;", ids));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_capitalizacion_ahorro WHERE cuenta_ahorro_id = @cuenta;", ids));
        Assert.Equal(30_000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @cuenta;", ids));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id = @cuenta;", ids));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-77/CA-3")]
    [Trait("Criterio", "SCRUM-77/CA-12")]
    public async Task PagarLiquidacion_EfectivoAlcanzaTopeVigenteYParametroDinamico_RechazaGeneraAlertaYPermiteTransferencia()
    {
        var esc = Preparar(
            saldoInicialCentavos: 250_000L,
            interesDevengadoCentavos: 0L,
            cargoPendienteCentavos: 0L,
            conTurnoAbierto: true,
            requiereDobleFirma: false);

        // actualizar EFECTIVO_MAXIMO en reg_parametro_normativo (cerrando vigente_hasta e insertando nueva versión a USD 2.000).
        using (var cnParam = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            using var tx = cnParam.BeginTransaction(deferred: false);
            var articuloId = cnParam.ExecuteScalar<string>(
                "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'EFECTIVO_MAXIMO' AND vigente_hasta IS NULL LIMIT 1;",
                transaction: tx);
            cnParam.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo = 'EFECTIVO_MAXIMO' AND vigente_hasta IS NULL;
                INSERT INTO reg_parametro_normativo (
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
                ) VALUES (
                    @id, @articulo, 'EFECTIVO_MAXIMO', 200000, 'USD_CENTAVOS', '2026-11-26', NULL, @ahora
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D"), articulo = articuloId, ahora = Instante },
                tx);
            tx.Commit();
        }

        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        Guid liquidacionId;
        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var resLiq = await servicio.LiquidarParaServicio(new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId), ct);
            Assert.True(resLiq.Exito, resLiq.EsFallo ? resLiq.Error.Mensaje : string.Empty);
            liquidacionId = resLiq.Datos!.LiquidacionId;
        }

        // USD 2.500 >= nuevo EFECTIVO_MAXIMO (USD 2.000) -> rechaza efectivo y genera alerta PLA.
        using (Establecer(esc.Cajero, "CAJERO"))
        {
            var resEfectivo = await servicio.PagarLiquidacionParaServicio(
                new PagarLiquidacionHaberesComando(Guid.CreateVersion7(), liquidacionId, MedioPago: "EFECTIVO", TurnoId: esc.TurnoId),
                ct);
            Assert.True(resEfectivo.EsFallo);
            Assert.Equal(MotorPla.CodigoErrorEfectivoMaximo, resEfectivo.Error.Codigo);
        }

        using (var cnCheck = AbrirConexion())
        {
            Assert.Equal(1L, cnCheck.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pla_alerta_lavado WHERE monto = 250000 AND estado = 'PENDIENTE';"));
            Assert.Equal("ACTIVA", cnCheck.ExecuteScalar<string>(
                "SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
                new { id = esc.CuentaId.ToString("D") }));
        }

        // Secretario registra el pago por otro medio (TRANSFERENCIA) sin turno y cierra la cuenta.
        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var resTransf = await servicio.PagarLiquidacionParaServicio(
                new PagarLiquidacionHaberesComando(Guid.CreateVersion7(), liquidacionId, MedioPago: "TRANSFERENCIA"),
                ct);
            Assert.True(resTransf.Exito, resTransf.EsFallo ? resTransf.Error.Mensaje : string.Empty);
            Assert.Equal("CANCELADA", resTransf.Datos!.EstadoCuenta);
            Assert.Equal("TRANSFERENCIA", resTransf.Datos.MedioPago);
            Assert.Equal(250_000L, resTransf.Datos.ValorNetoPagadoCentavos);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-77/CA-4")]
    [Trait("Criterio", "SCRUM-77/CA-6")]
    [Trait("Criterio", "SCRUM-77/CA-9")]
    public async Task PagarLiquidacion_PeriodoCerradoOBloqueoJudicial_NoGrabaNadaYDevuelveCodigoFuncional()
    {
        var esc = Preparar(
            saldoInicialCentavos: 80_000L,
            interesDevengadoCentavos: 0L,
            cargoPendienteCentavos: 0L,
            conTurnoAbierto: true,
            requiereDobleFirma: false,
            periodoCerrado: true);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        Guid liquidacionId;
        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var resLiq = await servicio.LiquidarParaServicio(new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId), ct);
            Assert.True(resLiq.Exito, resLiq.EsFallo ? resLiq.Error.Mensaje : string.Empty);
            liquidacionId = resLiq.Datos!.LiquidacionId;
        }

        using (Establecer(esc.Cajero, "CAJERO"))
        {
            var resPago = await servicio.PagarLiquidacionParaServicio(
                new PagarLiquidacionHaberesComando(Guid.CreateVersion7(), liquidacionId, MedioPago: "EFECTIVO", TurnoId: esc.TurnoId),
                ct);
            Assert.True(resPago.EsFallo);
            Assert.StartsWith("E-", resPago.Error.Codigo, StringComparison.Ordinal);
            Assert.DoesNotContain("SQLite Error", resPago.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        }

        using var cn = AbrirConexion();
        Assert.Equal("ACTIVA", cn.ExecuteScalar<string>(
            "SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;",
            new { id = esc.CuentaId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));

        // Regla de dominio: cuenta bloqueada judicialmente no se cancela.
        var cuentaBloq = CuentaAhorro.Reconstruir(
            Guid.CreateVersion7(), esc.SocioId, "AHO-000999", "V", "DA", new DateOnly(2026, 1, 1),
            Dinero.DeCentavos(10_000L), Dinero.DeCentavos(10_000L), Dinero.Cero, Dinero.Cero,
            null, EstadoCuentaAhorro.Bloqueada, null, null);
        var cierreBloq = cuentaBloq.Cerrar(new DateOnly(2026, 11, 26), "RETIRO", tieneBloqueoJudicialVigente: true);
        Assert.True(cierreBloq.EsFallo);
        Assert.Equal("E-AHO-CUENTA-BLOQUEADA-JUDICIAL", cierreBloq.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-77/CA-7")]
    [Trait("Criterio", "SCRUM-77/CA-8")]
    public async Task PagarLiquidacion_ControlTurnoEfectivoYDobleFirma_ExigeTurnoEnEfectivoYAprobacionSupervisor()
    {
        var esc = Preparar(
            saldoInicialCentavos: 90_000L,
            interesDevengadoCentavos: 0L,
            cargoPendienteCentavos: 0L,
            conTurnoAbierto: false,
            requiereDobleFirma: true,
            montoDobleFirmaCentavos: 50_000L);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        Guid liquidacionId;
        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var resLiq = await servicio.LiquidarParaServicio(new LiquidarHaberesComando(Guid.CreateVersion7(), esc.SocioId), ct);
            Assert.True(resLiq.Exito, resLiq.EsFallo ? resLiq.Error.Mensaje : string.Empty);
            liquidacionId = resLiq.Datos!.LiquidacionId;
        }

        // (R-01): efectivo sin turno abierto se rechaza.
        using (Establecer(esc.Cajero, "CAJERO"))
        {
            var sinTurno = await servicio.PagarLiquidacionParaServicio(
                new PagarLiquidacionHaberesComando(Guid.CreateVersion7(), liquidacionId, MedioPago: "EFECTIVO"),
                ct);
            Assert.True(sinTurno.EsFallo);
            Assert.Equal("E-TES-TURNO-NO-ABIERTO", sinTurno.Error.Codigo);
        }

        // Abrir turno para el cajero y probar (R-03) doble firma.
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turno, @caja, @cajero, @fecha, 200000, 200000, 'ABIERTO');
                """,
                new { turno = esc.TurnoId.ToString("D"), caja = esc.CajaId.ToString("D"), cajero = esc.Cajero.Id.ToString("D"), fecha = Fecha });
        }

        Guid solicitudId;
        using (Establecer(esc.Cajero, "CAJERO"))
        {
            var resPendiente = await servicio.PagarLiquidacionParaServicio(
                new PagarLiquidacionHaberesComando(Guid.CreateVersion7(), liquidacionId, MedioPago: "EFECTIVO", TurnoId: esc.TurnoId),
                ct);
            Assert.True(resPendiente.Exito, resPendiente.EsFallo ? resPendiente.Error.Mensaje : string.Empty);
            Assert.True(resPendiente.Datos!.PendienteDobleFirma);
            Assert.NotNull(resPendiente.Datos.SolicitudAprobacionId);
            Assert.Null(resPendiente.Datos.TransaccionId);
            Assert.Equal("ACTIVA", resPendiente.Datos.EstadoCuenta);
            solicitudId = resPendiente.Datos.SolicitudAprobacionId!.Value;
        }

        // Supervisor aprueba la solicitud de doble firma.
        using (var cn = AbrirConexion())
        {
            SesionDePrueba = esc.Supervisor.SesionId;
            cn.Execute(
                """
                UPDATE aud_solicitud_aprobacion
                SET estado = 'APROBADA', aprobador_id = @sup, fecha_resolucion = @ahora
                WHERE solicitud_aprobacion_id = @sol;
                """,
                new { sup = esc.Supervisor.Id.ToString("D"), ahora = Instante, sol = solicitudId.ToString("D") });
        }

        using (Establecer(esc.Cajero, "CAJERO"))
        {
            var resFinal = await servicio.PagarLiquidacionParaServicio(
                new PagarLiquidacionHaberesComando(
                    Guid.CreateVersion7(),
                    liquidacionId,
                    MedioPago: "EFECTIVO",
                    TurnoId: esc.TurnoId,
                    SolicitudAprobacionId: solicitudId,
                    AprobadoPor: esc.Supervisor.Id),
                ct);
            Assert.True(resFinal.Exito, resFinal.EsFallo ? resFinal.Error.Mensaje : string.Empty);
            Assert.False(resFinal.Datos!.PendienteDobleFirma);
            Assert.Equal("CANCELADA", resFinal.Datos.EstadoCuenta);
            Assert.NotNull(resFinal.Datos.TransaccionId);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-77/CA-1")]
    [Trait("Criterio", "SCRUM-77/CA-7")]
    public async Task ModuloSociosYGrpc_RegistraServicioYEjecutaSinTurnoPorTransferencia()
    {
        var esc = Preparar(
            saldoInicialCentavos: 40_000L,
            interesDevengadoCentavos: 0L,
            cargoPendienteCentavos: 0L,
            conTurnoAbierto: false,
            requiereDobleFirma: false);
        var servicio = CrearServicio();
        var ct = TestContext.Current.CancellationToken;

        // Verifica registro en ModuloSocios.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        new ModuloSocios().RegistrarServicios(servicios, config);
        Assert.Contains(servicios, d => d.ServiceType == typeof(ServicioLiquidarHaberes));

        // Invocación gRPC sin using SICAFIN.Contratos.
        var grpc = new SociosGrpc(
            null!,
            null!,
            servicioLiquidarHaberes: servicio);

        using (Establecer(esc.Secretario, "SECRETARIO"))
        {
            var reqLiq = CrearMensajeGrpc(
                "SICAFIN.Contratos.Socios.LiquidarHaberesSolicitud",
                ("ComandoId", CrearComandoIdGrpc(Guid.CreateVersion7())),
                ("SocioId", esc.SocioId.ToString("D")));
            var respLiq = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.LiquidarHaberes), reqLiq, new ContextoGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respLiq, "Exito")!);
            var liqResumen = ObtenerPropiedad(respLiq, "Liquidacion")!;
            var liqIdTexto = (string)ObtenerPropiedad(liqResumen, "LiquidacionId")!;

            var reqPago = CrearMensajeGrpc(
                "SICAFIN.Contratos.Socios.PagarLiquidacionHaberesSolicitud",
                ("ComandoId", CrearComandoIdGrpc(Guid.CreateVersion7())),
                ("LiquidacionId", liqIdTexto),
                ("MedioPago", "TRANSFERENCIA"));
            var respPago = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.PagarLiquidacionHaberes), reqPago, new ContextoGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respPago, "Exito")!);
            var pagoResumen = ObtenerPropiedad(respPago, "Pago")!;
            Assert.Equal("CANCELADA", (string?)ObtenerPropiedad(pagoResumen, "EstadoCuenta"));
            Assert.Equal(40_000L, (long)ObtenerPropiedad(pagoResumen, "ValorNetoPagadoCentavos")!);
        }
    }

    private ServicioLiquidarHaberes CrearServicio(IExportadorReporte? exportador = null)
    {
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        var parametros = new ParametrosVigentes(consultaSql);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var sesion = new SesionActual();
        var sesiones = new SesionUsuarioRepositorio();
        var usuarios = new UsuarioRepositorio(consultaSql);
        var socios = new SocioRepositorio();
        var cuentas = new CuentaAhorroRepositorio();
        var liquidaciones = new LiquidacionHaberesRepositorio();
        var turnos = new TurnoCajaRepositorio();
        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());
        var controlLavado = new ServicioControlLavadoEnEfectivo(
            ejecutor,
            uow,
            parametros,
            new ControlLavadoRepositorio(),
            new AlertaLavadoRepositorio(),
            new FormularioLicitudRepositorio(),
            sesiones,
            sesion,
            traductor,
            reloj);

        return new ServicioLiquidarHaberes(
            ejecutor,
            uow,
            sesion,
            sesiones,
            usuarios,
            socios,
            cuentas,
            liquidaciones,
            turnos,
            parametros,
            contabilizar,
            controlLavado,
            reloj,
            exportador);
    }

    private Escenario Preparar(
        long saldoInicialCentavos,
        long interesDevengadoCentavos,
        long cargoPendienteCentavos,
        bool conTurnoAbierto,
        bool requiereDobleFirma,
        long montoDobleFirmaCentavos = 0L,
        bool periodoCerrado = false,
        bool configurarCompensacion = true)
    {
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoOctId = Guid.CreateVersion7();
        var periodoNovId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrgId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton VALUES ('1701', '17', 'Quito');
            INSERT INTO reg_parroquia VALUES ('170101', '1701', 'Centro', 'URBANA');
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
            ) VALUES (
                @institucion, '1790000000001', 'Caja Comunal Prueba', 'COMUNAL', 'SEPS-PRB-001', '2023-01-01',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec'
            );
            INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
            VALUES (@oficina, @institucion, '170101', 'OF-001', 'Calle Principal 123', 1);
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@caja, @oficina, 'VENTANILLA', 5000000);
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicio, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoOct, @ejercicio, 10, 'ABIERTO'),
                   (@periodoNov, @ejercicio, 11, @estadoPeriodo);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionOrg, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', '2026-01-05T11:00:00.000Z', 10, 10, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucion, @sesionOrg, 'RES-001', 'OTRA', 'Designacion de oficial y aprobacion de ahorro', 10, 0, 0, 0);
            UPDATE tes_tipo_transaccion
            SET requiere_doble_firma = @requiereDobleFirma,
                monto_doble_firma = @montoDobleFirma
            WHERE tipo_id = @tipoRetAho;
            """,
            new
            {
                institucion = Guid.CreateVersion7().ToString("D"),
                oficina = Guid.CreateVersion7().ToString("D"),
                caja = cajaId.ToString("D"),
                ejercicio = ejercicioId.ToString("D"),
                periodoOct = periodoOctId.ToString("D"),
                periodoNov = periodoNovId.ToString("D"),
                estadoPeriodo = periodoCerrado ? "CERRADO" : "ABIERTO",
                organo = organoId.ToString("D"),
                sesionOrg = sesionOrgId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                requiereDobleFirma = requiereDobleFirma ? 1 : 0,
                montoDobleFirma = montoDobleFirmaCentavos,
                tipoRetAho = TipoRetAhoId,
            },
            tx);

        var secretario = SembrarUsuario(cn, tx, "secretario.d36", "1710000301", RolSecretarioId);
        var cajero = SembrarUsuario(cn, tx, "cajero.d36", "1710000302", RolCajeroId);
        var supervisor = SembrarUsuario(cn, tx, "supervisor.d36", "1710000303", RolSupervisorId);
        var oficialPersonaId = SembrarPersona(cn, tx, "1710000304", "Oficial", "Cumplimiento");
        var socioPersonaId = SembrarPersona(cn, tx, "1710000305", "Maria", "Retirada");

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolSec, 'd3.liquidar_haberes', 0),
                   (@rolCaj, 'd3.liquidar_haberes', 0);
            INSERT INTO pla_contraparte (contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual, frecuencia_actualizacion_meses, ultima_actualizacion, desde)
            VALUES (@cpOficial, @personaOficial, 'EMPLEADO', 'BAJO', 12, '2026-01-01', '2026-01-01'),
                   (@cpSocio, @personaSocio, 'SOCIO', 'BAJO', 12, '2026-01-01', '2026-01-01');
            INSERT INTO pla_oficial_cumplimiento (
                oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla
            ) VALUES (
                @oficial, @cpOficial, 'INTERNO', 'TITULAR', @resolucion,
                'SEPS-OC-2026-01', '2026-01-05', 'UAFE-001', 40
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, fecha_salida, motivo_salida, estado, es_fundador)
            VALUES (@socio, @personaSocio, 'SOC-000010', '2026-01-10', '2026-11-25', 'RETIRO_VOLUNTARIO', 'RETIRADO', 0);
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, evaluacion_riesgo_id, vigente_desde
            ) VALUES (
                @producto, 'AHORRO', 'AHO-VISTA', 'Ahorro a la vista', 'ACTIVO', 0, @eval, '2026-01-01'
            );
            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha
            ) VALUES (
                @eval, @producto, 'Riesgo bajo de captacion a la vista', 'BAJO', 'Control de umbrales PLA', '2026-01-01'
            );
            INSERT INTO aho_version_producto (version_producto_id, producto_id, codigo, activo, retirable, saldo_minimo)
            VALUES (@componente, @producto, 'VISTA', 1, 1, 500);
            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
            ) VALUES (
                @cuenta, @socio, 'AHO-000010', 'V', 'DA', '2026-01-15',
                @saldoInicial, 0, @interesDevengado, 0, 'ACTIVA'
            );
            """,
            new
            {
                rolSec = RolSecretarioId,
                rolCaj = RolCajeroId,
                cpOficial = contraparteOficialId.ToString("D"),
                personaOficial = oficialPersonaId.ToString("D"),
                cpSocio = contraparteSocioId.ToString("D"),
                personaSocio = socioPersonaId.ToString("D"),
                oficial = oficialId.ToString("D"),
                resolucion = resolucionId.ToString("D"),
                socio = socioId.ToString("D"),
                producto = productoId.ToString("D"),
                eval = evaluacionId.ToString("D"),
                componente = versionProductoId.ToString("D"),
                cuenta = cuentaId.ToString("D"),
                saldoInicial = saldoInicialCentavos,
                interesDevengado = interesDevengadoCentavos,
            },
            tx);

        if (saldoInicialCentavos > 0)
        {
            var asientoSeedId = Guid.CreateVersion7();
            var txSeedId = Guid.CreateVersion7();
            var movSeedId = Guid.CreateVersion7();

            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, periodo_contable_id, numero, tipo, origen, fecha, glosa, estado,
                    total_debe, total_haber, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asiento, @periodoOct, 'ASI-SEED-0001', 'DIARIO', 'AUTOMATICO', @fechaSeed, 'Saldo inicial prueba', 'BORRADOR',
                    @monto, @monto, @sistema, NULL, @hashAsiento
                );
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
                VALUES (@det1, @asiento, @cuentaDebe, @monto, 0),
                       (@det2, @asiento, @cuentaHaber, 0, @monto);
                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @sistema
                WHERE asiento_id = @asiento;
                """,
                new
                {
                    asiento = asientoSeedId.ToString("D"),
                    periodoOct = periodoOctId.ToString("D"),
                    fechaSeed = FechaSemillaAnterior,
                    monto = saldoInicialCentavos,
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                    hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoSeedId.ToByteArray())),
                    det1 = Guid.CreateVersion7().ToString("D"),
                    det2 = Guid.CreateVersion7().ToString("D"),
                    cuentaDebe = CuentaDebeSemillaId,
                    cuentaHaber = CuentaHaberSemillaId,
                },
                tx);

            SesionDePrueba = cajero.SesionId;
            cn.Execute(
                """
                INSERT INTO tes_transaccion (
                    transaccion_id, tipo_id, asiento_id, comprobante, valor, fecha_contable,
                    fecha_hora_real, estado, socio_id, registrado_por, hash_registro
                ) VALUES (
                    @txId, @tipoCap, @asiento, 'CMP-SEED-0001', @monto, @fechaSeed,
                    '2026-10-15T10:00:00.000Z', 'V', @socio, @cajero, @hashTx
                );
                INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuenta, @componente);
                INSERT INTO aho_movimiento_ahorro (
                    movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id, naturaleza,
                    valor, saldo_resultante, fecha_valor, secuencia_movimiento
                ) VALUES (
                    @movId, @txId, @cuenta, @componente, 'C',
                    @monto, @monto, @fechaSeed, 1
                );
                """,
                new
                {
                    txId = txSeedId.ToString("D"),
                    tipoCap = TipoCapitalizacionSeedId,
                    asiento = asientoSeedId.ToString("D"),
                    monto = saldoInicialCentavos,
                    fechaSeed = FechaSemillaAnterior,
                    socio = socioId.ToString("D"),
                    cajero = cajero.Id.ToString("D"),
                    hashTx = Convert.ToHexStringLower(SHA256.HashData(txSeedId.ToByteArray())),
                    movId = movSeedId.ToString("D"),
                    cuenta = cuentaId.ToString("D"),
                    componente = versionProductoId.ToString("D"),
                },
                tx);
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        }
        else
        {
            cn.Execute(
                "INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuenta, @componente);",
                new { cuenta = cuentaId.ToString("D"), componente = versionProductoId.ToString("D") },
                tx);
        }

        if (interesDevengadoCentavos > 0)
        {
            cn.Execute(
                """
                INSERT INTO aho_interes_ahorro_diario (
                    devengo_id, cuenta_ahorro_id, fecha, saldo_base, tasa, base_dias, interes, capitalizacion_id
                ) VALUES (
                    @devId, @cuenta, '2026-11-25', @saldoBase, 4000000, 360, @interes, NULL
                );
                """,
                new
                {
                    devId = Guid.CreateVersion7().ToString("D"),
                    cuenta = cuentaId.ToString("D"),
                    saldoBase = saldoInicialCentavos,
                    interes = interesDevengadoCentavos,
                },
                tx);
        }

        if (cargoPendienteCentavos > 0 && configurarCompensacion)
        {
            cn.Execute(
                """
                UPDATE tes_tipo_transaccion SET requiere_doble_firma = 0, monto_doble_firma = 0
                WHERE codigo = @codigo;
                INSERT INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza,
                    movimiento, reportable_seps, usada_por_caja, vigente_desde)
                SELECT @auxiliar, '1699', 'Auxiliar de prueba', 3, cuenta_contable_id, 'D', 1, 0, 1, '2026-01-01'
                FROM con_plan_cuenta WHERE codigo = '16';
                INSERT INTO con_matriz_contable (matriz_id, tipo_id, cuenta_debe_id, cuenta_haber_id, vigente_desde)
                SELECT @matriz, t.tipo_id, c.cuenta_contable_id, @auxiliar, '2026-01-01'
                FROM tes_tipo_transaccion t CROSS JOIN con_plan_cuenta c
                WHERE t.codigo = @codigo AND c.codigo = '210135';
                """,
                new
                {
                    codigo = TipoTransaccion.CompensacionCargos,
                    auxiliar = Guid.CreateVersion7().ToString("D"),
                    matriz = Guid.CreateVersion7().ToString("D"),
                }, tx);
        }

        if (cargoPendienteCentavos > 0)
        {
            var conceptoId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO per_concepto_cargo (concepto_id, codigo, tipo_valor, valor, vigente_desde, resolucion_id)
                VALUES (@concepto, 'CUOTA_ORD', 'FIJO', @valor, '2026-01-01', @resolucion);
                INSERT INTO per_cargo_socio (cargo_socio_id, socio_id, concepto_id, fecha, valor, pagado, estado)
                VALUES (@cargoId, @socio, @concepto, '2026-11-01', @valor, 0, 'PENDIENTE');
                """,
                new
                {
                    concepto = conceptoId.ToString("D"),
                    cargoId = Guid.CreateVersion7().ToString("D"),
                    socio = socioId.ToString("D"),
                    valor = cargoPendienteCentavos,
                    resolucion = resolucionId.ToString("D"),
                },
                tx);
        }

        if (conTurnoAbierto)
        {
            cn.Execute(
                """
                INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES (@turno, @caja, @cajero, @fecha, 500000, 500000, 'ABIERTO');
                """,
                new
                {
                    turno = turnoId.ToString("D"),
                    caja = cajaId.ToString("D"),
                    cajero = cajero.Id.ToString("D"),
                    fecha = Fecha,
                },
                tx);
        }

        tx.Commit();
        return new Escenario(secretario, cajero, supervisor, cajaId, turnoId, socioId, cuentaId);
    }

    private static Guid SembrarPersona(
        SqliteConnection cn,
        SqliteTransaction tx,
        string documento,
        string nombres,
        string apellidos)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @persona, 'N', 'C', @documento, @nombres, @apellidos, '1990-05-15', 'M', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 120000, 0, @ahora
            );
            """,
            new { persona = personaId.ToString("D"), documento, nombres, apellidos, ahora = Instante },
            tx);
        return personaId;
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string documento,
        string rolId)
    {
        var personaId = SembrarPersona(cn, tx, documento, "Usuario", nombre);
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre);
        cn.Execute(
            """
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (@usuario, @persona, @nombre, @hash, 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuario, @rol, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @usuario, @ahora, '127.0.0.1', 'Estacion prueba', 'EXITO', @huella);
            """,
            new
            {
                usuario = usuario.Id.ToString("D"),
                persona = personaId.ToString("D"),
                nombre,
                hash = HashClavePrueba,
                rol = rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesion = usuario.SesionId.ToString("D"),
                ahora = Instante,
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario, string rol) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [rol]);

    private static object CrearComandoIdGrpc(Guid comandoId) =>
        CrearMensajeGrpc("SICAFIN.Contratos.Comun.ComandoId", ("Valor", comandoId.ToString("D")));

    private static object CrearMensajeGrpc(string nombreTipo, params (string Propiedad, object? Valor)[] valores)
    {
        var tipo = typeof(SociosGrpc).BaseType!.Assembly.GetType(nombreTipo)
            ?? throw new InvalidOperationException($"No se encontró el tipo {nombreTipo}.");
        var instancia = Activator.CreateInstance(tipo)!;
        foreach (var (propiedad, valor) in valores)
        {
            tipo.GetProperty(propiedad)!.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static async Task<object> InvocarGrpcAsync(
        SociosGrpc grpc,
        string metodo,
        object solicitud,
        ServerCallContext contexto)
    {
        var tarea = (Task)typeof(SociosGrpc).GetMethod(metodo)!.Invoke(grpc, [solicitud, contexto])!;
        await tarea.ConfigureAwait(false);
        return tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
    }

    private static object? ObtenerPropiedad(object instancia, string nombre) =>
        instancia.GetType().GetProperty(nombre, BindingFlags.Public | BindingFlags.Instance)?.GetValue(instancia);

    private sealed class ContextoGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.socios.v1.ServicioSocios/Test";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:5443";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => new(string.Empty, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed class ExportadorStub : IExportadorReporte
    {
        public int Invocaciones { get; private set; }

        public Task<Resultado<ArchivoSalida>> GenerarArchivo(
            TablaReporte tabla,
            FormatoSalida formato,
            CancellationToken ct = default)
        {
            Invocaciones++;
            var contenido = "%PDF-1.4\n%comprobante-liquidacion"u8.ToArray();
            var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
            return Task.FromResult(Resultado<ArchivoSalida>.Exito(
                new ArchivoSalida("comprobante-liquidacion.pdf", "application/pdf", contenido, huella)));
        }

        public Task<Resultado<MetadatosArchivoSalida>> ExportarEnFlujo(
            TablaReporte tabla,
            FormatoSalida formato,
            Stream destino,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Resultado> Imprimir(TablaReporte tabla, string impresora, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre);

    private sealed record Escenario(
        UsuarioPrueba Secretario,
        UsuarioPrueba Cajero,
        UsuarioPrueba Supervisor,
        Guid CajaId,
        Guid TurnoId,
        Guid SocioId,
        Guid CuentaId);
}
