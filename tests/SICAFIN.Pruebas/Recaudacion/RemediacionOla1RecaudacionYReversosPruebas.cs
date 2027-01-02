using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aportaciones;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Fondos;
using SICAFIN.Aplicacion.Recaudacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Recaudacion;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "RecaudacionYReversos")]
public sealed class RemediacionOla1RecaudacionYReversosPruebas : BaseDePrueba
{
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdRolSupervisor = Guid.Parse("6a31bf94-9685-5d93-bf99-96592be6a4ce");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid CuentaPatrimonio330105 = Guid.Parse("7b95d1a0-50b0-527c-8860-a9a1f2df85d7");
    private static readonly Guid CuentaPasivoFondo250105 = Guid.Parse("78dc2aeb-e9f4-5b62-bbbc-ae209eea5c64");
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    private static int _sec;

    [Fact]
    public async Task RecaudacionCompuesta_ConEfectivo_ValidaTurnoAbiertoDelActorEIncrementaSaldoSistema()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(conTurnoAbierto: false, conSaldoAhorroInicial: 0L);

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servApo = scope.ServiceProvider.GetRequiredService<ServicioAportacionesPatrimoniales>();
        var servRec = scope.ServiceProvider.GetRequiredService<ServicioRecaudacionCompuesta>();

        Guid polId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.s5a", esc.SesionCajeroId, ["CAJERO"]))
        {
            var prod = await servApo.DefinirProducto(
                new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO-S5-TURNO", "Aporte S5", 2_000, 2_000, "MENSUAL"),
                ct);
            Assert.True(prod.EsExito, prod.EsFallo ? prod.Error.Mensaje : null);
            var ctaApo = await servApo.AbrirCuenta(new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), esc.SocioId, prod.Valor.ProductoAportacionId), ct);
            Assert.True(ctaApo.EsExito, ctaApo.EsFallo ? ctaApo.Error.Mensaje : null);

            var pol = await servRec.DefinirPolitica(
                new DefinirPoliticaCuotaCompuestaComando(
                    Guid.CreateVersion7(),
                    "POL-S5-EFEC",
                    5_000L,
                    "MENSUAL",
                    [
                        new ReglaCuotaCompuestaEntrada(1, "APORTACION_PATRIMONIAL", "VALOR_FIJO", ValorFijoCentavos: 2_000L),
                        new ReglaCuotaCompuestaEntrada(2, "AHORRO", "REMANENTE"),
                    ]),
                ct);
            Assert.True(pol.EsExito, pol.EsFallo ? pol.Error.Mensaje : null);
            polId = pol.Valor.PoliticaCuotaId;

            // 1) Actor SIN turno abierto debe fallar explícitamente (E-TES-TURNO-NO-ABIERTO) antes de contabilizar.
            var sinTurno = await servRec.RegistrarRecaudacion(
                new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polId, esc.SocioId, esc.TipoRecaudacionEfectivoId, 5_000L),
                ct);
            Assert.True(sinTurno.EsFallo);
            Assert.Equal("E-TES-TURNO-NO-ABIERTO", sinTurno.Error.Codigo);
        }

        // Abrir turno del cajero con saldo inicial 10_000
        var turnoId = AbrirTurnoParaUsuario(esc.CajeroId, saldoCentavos: 10_000L);
        using (SesionActual.Establecer(esc.CajeroId, "caj.s5a", esc.SesionCajeroId, ["CAJERO"]))
        {
            // 2) Con turno abierto del actor (incluso sin especificar TurnoId), debe resolver turno e incrementar saldo_sistema.
            var ok = await servRec.RegistrarRecaudacion(
                new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polId, esc.SocioId, esc.TipoRecaudacionEfectivoId, 5_000L),
                ct);
            Assert.True(ok.EsExito, ok.EsFallo ? $"{ok.Error.Codigo}: {ok.Error.Mensaje}" : null);

            using var cn = AbrirConexion();
            Assert.Equal(15_000L, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @tid;", new { tid = turnoId }));
            Assert.Equal(turnoId.ToString("D"), cn.ExecuteScalar<string>("SELECT turno_id FROM tes_transaccion WHERE transaccion_id = @id;", new { id = ok.Valor.TransaccionId }));
        }
    }

    [Fact]
    public async Task RecaudacionCompuesta_ReglaAhorroConDestinoId_AcreditaCuentaIndicadaYRechazaOtroSocio()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(conTurnoAbierto: true);

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servFon = scope.ServiceProvider.GetRequiredService<ServicioFondosInstitucionales>();
        var servRec = scope.ServiceProvider.GetRequiredService<ServicioRecaudacionCompuesta>();

        using (SesionActual.Establecer(esc.CajeroId, "caj.s5b", esc.SesionCajeroId, ["CAJERO"]))
        {
            var fon = await servFon.CrearFondo(
                new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON-S5-DEST", "Fondo S5 Destino", "CONTRIBUCION_SOCIO", 500L, "MENSUAL"),
                ct);
            Assert.True(fon.EsExito, fon.EsFallo ? fon.Error.Mensaje : null);

            var polDestino = await servRec.DefinirPolitica(
                new DefinirPoliticaCuotaCompuestaComando(
                    Guid.CreateVersion7(),
                    "POL-S5-DEST2",
                    5_000L,
                    "MENSUAL",
                    [
                        new ReglaCuotaCompuestaEntrada(1, "AHORRO", "VALOR_FIJO", ValorFijoCentavos: 3_500L, DestinoId: esc.CuentaAhorro1Id),
                        new ReglaCuotaCompuestaEntrada(2, "FONDO_INSTITUCIONAL", "REMANENTE", DestinoId: fon.Valor.FondoId),
                    ]),
                ct);
            Assert.True(polDestino.EsExito, polDestino.EsFallo ? polDestino.Error.Mensaje : null);

            var ok = await servRec.RegistrarRecaudacion(
                new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polDestino.Valor.PoliticaCuotaId, esc.SocioId, esc.TipoRecaudacionEfectivoId, 5_000L, esc.TurnoId),
                ct);
            Assert.True(ok.EsExito, ok.EsFallo ? $"{ok.Error.Codigo}: {ok.Error.Mensaje}" : null);

            using var cn = AbrirConexion();
            Assert.Equal(3_500L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorro1Id }));
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));

            // Política apuntando a cuenta de OTRO socio debe fallar con E-AHO-TITULAR-DISTINTO sin acreditar la cuenta del socio.
            var polAjena = await servRec.DefinirPolitica(
                new DefinirPoliticaCuotaCompuestaComando(
                    Guid.CreateVersion7(),
                    "POL-S5-AJENA",
                    1_000L,
                    "MENSUAL",
                    [new ReglaCuotaCompuestaEntrada(1, "AHORRO", "REMANENTE", DestinoId: esc.CuentaOtroSocioId)]),
                ct);
            Assert.True(polAjena.EsExito, polAjena.EsFallo ? polAjena.Error.Mensaje : null);

            var ajena = await servRec.RegistrarRecaudacion(
                new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), polAjena.Valor.PoliticaCuotaId, esc.SocioId, esc.TipoRecaudacionEfectivoId, 1_000L, esc.TurnoId),
                ct);
            Assert.True(ajena.EsFallo);
            Assert.Equal("E-AHO-TITULAR-DISTINTO", ajena.Error.Codigo);
            Assert.Equal(3_500L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorro1Id }));
        }
    }

    [Fact]
    public async Task RevertirRecaudacionCompuesta_CoexistenAhorroAportacionYFondo_CompensaTodoSinCortocircuito()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(conTurnoAbierto: true);

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servApo = scope.ServiceProvider.GetRequiredService<ServicioAportacionesPatrimoniales>();
        var servFon = scope.ServiceProvider.GetRequiredService<ServicioFondosInstitucionales>();
        var servRec = scope.ServiceProvider.GetRequiredService<ServicioRecaudacionCompuesta>();
        var servRev = scope.ServiceProvider.GetRequiredService<ServicioRevertirTransaccion>();

        Guid txRecaudacionId;
        Guid fondoId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.s5c", esc.SesionCajeroId, ["CAJERO"]))
        {
            var prod = await servApo.DefinirProducto(
                new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO-S5-REV", "Aporte S5 Rev", 2_000, 2_400, "MENSUAL"),
                ct);
            Assert.True(prod.EsExito, prod.EsFallo ? prod.Error.Mensaje : null);
            Assert.True((await servApo.AbrirCuenta(new AbrirCuentaAportacionesComando(Guid.CreateVersion7(), esc.SocioId, prod.Valor.ProductoAportacionId), ct)).EsExito);

            var fon = await servFon.CrearFondo(
                new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON-S5-REV", "Fondo S5 Rev", "CONTRIBUCION_SOCIO", 100L, "MENSUAL"),
                ct);
            Assert.True(fon.EsExito, fon.EsFallo ? fon.Error.Mensaje : null);
            fondoId = fon.Valor.FondoId;

            var pol = await servRec.DefinirPolitica(
                new DefinirPoliticaCuotaCompuestaComando(
                    Guid.CreateVersion7(),
                    "POL-S5-REV",
                    5_000L,
                    "MENSUAL",
                    [
                        new ReglaCuotaCompuestaEntrada(1, "AHORRO", "VALOR_FIJO", ValorFijoCentavos: 2_500L),
                        new ReglaCuotaCompuestaEntrada(2, "APORTACION_PATRIMONIAL", "VALOR_FIJO", ValorFijoCentavos: 2_400L),
                        new ReglaCuotaCompuestaEntrada(3, "FONDO_INSTITUCIONAL", "REMANENTE", DestinoId: fondoId),
                    ]),
                ct);
            Assert.True(pol.EsExito, pol.EsFallo ? pol.Error.Mensaje : null);

            var rec = await servRec.RegistrarRecaudacion(
                new RegistrarRecaudacionCompuestaComando(Guid.CreateVersion7(), pol.Valor.PoliticaCuotaId, esc.SocioId, esc.TipoRecaudacionEfectivoId, 5_000L, esc.TurnoId),
                ct);
            Assert.True(rec.EsExito, rec.EsFallo ? $"{rec.Error.Codigo}: {rec.Error.Mensaje}" : null);
            txRecaudacionId = rec.Valor.TransaccionId;
        }

        using (var cnPre = AbrirConexion())
        {
            Assert.Equal(2_500L, cnPre.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorro1Id }));
            Assert.Equal(2_400L, cnPre.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = esc.SocioId }));
            Assert.Equal(100L, cnPre.ExecuteScalar<long>("SELECT saldo_disponible FROM fon_fondo_institucional WHERE fondo_id = @id;", new { id = fondoId }));
            Assert.Equal(55_000L, cnPre.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
        }

        using (SesionActual.Establecer(esc.SupervisorId, "sup.s5c", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var rev = await servRev.Revertir(
                new RevertirTransaccionComando(Guid.CreateVersion7(), txRecaudacionId, "Reverso completo recaudación compuesta", esc.TurnoId),
                ct);
            Assert.False(rev.EsFallo, rev.EsFallo ? $"{rev.Error?.Codigo}: {rev.Error?.Mensaje}" : null);
            Assert.Equal("RECAUDACION_COMPUESTA", rev.Datos!.TipoCompensacion);
            Assert.Equal(1, rev.Datos.MovimientosAhorroCompensados);
        }

        using var cn = AbrirConexion();
        Assert.Equal("R", cn.ExecuteScalar<string>("SELECT estado FROM tes_transaccion WHERE transaccion_id = @id;", new { id = txRecaudacionId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorro1Id }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT capital_aportado FROM apo_cuenta_aportacion WHERE socio_id = @id;", new { id = esc.SocioId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_disponible FROM fon_fondo_institucional WHERE fondo_id = @id;", new { id = fondoId }));
        Assert.Equal(50_000L, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_apo_conciliacion_saldos;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_fon_conciliacion_saldos;"));
    }

    [Fact]
    public async Task RevertirPagoCredito_100PorCientoDesdeAhorroConTipoPagoCre_NoViolaETes012YRestauraTodo()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario(conTurnoAbierto: true, conSaldoAhorroInicial: 20_000L, conCreditoVigente: true);

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servCobro = scope.ServiceProvider.GetRequiredService<ServicioCobrarCuotaDeCredito>();
        var servRev = scope.ServiceProvider.GetRequiredService<ServicioRevertirTransaccion>();

        Guid txPagoId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.s5d", esc.SesionCajeroId, ["CAJERO", "ADMINISTRADOR_SISTEMA"]))
        {
            var pago = await servCobro.CobrarCuota(
                new CobrarCuotaDeCreditoComando(
                    Guid.CreateVersion7(),
                    esc.CreditoId!.Value,
                    MontoCentavos: 5_000L,
                    TurnoId: esc.TurnoId,
                    DocumentoSoporte: "PAGO-CRE-AHO-100",
                    Fuentes: [new FuentePagoEntrada("CUENTA_AHORRO", 5_000L, CuentaAhorroId: esc.CuentaAhorro1Id)]),
                ct);
            Assert.True(pago.Exito, pago.EsFallo ? $"{pago.Error.Codigo}: {pago.Error.Mensaje}" : null);
            txPagoId = pago.Datos!.TransaccionId!.Value;
        }

        // El turno no debe alterar su saldo_sistema porque el pago fue 100 % desde ahorro.
        using (var cnMid = AbrirConexion())
        {
            Assert.Equal(50_000L, cnMid.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
            Assert.Equal(15_000L, cnMid.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorro1Id }));
        }

        // Cerrar turno para comprobar que un reverso 100 % ahorro con PAGO_CRE (afecta_efectivo = 1) no exige efectivo ni dispara E-TES-012.
        CerrarTurno(esc.TurnoId);

        using (SesionActual.Establecer(esc.SupervisorId, "sup.s5d", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var rev = await servRev.Revertir(
                new RevertirTransaccionComando(Guid.CreateVersion7(), txPagoId, "Reverso PAGO_CRE 100% ahorro sin efectivo"),
                ct);
            Assert.False(rev.EsFallo, rev.EsFallo ? $"{rev.Error?.Codigo}: {rev.Error?.Mensaje}" : null);
            Assert.Equal("PAGO_CREDITO", rev.Datos!.TipoCompensacion);
            Assert.Equal(1, rev.Datos.MovimientosAhorroCompensados);
        }

        using var cn = AbrirConexion();
        Assert.Equal("R", cn.ExecuteScalar<string>("SELECT estado FROM tes_transaccion WHERE transaccion_id = @id;", new { id = txPagoId }));
        Assert.Equal(20_000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAhorro1Id }));
        Assert.Equal(10_000L, cn.ExecuteScalar<long>("SELECT saldo_capital FROM cre_credito WHERE credito_id = @id;", new { id = esc.CreditoId }));
        Assert.Equal(50_000L, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @id;", new { id = esc.TurnoId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    private ServiceProvider CrearProveedor()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        RegistroServicios.Registrar(servicios, configuracion);
        servicios.RemoveAll<FabricaConexiones>();
        servicios.AddSingleton(fabrica);
        servicios.RemoveAll<TimeProvider>();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero)));
        return servicios.BuildServiceProvider();
    }

    private Guid AbrirTurnoParaUsuario(Guid cajeroId, long saldoCentavos)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        var ofId = cn.ExecuteScalar<Guid>("SELECT oficina_id FROM reg_oficina LIMIT 1;");
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@cajaId,@ofId,'VENTANILLA',5000000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turnoId,@cajaId,@cajeroId,'2026-11-26',@saldo,@saldo,'ABIERTO');
            """,
            new { cajaId, ofId, turnoId, cajeroId, saldo = saldoCentavos });
        return turnoId;
    }

    private void CerrarTurno(Guid turnoId)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        cn.Execute("UPDATE tes_turno_caja SET estado = 'CERRADO' WHERE turno_id = @id;", new { id = turnoId });
    }

    private EscenarioS5 PrepararEscenario(
        bool conTurnoAbierto,
        long conSaldoAhorroInicial = 0L,
        bool conCreditoVigente = false)
    {
        var saldoAhorroInicial = conSaldoAhorroInicial;
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        SemillaContablePrueba.AsegurarTodoBase(tx.Connection!, tx);

        var n1 = Interlocked.Increment(ref _sec);
        var n2 = Interlocked.Increment(ref _sec);
        var n3 = Interlocked.Increment(ref _sec);
        var n4 = Interlocked.Increment(ref _sec);
        var tag = Guid.CreateVersion7().ToString("N")[^6..];

        var cajeroId = Guid.CreateVersion7();
        var sesCajId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var sesSupId = Guid.CreateVersion7();
        InsertarUsuario(cn, tx, cajeroId, sesCajId, $"caj_{tag}", $"176{n1:D7}", IdRolCajero);
        InsertarUsuario(cn, tx, supervisorId, sesSupId, $"sup_{tag}", $"177{n2:D7}", IdRolSupervisor);

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite)
            VALUES
              (@rolCaj,'d15.gestionar_aportaciones',999999999999999),
              (@rolCaj,'d15.gestionar_fondos',999999999999999),
              (@rolCaj,'d15.gestionar_recaudacion_compuesta',999999999999999),
              (@rolCaj,'d11.cobrar_cuota_credito',999999999999999),
              (@rolSup,'d2.revertir_transaccion',999999999999999);
            INSERT INTO con_ejercicio(ejercicio_id,anio,estado)
            SELECT @ej,2026,'ABIERTO' WHERE NOT EXISTS (SELECT 1 FROM con_ejercicio WHERE anio = 2026);
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado)
            SELECT @per,(SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1),11,'ABIERTO'
            WHERE NOT EXISTS (SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id WHERE e.anio = 2026 AND p.mes = 11);
            """,
            new { rolCaj = IdRolCajero, rolSup = IdRolSupervisor, ej = Guid.CreateVersion7(), per = Guid.CreateVersion7() },
            tx);

        var prv = $"PRV-{tag}";
        var can = $"CAN-{tag}";
        var par = $"PAR-{tag}";
        var socioId = Guid.CreateVersion7();
        var otroSocioId = Guid.CreateVersion7();
        var pSocId = Guid.CreateVersion7();
        var pOtroId = Guid.CreateVersion7();
        var prodAhoId = Guid.CreateVersion7();
        var verAhoId = Guid.CreateVersion7();
        var cta1Id = Guid.CreateVersion7();
        var cta2Id = Guid.CreateVersion7();
        var ctaOtroId = Guid.CreateVersion7();
        var tipoRecId = SemillaContablePrueba.TipoDepositoAhorro;

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES(@prv,'Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES(@can,@prv,'Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES(@par,@can,'Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico)
            SELECT @instId,@ruc,'Caja S5','AHORRO','SEPS-S5','2020-01-01','ACTIVA','REGULARIZADA','2027-01-01',0,'022000005','s5@caja.ec'
            WHERE NOT EXISTS (SELECT 1 FROM reg_institucion);
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            SELECT @ofId,(SELECT institucion_id FROM reg_institucion LIMIT 1),@par,@codOf,'Av S5',1
            WHERE NOT EXISTS (SELECT 1 FROM reg_oficina);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES
                (@pSocId,'N','C',@idSoc,'Lucia','Mora','1992-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',150000,0,'2026-01-01T00:00:00.000Z'),
                (@pOtroId,'N','C',@idOtro,'Mario','Cobo','1991-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','COMERCIO',150000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES
                (@socioId,@pSocId,@numSoc,'2024-01-01','ACTIVO',0),
                (@otroSocioId,@pOtroId,@numOtro,'2024-01-01','ACTIVO',0);

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,vigente_desde)
            VALUES(@prodAhoId,'AHORRO',@codProd,'Ahorro S5','EN_EVALUACION',0,'2026-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@prodAhoId,@prodAhoId,'Riesgo','BAJO','Control','2026-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@prodAhoId WHERE producto_id=@prodAhoId;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,numero_version,codigo,activo,retirable,saldo_minimo)
            VALUES(@verAhoId,@prodAhoId,1,'VISTA',1,1,0);

            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES
                (@cta1Id,@socioId,@numCta1,'V','DA','2025-01-01',@saldoIni,0,'ACTIVA'),
                (@ctaOtroId,@otroSocioId,@numCtaOtro,'V','DA','2025-01-01',0,0,'ACTIVA');
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id)
            VALUES (@cta1Id,@verAhoId), (@ctaOtroId,@verAhoId);
            """,
            new
            {
                prv,
                can,
                par,
                instId = Guid.CreateVersion7(),
                ruc = $"17955{n3:D8}",
                ofId = Guid.CreateVersion7(),
                codOf = $"OF-{tag}",
                pSocId,
                idSoc = $"185{n3:D7}",
                pOtroId,
                idOtro = $"186{n4:D7}",
                socioId,
                numSoc = $"SOC-{tag}",
                otroSocioId,
                numOtro = $"OTR-{tag}",
                prodAhoId,
                codProd = $"AHO-{tag}",
                verAhoId,
                cta1Id,
                numCta1 = $"CTA1-{tag}",
                ctaOtroId,
                numCtaOtro = $"CTAO-{tag}",
                saldoIni = saldoAhorroInicial,
            },
            tx);

        Guid turnoId = Guid.Empty;
        if (conTurnoAbierto)
        {
            var ofRealId = cn.ExecuteScalar<Guid>("SELECT oficina_id FROM reg_oficina LIMIT 1;", transaction: tx);
            var cajaId = Guid.CreateVersion7();
            turnoId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@cajaId,@ofRealId,'VENTANILLA',5000000);
                INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
                VALUES(@turnoId,@cajaId,@cajeroId,'2026-11-26',50000,50000,'ABIERTO');
                """,
                new { cajaId, ofRealId, turnoId, cajeroId },
                tx);
        }

        if (saldoAhorroInicial > 0)
        {
            var ejId = cn.ExecuteScalar<Guid>("SELECT periodo_contable_id FROM con_periodo_contable LIMIT 1;", transaction: tx);
            var ctaDebe = SemillaContablePrueba.CuentaEfectivo110105;
            var ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135;
            var asIni = Guid.CreateVersion7();
            var txIni = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,elaborado_por,hash_registro,estado,total_debe,total_haber)
                VALUES(@asIni,@numAs,@ejId,'2026-11-26','DIARIO','AUTOMATICO','Saldo inicial S5',@sys,@hash,'BORRADOR',@monto,@monto);
                INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber,socio_id)
                VALUES(@d1,@asIni,@ctaDebe,@monto,0,@socioId),(@d2,@asIni,@ctaHaber,0,@monto,@socioId);
                UPDATE con_asiento_contable SET estado='APROBADO', aprobado_por=@sys WHERE asiento_id=@asIni;
                INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
                VALUES(@txIni,@comp,@turnoId,@tipoDep,@socioId,'2026-11-26','2026-11-26T08:00:00.000Z',@monto,'V',@sys,@asIni,@hash);
                INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
                VALUES(@movIni,@txIni,@cta1Id,@verAhoId,'C',@monto,@monto,'2026-11-26',1);
                """,
                new
                {
                    asIni,
                    numAs = $"AS-S5-{tag}",
                    ejId,
                    sys = SesionActual.UsuarioSistemaId,
                    monto = saldoAhorroInicial,
                    d1 = Guid.CreateVersion7(),
                    d2 = Guid.CreateVersion7(),
                    ctaDebe,
                    ctaHaber,
                    socioId,
                    txIni,
                    turnoId = turnoId == Guid.Empty ? (Guid?)null : turnoId,
                    comp = $"CMP-S5-{tag}",
                    tipoDep = SemillaContablePrueba.TipoDepositoAhorro,
                    hash = new string('a', 64),
                    movIni = Guid.CreateVersion7(),
                    cta1Id,
                    verAhoId,
                },
                tx);
        }

        SemillaContablePrueba.AsegurarReglaMatrizContable(
            cn, tipoRecId, SemillaContablePrueba.CuentaEfectivo110105, CuentaPatrimonio330105, componente: "APORTACION_PATRIMONIAL", transaccion: tx);
        SemillaContablePrueba.AsegurarReglaMatrizContable(
            cn, tipoRecId, SemillaContablePrueba.CuentaEfectivo110105, CuentaPasivoFondo250105, componente: "FONDO_INSTITUCIONAL", transaccion: tx);
        SemillaContablePrueba.AsegurarReglaMatrizContable(
            cn, tipoRecId, SemillaContablePrueba.CuentaEfectivo110105, SemillaContablePrueba.CuentaDepositosAhorro210135, componente: "AHORRO", transaccion: tx);

        Guid? creditoId = null;
        if (conCreditoVigente)
        {
            creditoId = Guid.CreateVersion7();
            var prodCreId = Guid.CreateVersion7();
            var orgId = Guid.CreateVersion7();
            var sesOrgId = Guid.CreateVersion7();
            var resId = Guid.CreateVersion7();
            var verManId = Guid.CreateVersion7();
            var solId = Guid.CreateVersion7();

            cn.Execute(
                """
                INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@orgId,'DIRECTIVO',0,'SOCIOS');
                INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
                VALUES(@sesOrgId,@orgId,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
                INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
                VALUES(@resId,@sesOrgId,@numRes,'CREDITO','Aprobación S5',5,0,0,0);
                INSERT INTO pla_manual_interno(manual_id,tipo)
                SELECT @manId,'CREDITO' WHERE NOT EXISTS (SELECT 1 FROM pla_manual_interno WHERE tipo = 'CREDITO');
                INSERT INTO pla_version_manual(version_manual_id,manual_id,version,resolucion_aprobacion_id,vigente_desde)
                VALUES(@verManId,(SELECT manual_id FROM pla_manual_interno WHERE tipo = 'CREDITO' LIMIT 1),COALESCE((SELECT MAX(version)+1 FROM pla_version_manual),1),@resId,'2026-01-05');

                INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,resolucion_id,vigente_desde)
                VALUES(@prodCreId,'CREDITO',@codCre,'Crédito S5','EN_EVALUACION',0,@resId,'2026-01-05');
                INSERT INTO cre_producto_credito(producto_id,segmento_id,nombre,metodo,tasa_nominal_anual,monto_maximo,plazo_max_meses,pct_encaje,garantes_requeridos,resolucion_id)
                VALUES(@prodCreId,@seg,'Consumo S5','FRANCES',100000,5000000,36,0,0,@resId);
                INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
                VALUES(@evalCreId,@prodCreId,'Riesgo bajo','BAJO','Control','2026-01-05');
                UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@evalCreId WHERE producto_id=@prodCreId;

                INSERT INTO cre_solicitud_credito(solicitud_id,socio_id,producto_id,version_manual_id,monto,plazo_meses,destino,capacidad_pago,pct_sobre_activos,socio_es_dignatario,resolucion_id,estado)
                VALUES(@solId,@socioId,@prodCreId,@verManId,10000,2,'Capital',50000,10000,0,@resId,'APROBADA');
                INSERT INTO cre_credito(credito_id,numero_operacion,solicitud_id,socio_id,producto_id,monto,numero_cuotas,periodicidad_pago,tipo_origen,origen_operacion,tipo_operacion,condicion_mujer_emprendedora,destino_financiero,actividad_destino,parroquia_destino_id,clase_garantia,fecha_concesion,fecha_vencimiento,tasa_nominal_anual,tasa_efectiva_anual,fecha_desembolso,tasa_maxima_aplicada,saldo_capital,estado_cartera,estado)
                VALUES(@credId,@numOp,@solId,@socioId,@prodCreId,10000,2,'MENSUAL','NUEVA','PROPIO','CREDITO','NA','CONSUMO','GENERAL',@par,'GQ','2026-11-26','2027-01-26',100000,104700,'2026-11-26',(SELECT tasa_efectiva_maxima FROM cre_tasa_maxima WHERE segmento_id = @seg AND vigente_desde <= '2026-11-26' AND (vigente_hasta IS NULL OR vigente_hasta >= '2026-11-26') ORDER BY vigente_desde DESC LIMIT 1),10000,'POR_VENCER','VIGENTE');
                INSERT INTO cre_titulo_credito(titulo_id,credito_id,tipo,numero,fecha_suscripcion,custodio)
                VALUES(@titId,@credId,'PAGARE',@numPag,'2026-11-26','Bóveda');
                INSERT INTO cre_cuota_credito(cuota_id,credito_id,numero,vencimiento,capital,interes,capital_pagado,interes_pagado,estado)
                VALUES
                    (@c1,@credId,1,'2026-12-26',5000,0,0,0,'PENDIENTE'),
                    (@c2,@credId,2,'2027-01-26',5000,0,0,0,'PENDIENTE');
                """,
                new
                {
                    orgId,
                    sesOrgId,
                    resId,
                    numRes = $"RES-S5-{tag}",
                    manId = Guid.CreateVersion7(),
                    verManId,
                    prodCreId,
                    codCre = $"CRE-{tag}",
                    evalCreId = Guid.CreateVersion7(),
                    seg = IdSegmentoConsumo,
                    solId,
                    socioId,
                    credId = creditoId.Value,
                    numOp = $"OP-S5-{tag}",
                    par,
                    titId = Guid.CreateVersion7(),
                    numPag = $"PAG-S5-{tag}",
                    c1 = Guid.CreateVersion7(),
                    c2 = Guid.CreateVersion7(),
                },
                tx);
        }

        tx.Commit();
        return new EscenarioS5(
            cajeroId,
            sesCajId,
            supervisorId,
            sesSupId,
            socioId,
            cta1Id,
            cta2Id,
            ctaOtroId,
            tipoRecId,
            turnoId,
            creditoId);
    }

    private static void InsertarUsuario(
        System.Data.IDbConnection cn,
        System.Data.IDbTransaction tx,
        Guid usuarioId,
        Guid sesionId,
        string nombre,
        string ident,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@personaId,'N','C',@ident,'Usuario',@nombre,'1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
            VALUES(@usuarioId,@personaId,@nombre,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
            INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@usuarioId,@rol,'2026-01-01',@sys);
            INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
            VALUES(@sesionId,@usuarioId,'2026-11-26T08:00:00.000Z','127.0.0.1','TEST-S5','EXITO',@hash);
            """,
            new
            {
                personaId,
                ident = ident.Length > 10 ? ident[^10..] : ident,
                usuarioId,
                nombre,
                rol = rolId,
                sys = SesionActual.UsuarioSistemaId,
                sesionId,
                hash = Convert.ToHexStringLower(SHA256.HashData(sesionId.ToByteArray())),
            },
            tx);
    }

    private sealed record EscenarioS5(
        Guid CajeroId,
        Guid SesionCajeroId,
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid SocioId,
        Guid CuentaAhorro1Id,
        Guid CuentaAhorro2Id,
        Guid CuentaOtroSocioId,
        Guid TipoRecaudacionEfectivoId,
        Guid TurnoId,
        Guid? CreditoId);
}
