using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "Credito")]
public sealed class RemediacionOla1CreditoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdRolSupervisor = Guid.Parse("6a31bf94-9685-5d93-bf99-96592be6a4ce");
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    private static int _sec;

    [Fact]
    public async Task CobrarCuota_PagoTotalQueCancelaCredito_LiberaBloqueosEncajeGaranteYGarantiasReales()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenarioBase(montoCentavos: 100_000L, pctEncaje: 50_000L, tasaNominalProducto: 50_000L, conTurnoAbierto: true);

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servDesemb = scope.ServiceProvider.GetRequiredService<ServicioDesembolsarCredito>();
        var servCobro = scope.ServiceProvider.GetRequiredService<ServicioCobrarCuotaDeCredito>();

        using (var sOf = SesionActual.Establecer(esc.OficialId, "oficial.s4", esc.SesionOficialId, ["OFICIAL_CREDITO", "ADMINISTRADOR_SISTEMA"]))
        {
            var pDes = await servDesemb.DesembolsarParaServicio(new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId), ct);
            Assert.True(pDes.Exito, pDes.Error?.Mensaje);
            AprobarSolicitud(pDes.Datos!.SolicitudAprobacionId!.Value, esc.SupervisorId, esc.SesionSupervisorId);
            var okDes = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId, SolicitudAprobacionId: pDes.Datos.SolicitudAprobacionId, AprobadoPor: esc.SupervisorId),
                ct);
            Assert.True(okDes.Exito, okDes.Error?.Mensaje);
        }

        // Registrar garantía real activa en cre_credito_garantia y validar bloqueo ENCAJE_CREDITO + GARANTE vigentes.
        var garantiaId = SembrarGarantiaRealEnCredito(esc.CreditoId, esc.PersonaSocioId);
        using (var cnPre = AbrirConexion())
        {
            Assert.Equal(2L, cnPre.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_bloqueo_ahorro WHERE credito_id = @id AND estado = 'VIGENTE';", new { id = esc.CreditoId }));
            Assert.Equal(1L, cnPre.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_credito_garantia WHERE credito_id = @id AND hasta IS NULL;", new { id = esc.CreditoId }));
        }

        using (var sCaj = SesionActual.Establecer(esc.CajeroId, "cajero.s4", esc.SesionCajeroId, ["CAJERO", "ADMINISTRADOR_SISTEMA"]))
        {
            var consulta = await servCobro.ConsultarCredito(new ConsultarCreditoParaCobroConsulta(CreditoId: esc.CreditoId), ct);
            Assert.True(consulta.Exito, consulta.Error?.Mensaje);
            var total = consulta.Datos!.TotalAPagarCentavos;
            Assert.True(total >= 100_000L);

            var cobro = await servCobro.CobrarCuota(
                new CobrarCuotaDeCreditoComando(
                    Guid.CreateVersion7(),
                    CreditoId: esc.CreditoId,
                    MontoCentavos: total,
                    TurnoId: esc.TurnoId,
                    DocumentoSoporte: "REC-CANCEL-S4"),
                ct);
            Assert.True(cobro.Exito, cobro.Error?.Mensaje);
            Assert.Equal("CANCELADO", cobro.Datos!.EstadoCreditoResultante);
        }

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_bloqueo_ahorro WHERE credito_id = @id AND estado = 'VIGENTE';", new { id = esc.CreditoId }));
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_bloqueo_ahorro WHERE credito_id = @id AND estado = 'LIBERADO';", new { id = esc.CreditoId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaSocioId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaGaranteId }));
        Assert.Equal("2026-11-26", cn.ExecuteScalar<string>("SELECT hasta FROM cre_credito_garantia WHERE credito_id = @id AND garantia_id = @gid;", new { id = esc.CreditoId, gid = garantiaId }));
    }

    [Fact]
    public async Task DesembolsarCredito_UsaBaseDiasAnioParametroContabilizaCanalCorrectoYAlineaNetoEncaje()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        ActualizarParametroVigente("BASE_DIAS_ANIO", 365L);

        // 1) Desembolso CUENTA_AHORRO con encaje 2% (2000) y otrosDescuentos 1000 => neto = 97_000, acreditado en ahorro = 99_000 (neto + encaje).
        var escAho = PrepararEscenarioBase(montoCentavos: 100_000L, pctEncaje: 20_000L, tasaNominalProducto: 50_000L, conTurnoAbierto: true);
        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servDesemb = scope.ServiceProvider.GetRequiredService<ServicioDesembolsarCredito>();

        using (var sOf = SesionActual.Establecer(escAho.OficialId, "oficial.s4a", escAho.SesionOficialId, ["OFICIAL_CREDITO", "ADMINISTRADOR_SISTEMA"]))
        {
            var pend = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), escAho.CreditoId, CanalDesembolso: "CUENTA_AHORRO", OtrosDescuentosCentavos: 1_000L),
                ct);
            Assert.True(pend.Exito, pend.Error?.Mensaje);
            AprobarSolicitud(pend.Datos!.SolicitudAprobacionId!.Value, escAho.SupervisorId, escAho.SesionSupervisorId);

            var ok = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), escAho.CreditoId, CanalDesembolso: "CUENTA_AHORRO", OtrosDescuentosCentavos: 1_000L, SolicitudAprobacionId: pend.Datos.SolicitudAprobacionId, AprobadoPor: escAho.SupervisorId),
                ct);
            Assert.True(ok.Exito, ok.Error?.Mensaje);
            Assert.Equal(97_000L, ok.Datos!.ValorNetoCentavos);
            Assert.Equal(2_000L, ok.Datos.ValorRetenidoReservaCentavos);
            Assert.Equal(99_000L, ok.Datos.SaldoCuentaResultanteCentavos);
        }

        // 2) Desembolso EFECTIVO debe acreditar cuenta 110105 (FONDEO_EFECTIVO), no 210135.
        var escEfec = PrepararEscenarioBase(montoCentavos: 50_000L, pctEncaje: 0L, conTurnoAbierto: true, sufix: "EF");
        Guid asientoEfecId;
        using (var sOf = SesionActual.Establecer(escEfec.OficialId, "oficial.s4e", escEfec.SesionOficialId, ["OFICIAL_CREDITO", "ADMINISTRADOR_SISTEMA"]))
        {
            var pend = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), escEfec.CreditoId, CanalDesembolso: "EFECTIVO", TurnoId: escEfec.TurnoId),
                ct);
            Assert.True(pend.Exito, pend.Error?.Mensaje);
            AprobarSolicitud(pend.Datos!.SolicitudAprobacionId!.Value, escEfec.SupervisorId, escEfec.SesionSupervisorId);

            var ok = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), escEfec.CreditoId, CanalDesembolso: "EFECTIVO", TurnoId: escEfec.TurnoId, SolicitudAprobacionId: pend.Datos.SolicitudAprobacionId, AprobadoPor: escEfec.SupervisorId),
                ct);
            Assert.True(ok.Exito, ok.Error?.Mensaje);
            asientoEfecId = ok.Datos!.AsientoId!.Value;
        }

        using var cn = AbrirConexion();
        var haberEfec = cn.ExecuteScalar<string>(
            """
            SELECT p.codigo
            FROM con_asiento_detalle d
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE d.asiento_id = @aid AND d.haber > 0
            LIMIT 1;
            """,
            new { aid = asientoEfecId });
        Assert.Equal("110105", haberEfec);
        Assert.Equal(500_000L - 50_000L, cn.ExecuteScalar<long>("SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @tid;", new { tid = escEfec.TurnoId }));

        // 3) Desembolso ORDEN_PAGO debe acreditar cuenta 110310 (FONDEO_BANCO).
        var escBan = PrepararEscenarioBase(montoCentavos: 50_000L, pctEncaje: 0L, conTurnoAbierto: false, sufix: "OB");
        Guid asientoBanId;
        using (var sOf = SesionActual.Establecer(escBan.OficialId, "oficial.s4b", escBan.SesionOficialId, ["OFICIAL_CREDITO", "ADMINISTRADOR_SISTEMA"]))
        {
            var pend = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), escBan.CreditoId, CanalDesembolso: "ORDEN_PAGO", CuentaInstitucionalId: escBan.CuentaInstitucionalId, EvidenciaOrdenPago: "OP-BCE-S4"),
                ct);
            Assert.True(pend.Exito, pend.Error?.Mensaje);
            AprobarSolicitud(pend.Datos!.SolicitudAprobacionId!.Value, escBan.SupervisorId, escBan.SesionSupervisorId);

            var ok = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), escBan.CreditoId, CanalDesembolso: "ORDEN_PAGO", CuentaInstitucionalId: escBan.CuentaInstitucionalId, EvidenciaOrdenPago: "OP-BCE-S4", SolicitudAprobacionId: pend.Datos.SolicitudAprobacionId, AprobadoPor: escBan.SupervisorId),
                ct);
            Assert.True(ok.Exito, ok.Error?.Mensaje);
            asientoBanId = ok.Datos!.AsientoId!.Value;
        }

        var haberBan = cn.ExecuteScalar<string>(
            """
            SELECT p.codigo
            FROM con_asiento_detalle d
            JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id
            WHERE d.asiento_id = @aid AND d.haber > 0
            LIMIT 1;
            """,
            new { aid = asientoBanId });
        Assert.Equal("110310", haberBan);

        // 4) Verificar que baseDiasAnio = 365 fue usado en la TIE recalculada con otrosDescuentos = 1000 en escAho.
        var cuotasBase = FabricaMetodoAmortizacion.Crear(MetodoAmortizacion.Frances).Valor
            .GenerarTabla(escAho.CreditoId, Dinero.DeCentavos(100_000L), 12, Tasa.DeMillonesimas(50_000L), 360, FechaOperativa).Valor.Cuotas;
        var fechaAnt = FechaOperativa;
        var cuotasRehidratadas = new List<CuotaCredito>(cuotasBase.Count);
        foreach (var c in cuotasBase)
        {
            var dias = Math.Max(1, c.Vencimiento.DayNumber - fechaAnt.DayNumber);
            fechaAnt = c.Vencimiento;
            cuotasRehidratadas.Add(CuotaCredito.Reconstruir(
                c.CuotaId, c.CreditoId, c.Numero, c.Vencimiento, dias,
                c.Capital, c.Interes, c.CapitalPagado, c.InteresPagado, c.SaldoCapitalDespues, c.Estado));
        }

        var tieBase365 = TablaAmortizacion.EvaluarTasaEfectivaAnual(97_000L, cuotasRehidratadas, 365).Valor.Millonesimas;
        var tieBase360 = TablaAmortizacion.EvaluarTasaEfectivaAnual(97_000L, cuotasRehidratadas, 360).Valor.Millonesimas;
        var tiePersistida = cn.ExecuteScalar<long>("SELECT tasa_efectiva_anual FROM cre_credito WHERE credito_id = @id;", new { id = escAho.CreditoId });
        Assert.Equal(tieBase365, tiePersistida);
        Assert.NotEqual(tieBase360, tiePersistida);
    }

    [Fact]
    public async Task AnularDesembolso_SinSolicitudAutogeneraR03YDebitaBrutoCuandoHuboEncaje()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenarioBase(montoCentavos: 100_000L, pctEncaje: 50_000L, tasaNominalProducto: 50_000L, conTurnoAbierto: false);

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servDesemb = scope.ServiceProvider.GetRequiredService<ServicioDesembolsarCredito>();
        var servAnul = scope.ServiceProvider.GetRequiredService<ServicioAnularDesembolso>();

        // Desembolso real en CUENTA_AHORRO con encaje 5% -> acredita 100_000 y bloquea 5_000.
        using (var sOf = SesionActual.Establecer(esc.OficialId, "oficial.s4n", esc.SesionOficialId, ["OFICIAL_CREDITO", "ADMINISTRADOR_SISTEMA"]))
        {
            var pend = await servDesemb.DesembolsarParaServicio(new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId), ct);
            Assert.True(pend.Exito, pend.Error?.Mensaje);
            AprobarSolicitud(pend.Datos!.SolicitudAprobacionId!.Value, esc.SupervisorId, esc.SesionSupervisorId);
            var ok = await servDesemb.DesembolsarParaServicio(
                new DesembolsarCreditoComando(Guid.CreateVersion7(), esc.CreditoId, SolicitudAprobacionId: pend.Datos.SolicitudAprobacionId, AprobadoPor: esc.SupervisorId),
                ct);
            Assert.True(ok.Exito, ok.Error?.Mensaje);
        }

        Guid solAnulId;
        using (var sSup = SesionActual.Establecer(esc.SupervisorId, "sup.s4n", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var pendAnul = await servAnul.AnularDesembolso(
                new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Anulación integral con encaje."),
                ct);
            Assert.False(pendAnul.EsFallo, pendAnul.EsFallo ? pendAnul.Error?.Mensaje : null);
            Assert.True(pendAnul.Datos!.PendienteDobleFirma);
            Assert.NotNull(pendAnul.Datos.SolicitudAprobacionId);
            solAnulId = pendAnul.Datos.SolicitudAprobacionId.Value;
        }

        AprobarSolicitud(solAnulId, esc.OficialId, esc.SesionOficialId);

        using (var sSup = SesionActual.Establecer(esc.SupervisorId, "sup.s4n", esc.SesionSupervisorId, ["SUPERVISOR"]))
        {
            var alterada = await servAnul.AnularDesembolso(
                new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Motivo distinto.", solAnulId), ct);
            Assert.True(alterada.EsFallo);
            Assert.Equal("E-AUD-INTENCION-ALTERADA", alterada.Error.Codigo);

            var anulOk = await servAnul.AnularDesembolso(
                new AnularDesembolsoComando(Guid.CreateVersion7(), esc.CreditoId, "Anulación integral con encaje.", solAnulId),
                ct);
            Assert.False(anulOk.EsFallo, anulOk.EsFallo ? anulOk.Error?.Mensaje : null);
            Assert.Equal("CANCELADO", anulOk.Datos!.EstadoCreditoResultante);
            Assert.Equal(100_000L, anulOk.Datos.ValorNetoDebitadoCentavos);
            Assert.Equal(0L, anulOk.Datos.SaldoContableResultanteCentavos);
        }

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaSocioId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT saldo_bloqueado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaSocioId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaSocioId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_tes_no_contabilizadas;"));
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

    private EscenarioS4 PrepararEscenarioBase(
        long montoCentavos,
        long pctEncaje,
        long tasaNominalProducto = 50_000L,
        bool conTurnoAbierto = false,
        string sufix = "S4")
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var tag = $"{sufix}{Guid.CreateVersion7().ToString("N")[^6..]}";
        var n1 = Interlocked.Increment(ref _sec);
        var n2 = Interlocked.Increment(ref _sec);
        var n3 = Interlocked.Increment(ref _sec);
        var n4 = Interlocked.Increment(ref _sec);
        var n5 = Interlocked.Increment(ref _sec);
        var oficialId = Guid.CreateVersion7();
        var sesOfId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var sesSupId = Guid.CreateVersion7();
        var cajeroId = Guid.CreateVersion7();
        var sesCajId = Guid.CreateVersion7();

        InsertarUsuario(cn, tx, oficialId, sesOfId, $"of_{tag}", $"171{n1:D7}", IdRolOficialCredito);
        InsertarUsuario(cn, tx, supervisorId, sesSupId, $"sup_{tag}", $"172{n2:D7}", IdRolSupervisor);
        InsertarUsuario(cn, tx, cajeroId, sesCajId, $"caj_{tag}", $"173{n3:D7}", IdRolCajero);

        cn.Execute(
            """
            INSERT INTO con_ejercicio(ejercicio_id, anio, estado)
            SELECT @ej, 2026, 'ABIERTO' WHERE NOT EXISTS (SELECT 1 FROM con_ejercicio WHERE anio = 2026);
            INSERT INTO con_periodo_contable(periodo_contable_id, ejercicio_id, mes, estado)
            SELECT @per, (SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1), 11, 'ABIERTO'
            WHERE NOT EXISTS (SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id=p.ejercicio_id WHERE e.anio=2026 AND p.mes=11);
            """,
            new { ej = Guid.CreateVersion7(), per = Guid.CreateVersion7() },
            tx);

        var prv = $"PRV-{tag}";
        var can = $"CAN-{tag}";
        var par = $"PAR-{tag}";
        var instId = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();
        var orgId = Guid.CreateVersion7();
        var sesOrgId = Guid.CreateVersion7();
        var resId = Guid.CreateVersion7();
        var verManId = Guid.CreateVersion7();
        var prodCreId = Guid.CreateVersion7();
        var prodAhoId = Guid.CreateVersion7();
        var verAhoId = Guid.CreateVersion7();
        var pSocId = Guid.CreateVersion7();
        var socId = Guid.CreateVersion7();
        var pGarId = Guid.CreateVersion7();
        var garSocId = Guid.CreateVersion7();
        var ctaSocId = Guid.CreateVersion7();
        var ctaGarId = Guid.CreateVersion7();
        var solId = Guid.CreateVersion7();
        var credId = Guid.CreateVersion7();
        var entFinId = Guid.CreateVersion7();
        var ctaInstId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia(provincia_id, nombre) VALUES(@prv, 'Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id, provincia_id, nombre) VALUES(@can, @prv, 'Quito');
            INSERT INTO reg_parroquia(parroquia_id, canton_id, nombre, tipo) VALUES(@par, @can, 'Centro', 'URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico)
            SELECT @instId,@ruc,'Caja S4','AHORRO','SEPS-S4','2020-01-01','ACTIVA','REGULARIZADA','2027-01-01',0,'022000001','s4@caja.ec'
            WHERE NOT EXISTS (SELECT 1 FROM reg_institucion);
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            SELECT @ofId,(SELECT institucion_id FROM reg_institucion LIMIT 1),@par,@codOf,'Av S4',1
            WHERE NOT EXISTS (SELECT 1 FROM reg_oficina);

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,razon_social,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pEntId,'J','R',@ruc,'Banco S4','Banco S4 Institucional','2000-01-01','M','NO_APLICA','ECU','ECU','SUPERIOR','PRIVADO','SERVICIOS',1000000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO tes_entidad_sfn(entidad_sfn_id,persona_id,tipo,codigo_entidad)
            VALUES(@entFinId,@pEntId,'BANCO',@codEnt);
            INSERT INTO tes_cuenta_institucional(cuenta_inst_id,entidad_sfn_id,numero,tipo,firmas_autorizadas,cuenta_contable_id)
            VALUES(@ctaInstId,@entFinId,@numBco,'AHORROS','Gerente S4',@cta110310);

            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@orgId,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesOrgId,@orgId,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@resId,@sesOrgId,@numRes,'CREDITO','Aprobación S4',5,0,0,0);
            INSERT INTO pla_manual_interno(manual_id,tipo)
            SELECT @manId,'CREDITO' WHERE NOT EXISTS (SELECT 1 FROM pla_manual_interno WHERE tipo = 'CREDITO');
            INSERT INTO pla_version_manual(version_manual_id,manual_id,version,resolucion_aprobacion_id,vigente_desde)
            VALUES(@verManId,(SELECT manual_id FROM pla_manual_interno WHERE tipo = 'CREDITO' LIMIT 1),COALESCE((SELECT MAX(version)+1 FROM pla_version_manual),1),@resId,'2026-01-05');

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,resolucion_id,vigente_desde)
            VALUES(@prodCreId,'CREDITO',@codCre,'Crédito S4','EN_EVALUACION',0,@resId,'2026-01-05');
            INSERT INTO cre_producto_credito(producto_id,segmento_id,nombre,metodo,tasa_nominal_anual,monto_maximo,plazo_max_meses,pct_encaje,garantes_requeridos,resolucion_id)
            VALUES(@prodCreId,@segId,'Consumo S4','FRANCES',@tasaNom,5000000,36,@pctEncaje,0,@resId);
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,resolucion_id,fecha)
            VALUES(@evalCreId,@prodCreId,'Riesgo','BAJO','Control',@resId,'2026-01-05');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@evalCreId WHERE producto_id=@prodCreId;

            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,resolucion_id,vigente_desde)
            SELECT @prodAhoId,'AHORRO',@codAho,'Ahorro S4','EN_EVALUACION',0,@resId,'2026-01-05'
            WHERE NOT EXISTS (SELECT 1 FROM cmp_producto_financiero WHERE tipo = 'AHORRO' AND estado = 'ACTIVO');
            """,
            new
            {
                prv,
                can,
                par,
                instId,
                ruc = $"17900{n1:D5}001",
                ofId,
                codOf = $"OF-{tag}",
                pEntId = Guid.CreateVersion7(),
                entFinId,
                codEnt = $"BCO{n1:D4}",
                ctaInstId,
                numBco = $"CTA-BCO-{tag}",
                cta110310 = SemillaContablePrueba.CuentaBancos110310,
                orgId,
                sesOrgId,
                resId,
                numRes = $"RES-{tag}",
                manId = Guid.CreateVersion7(),
                verManId,
                prodCreId,
                codCre = $"CRE-{tag}",
                segId = IdSegmentoConsumo,
                tasaNom = tasaNominalProducto,
                pctEncaje,
                evalCreId = Guid.CreateVersion7(),
                prodAhoId,
                codAho = $"AHO-{tag}",
            },
            tx);

        if (cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_version_producto WHERE activo = 1;", transaction: tx) == 0L)
        {
            var evalAho = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,resolucion_id,fecha)
                VALUES(@evalAho,@prodAhoId,'Riesgo','BAJO','Control',@resId,'2026-01-05');
                UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@evalAho WHERE producto_id=@prodAhoId;
                INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,resolucion_id,saldo_minimo)
                VALUES(@verAhoId,@prodAhoId,'VISTA-S4',1,1,@resId,0);
                """,
                new { evalAho, prodAhoId, resId, verAhoId },
                tx);
        }

        var versionAhorroActiva = cn.ExecuteScalar<Guid>("SELECT version_producto_id FROM aho_version_producto WHERE activo = 1 LIMIT 1;", transaction: tx);

        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pSocId,'N','C',@idSoc,'Juan','Perez','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','COMERCIO',150000,0,'2026-01-01T00:00:00.000Z'),
                  (@pGarId,'N','C',@idGar,'Ana','Lopez','1988-01-01','F','CASADO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',150000,0,'2026-01-01T00:00:00.000Z');
            """,
            new { pSocId, idSoc = $"181{n4:D7}", pGarId, idGar = $"182{n5:D7}" },
            tx);
        cn.Execute(
            """
            INSERT INTO pla_contraparte(contraparte_id,persona_id,tipo_rol,nivel_riesgo_actual,frecuencia_actualizacion_meses,ultima_actualizacion,desde)
            VALUES(@cpSoc,@pSocId,'SOCIO','BAJO',12,'2026-01-01','2026-01-01');
            INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
            VALUES(@socId,@pSocId,@numSoc,'2024-01-01','ACTIVO',0),
                  (@garSocId,@pGarId,@numGar,'2024-01-01','ACTIVO',0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@ctaSocId,@socId,@numCtaSoc,'V','DA','2025-01-01',0,0,'ACTIVA'),
                  (@ctaGarId,@garSocId,@numCtaGar,'V','DA','2025-01-01',50000,10000,'ACTIVA');
            INSERT INTO aho_contrato_ahorro(cuenta_ahorro_id,version_producto_id) VALUES(@ctaSocId,@verAho),(@ctaGarId,@verAho);

            INSERT INTO cre_solicitud_credito(solicitud_id,socio_id,producto_id,version_manual_id,monto,plazo_meses,destino,capacidad_pago,pct_sobre_activos,socio_es_dignatario,resolucion_id,estado)
            VALUES(@solId,@socId,@prodCreId,@verManId,@monto,12,'Capital de trabajo',120000,20000,0,@resId,'APROBADA');
            INSERT INTO cre_credito(credito_id,numero_operacion,solicitud_id,socio_id,producto_id,monto,numero_cuotas,periodicidad_pago,tipo_origen,origen_operacion,tipo_operacion,condicion_mujer_emprendedora,destino_financiero,actividad_destino,parroquia_destino_id,clase_garantia,fecha_concesion,fecha_vencimiento,tasa_nominal_anual,tasa_efectiva_anual,fecha_desembolso,tasa_maxima_aplicada,saldo_capital,estado_cartera,estado)
            VALUES(@credId,@numOp,@solId,@socId,@prodCreId,@monto,12,'MENSUAL','NUEVA','PROPIO','CREDITO','NA','CONSUMO','GENERAL',@par,'GQ','2026-11-26','2027-11-26',@tasaNom,@tasaNom,NULL,NULL,0,'POR_VENCER','CONCEDIDO');
            INSERT INTO cre_titulo_credito(titulo_id,credito_id,tipo,numero,fecha_suscripcion,custodio)
            VALUES(@titId,@credId,'PAGARE',@numPag,'2026-11-26','Bóveda');
            INSERT INTO cre_garante_credito(garante_id,credito_id,socio_garante_id,pct_bloqueo)
            VALUES(@garId,@credId,@garSocId,500000);
            INSERT INTO aho_bloqueo_ahorro(bloqueo_id,cuenta_ahorro_id,tipo,credito_id,valor,desde,estado)
            VALUES(@bloqGarId,@ctaGarId,'GARANTE',@credId,10000,'2026-11-26','VIGENTE');
            """,
            new
            {
                cpSoc = Guid.CreateVersion7(),
                pSocId,
                socId,
                numSoc = $"SOC-{tag}",
                garSocId,
                pGarId,
                numGar = $"GAR-{tag}",
                ctaSocId,
                numCtaSoc = $"CTAS-{tag}",
                ctaGarId,
                numCtaGar = $"CTAG-{tag}",
                verAho = versionAhorroActiva,
                solId,
                prodCreId,
                verManId,
                monto = montoCentavos,
                resId,
                credId,
                numOp = $"OP-{tag}",
                par,
                tasaNom = tasaNominalProducto,
                titId = Guid.CreateVersion7(),
                numPag = $"PAG-{tag}",
                garId = Guid.CreateVersion7(),
                bloqGarId = Guid.CreateVersion7(),
            },
            tx);

        var tabla = FabricaMetodoAmortizacion.Crear(MetodoAmortizacion.Frances).Valor
            .GenerarTabla(credId, Dinero.DeCentavos(montoCentavos), 12, Tasa.DeMillonesimas(tasaNominalProducto), 360, FechaOperativa).Valor;
        cn.Execute(
            """
            INSERT INTO cre_cuota_credito(cuota_id,credito_id,numero,vencimiento,capital,interes,capital_pagado,interes_pagado,estado)
            VALUES(@id,@credId,@num,@venc,@cap,@int,0,0,'PENDIENTE');
            """,
            tabla.Cuotas.Select(c => new
            {
                id = c.CuotaId,
                credId,
                num = c.Numero,
                venc = c.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                cap = c.Capital.Centavos,
                int_ = c.Interes.Centavos,
            }).Select(x => new { x.id, x.credId, x.num, x.venc, x.cap, @int = x.int_ }),
            tx);

        if (conTurnoAbierto)
        {
            var cajeroCajaId = sufix == "EF" ? oficialId : cajeroId;
            var ofRealId = cn.ExecuteScalar<Guid>("SELECT oficina_id FROM reg_oficina LIMIT 1;", transaction: tx);
            cn.Execute(
                "INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@cajaId,@ofRealId,'VENTANILLA',5000000);",
                new { cajaId, ofRealId },
                tx);

            cn.Execute(
                """
                INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
                VALUES(@turnoId,@cajaId,@cajeroCajaId,'2026-11-26',500000,500000,'ABIERTO');
                """,
                new { cajaId, turnoId, cajeroCajaId },
                tx);
        }

        tx.Commit();
        return new EscenarioS4(
            oficialId, sesOfId, supervisorId, sesSupId, cajeroId, sesCajId,
            credId, pSocId, ctaSocId, ctaGarId, ctaInstId, conTurnoAbierto ? turnoId : null);
    }

    private Guid SembrarGarantiaRealEnCredito(Guid creditoId, Guid propietarioPersonaId)
    {
        using var cn = AbrirConexion();
        var garRealId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO cre_garantia_real(garantia_id,tipo,numero_registro,persona_propietaria_id,descripcion,valor_avaluo,valor_realizacion,fecha_avaluo)
            VALUES(@gid,'A12',@num,@prop,'Vehículo garantía S4',1500000,1200000,'2026-01-10');
            INSERT INTO cre_credito_garantia(credito_id,garantia_id,valor_cubierto,desde,hasta)
            VALUES(@cid,@gid,100000,'2026-11-26',NULL);
            """,
            new { gid = garRealId, num = $"REG-{garRealId:N}"[..16], prop = propietarioPersonaId, cid = creditoId });
        return garRealId;
    }

    private static void InsertarUsuario(
        Microsoft.Data.Sqlite.SqliteConnection cn,
        Microsoft.Data.Sqlite.SqliteTransaction tx,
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
            VALUES(@sesionId,@usuarioId,'2026-11-26T08:00:00.000Z','127.0.0.1','TEST-S4','EXITO',@hash);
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

    private void AprobarSolicitud(Guid solicitudId, Guid supervisorId, Guid sesionSupId)
    {
        using var cn = AbrirConexion();
        SesionDePrueba = sesionSupId;
        try
        {
            cn.Execute(
                "UPDATE aud_solicitud_aprobacion SET estado='APROBADA', aprobador_id=@sup, fecha_resolucion='2026-11-26T15:30:00.000Z' WHERE solicitud_aprobacion_id=@id;",
                new { sup = supervisorId, id = solicitudId });
        }
        finally
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        }
    }

    private void ActualizarParametroVigente(string codigo, long nuevoValor)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo = @codigo AND vigente_hasta IS NULL;
            INSERT INTO reg_parametro_normativo(parametro_id,articulo_id,codigo,valor,unidad,vigente_desde,registrado_en)
            SELECT @newId,articulo_id,codigo,@valor,unidad,'2026-11-26','2026-11-26T00:00:00.000Z'
            FROM reg_parametro_normativo WHERE codigo = @codigo ORDER BY vigente_desde DESC LIMIT 1;
            """,
            new { codigo, valor = nuevoValor, newId = Guid.CreateVersion7() },
            tx);
        tx.Commit();
    }

    private sealed record EscenarioS4(
        Guid OficialId,
        Guid SesionOficialId,
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid CajeroId,
        Guid SesionCajeroId,
        Guid CreditoId,
        Guid PersonaSocioId,
        Guid CuentaSocioId,
        Guid CuentaGaranteId,
        Guid CuentaInstitucionalId,
        Guid? TurnoId);
}
