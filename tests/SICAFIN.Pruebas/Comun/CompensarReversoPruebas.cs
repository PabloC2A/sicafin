using System.Security.Cryptography;
using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Supervision;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Comun;

[Trait("Historia", "SCRUM-153")]
public sealed class CompensarReversoPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-153/CA-1")]
    public async Task CompensarDepositoRetiroYTransferencia_InvierteMovimientosYRestauraSaldos()
    {
        var esc = SembrarBase();
        var tipoDep = ObtenerTipoId("DEP_AHO");
        var tipoRet = ObtenerTipoId("RET_AHO");
        var tipoTransf = ObtenerTipoId("TRANSF_AHO");

        // 1) Depósito de 10000 en cuenta A (saldo 5000 -> 15000)
        var txDepOrig = InsertarTransaccionYAsiento(esc, tipoDep, 10000, esc.SocioAId, documentoSoporte: null);
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txDepOrig, "C", 10000, 15000, 2);
        var txDepRev = InsertarTransaccionReversoYAsientoEspejo(esc, txDepOrig, tipoDep, 10000, esc.SocioAId, "Error en depósito");

        // 2) Retiro de 3000 en cuenta A (saldo 15000 -> 12000)
        var txRetOrig = InsertarTransaccionYAsiento(esc, tipoRet, 3000, esc.SocioAId, documentoSoporte: null);
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txRetOrig, "D", 3000, 12000, 3);
        var txRetRev = InsertarTransaccionReversoYAsientoEspejo(esc, txRetOrig, tipoRet, 3000, esc.SocioAId, "Error en retiro");

        // 3) Transferencia de 4000 de cuenta A (12000 -> 8000) a cuenta B (2000 -> 6000)
        var txTrfOrig = InsertarTransaccionYAsiento(esc, tipoTransf, 4000, esc.SocioAId, documentoSoporte: null);
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txTrfOrig, "D", 4000, 8000, 4);
        InsertarMovimientoAhorro(esc.CuentaBId, esc.VersionProductoId, txTrfOrig, "C", 4000, 6000, 2);
        var txTrfRev = InsertarTransaccionReversoYAsientoEspejo(esc, txTrfOrig, tipoTransf, 4000, esc.SocioAId, "Error en transferencia");

        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);

        await using var tx = await uow.Iniciar(TestContext.Current.CancellationToken);

        var resTrf = await compensar.EjecutarEnTransaccion(tx, new(txTrfOrig, txTrfRev, FechaOperativa), TestContext.Current.CancellationToken);
        Assert.True(resTrf.EsExito, resTrf.EsFallo ? resTrf.Error.Mensaje : null);
        Assert.Equal("AHORRO", resTrf.Valor.TipoCompensacion);
        Assert.Equal(2, resTrf.Valor.MovimientosAhorroCompensados);

        var resRet = await compensar.EjecutarEnTransaccion(tx, new(txRetOrig, txRetRev, FechaOperativa), TestContext.Current.CancellationToken);
        Assert.True(resRet.EsExito, resRet.EsFallo ? resRet.Error.Mensaje : null);
        Assert.Equal(1, resRet.Valor.MovimientosAhorroCompensados);

        var resDep = await compensar.EjecutarEnTransaccion(tx, new(txDepOrig, txDepRev, FechaOperativa), TestContext.Current.CancellationToken);
        Assert.True(resDep.EsExito, resDep.EsFallo ? resDep.Error.Mensaje : null);
        Assert.Equal(1, resDep.Valor.MovimientosAhorroCompensados);

        await tx.Confirmar(
            Guid.CreateVersion7(),
            "PRUEBA.COMPENSAR_AHO",
            "tes_transaccion",
            txDepRev.ToString("D"),
            "OK",
            TestContext.Current.CancellationToken);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal(5000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAId }));
        Assert.Equal(2000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaBId }));
        Assert.Equal(4L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_movimiento_ahorro WHERE revierte_movimiento_id IS NOT NULL;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-153/CA-2")]
    public async Task CompensarPagoCredito_RestauraCuotaYDevuelveCreditoCanceladoAVigente()
    {
        var esc = SembrarBase();
        var (creditoId, cuotaId) = SembrarCreditoCanceladoPorPago(esc, out var txPagoOrig);
        var tipoPago = ObtenerTipoId("PAGO_CRE");
        var txPagoRev = InsertarTransaccionReversoYAsientoEspejo(esc, txPagoOrig, tipoPago, 11000, esc.SocioAId, "Error en pago de cuota");

        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);

        await using var tx = await uow.Iniciar(TestContext.Current.CancellationToken);
        var res = await compensar.EjecutarEnTransaccion(tx, new(txPagoOrig, txPagoRev, FechaOperativa), TestContext.Current.CancellationToken);
        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : null);
        Assert.Equal("PAGO_CREDITO", res.Valor.TipoCompensacion);
        Assert.Equal(1, res.Valor.CuotasRestauradas);
        Assert.Equal(creditoId, res.Valor.CreditoRestauradoId);
        Assert.Equal("VIGENTE", res.Valor.EstadoCreditoResultante);

        await tx.Confirmar(
            Guid.CreateVersion7(),
            "PRUEBA.COMPENSAR_CRE",
            "tes_transaccion",
            txPagoRev.ToString("D"),
            "OK",
            TestContext.Current.CancellationToken);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal("VIGENTE", cn.ExecuteScalar<string>("SELECT estado FROM cre_credito WHERE credito_id = @id;", new { id = creditoId }));
        Assert.Equal(10000L, cn.ExecuteScalar<long>("SELECT saldo_capital FROM cre_credito WHERE credito_id = @id;", new { id = creditoId }));
        Assert.Equal("PENDIENTE", cn.ExecuteScalar<string>("SELECT estado FROM cre_cuota_credito WHERE cuota_id = @id;", new { id = cuotaId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT capital_pagado FROM cre_cuota_credito WHERE cuota_id = @id;", new { id = cuotaId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT interes_pagado FROM cre_cuota_credito WHERE cuota_id = @id;", new { id = cuotaId }));
    }

    [Fact]
    public async Task RevertirPagoConAhorro_RestauraAmbosAuxiliaresEnLaMismaTransaccion()
    {
        var esc = SembrarBase();
        var deposito = InsertarTransaccionYAsiento(esc, ObtenerTipoId("DEP_AHO"), 10000, esc.SocioAId, null);
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, deposito, "C", 10000, 15000, 2);
        var (credito, cuota) = SembrarCreditoCanceladoPorPago(esc, out var pago, "TRANSF_AHO");
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, pago, "D", 11000, 4000, 3);
        var reverso = InsertarTransaccionReversoYAsientoEspejo(esc, pago, ObtenerTipoId("TRANSF_AHO"),
            11000, esc.SocioAId, "Reverso de débito autorizado");
        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema",
            SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);
        var ct = TestContext.Current.CancellationToken;
        await using var tx = await uow.Iniciar(ct);
        var resultado = await compensar.EjecutarEnTransaccion(tx, new(pago, reverso, FechaOperativa), ct);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : null);
        Assert.Equal(1, resultado.Valor.MovimientosAhorroCompensados);
        Assert.Equal(1, resultado.Valor.CuotasRestauradas);
        Assert.Equal(credito, resultado.Valor.CreditoRestauradoId);
        var confirmado = await tx.Confirmar(Guid.CreateVersion7(), "PRUEBA.REVERSO", "tes_transaccion", reverso.ToString("D"), "OK", ct);
        Assert.True(confirmado.EsExito);
        using var cn = AbrirConexion();
        Assert.Equal(15000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAId }));
        Assert.Equal(10000L, cn.ExecuteScalar<long>("SELECT saldo_capital FROM cre_credito WHERE credito_id = @credito;", new { credito }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT capital_pagado + interes_pagado FROM cre_cuota_credito WHERE cuota_id = @cuota;", new { cuota }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    [Fact]
    public async Task RevertirPagoMixtoAhorroYEfectivo_RestauraCreditoYAhorroConciliandoFuentes()
    {
        var esc = SembrarBase();
        var deposito = InsertarTransaccionYAsiento(esc, ObtenerTipoId("DEP_AHO"), 10000, esc.SocioAId, null);
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, deposito, "C", 10000, 15000, 2);
        var (credito, cuota) = SembrarCreditoCanceladoPorPago(esc, out var pagoTx, "PAGO_CRE");
        using (var cnSeed = AbrirConexion())
        {
            var pagoId = cnSeed.ExecuteScalar<string>("SELECT pago_id FROM cre_pago_credito WHERE transaccion_id = @tx;", new { tx = pagoTx });
            cnSeed.Execute(
                """
                INSERT INTO cre_pago_fuente (pago_fuente_id, pago_id, tipo_fuente, cuenta_ahorro_id, cuenta_inst_id, referencia, valor)
                VALUES (@f1, @pagoId, 'CUENTA_AHORRO', @cta, NULL, NULL, 7000),
                       (@f2, @pagoId, 'EFECTIVO', NULL, NULL, NULL, 4000);
                """,
                new { f1 = Guid.CreateVersion7(), f2 = Guid.CreateVersion7(), pagoId, cta = esc.CuentaAId });
        }

        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, pagoTx, "D", 7000, 8000, 3);
        var reverso = InsertarTransaccionReversoYAsientoEspejo(esc, pagoTx, ObtenerTipoId("PAGO_CRE"),
            11000, esc.SocioAId, "Reverso de pago mixto");
        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema",
            SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);
        var ct = TestContext.Current.CancellationToken;
        await using var tx = await uow.Iniciar(ct);
        var resultado = await compensar.EjecutarEnTransaccion(tx, new(pagoTx, reverso, FechaOperativa), ct);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : null);
        Assert.Equal(1, resultado.Valor.MovimientosAhorroCompensados);
        Assert.Equal(1, resultado.Valor.CuotasRestauradas);
        var confirmado = await tx.Confirmar(Guid.CreateVersion7(), "PRUEBA.REVERSO.MIXTO", "tes_transaccion", reverso.ToString("D"), "OK", ct);
        Assert.True(confirmado.EsExito);
        using var cn = AbrirConexion();
        Assert.Equal(15000L, cn.ExecuteScalar<long>("SELECT saldo_contable FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = @id;", new { id = esc.CuentaAId }));
        Assert.Equal(10000L, cn.ExecuteScalar<long>("SELECT saldo_capital FROM cre_credito WHERE credito_id = @credito;", new { credito }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT capital_pagado + interes_pagado FROM cre_cuota_credito WHERE cuota_id = @cuota;", new { cuota }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-153/CA-3")]
    public async Task CompensarCobroCargo_DevuelveCargoAPendienteConSaldoAnterior()
    {
        var esc = SembrarBase();
        var cargoId = SembrarCargoPagado(esc, 2500);
        var tipoCargo = ObtenerTipoId("CUOTA_SOCIO");
        var txCargoOrig = InsertarTransaccionYAsiento(esc, tipoCargo, 2500, esc.SocioAId, documentoSoporte: cargoId.ToString("D"));
        var txCargoRev = InsertarTransaccionReversoYAsientoEspejo(esc, txCargoOrig, tipoCargo, 2500, esc.SocioAId, "Error en cobro de cargo");

        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);

        await using var tx = await uow.Iniciar(TestContext.Current.CancellationToken);
        var res = await compensar.EjecutarEnTransaccion(tx, new(txCargoOrig, txCargoRev, FechaOperativa), TestContext.Current.CancellationToken);
        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : null);
        Assert.Equal("CARGO_SOCIO", res.Valor.TipoCompensacion);
        Assert.Equal(cargoId, res.Valor.CargoRestauradoId);
        Assert.Equal(2500L, res.Valor.SaldoCargoResultanteCentavos);

        await tx.Confirmar(
            Guid.CreateVersion7(),
            "PRUEBA.COMPENSAR_CARGO",
            "tes_transaccion",
            txCargoRev.ToString("D"),
            "OK",
            TestContext.Current.CancellationToken);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        Assert.Equal("PENDIENTE", cn.ExecuteScalar<string>("SELECT estado FROM per_cargo_socio WHERE cargo_socio_id = @id;", new { id = cargoId }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT pagado FROM per_cargo_socio WHERE cargo_socio_id = @id;", new { id = cargoId }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-153/CA-4")]
    public async Task CompensarDesembolso_RechazaIndicandoAnulacion()
    {
        var esc = SembrarBase();
        var tipoDesemb = ObtenerTipoId("DESEMB");
        var txDesemb = InsertarTransaccionYAsiento(esc, tipoDesemb, 50000, esc.SocioAId, documentoSoporte: null);

        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);

        await using var tx = await uow.Iniciar(TestContext.Current.CancellationToken);
        var res = await compensar.EjecutarEnTransaccion(tx, new(txDesemb, Guid.CreateVersion7(), FechaOperativa), TestContext.Current.CancellationToken);
        await tx.Deshacer(TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal(CompensarReverso.CodigoDesembolsoRequiereAnulacion, res.Error.Codigo);
        Assert.Contains("anulación", res.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CompensarDepositoAhorro_CuandoViolariaSaldoBloqueado_RechazaConAho004()
    {
        var esc = SembrarBase();
        var tipoDep = ObtenerTipoId("DEP_AHO");
        var txDepOrig = InsertarTransaccionYAsiento(esc, tipoDep, 10_000, esc.SocioAId, documentoSoporte: null);
        InsertarMovimientoAhorro(esc.CuentaAId, esc.VersionProductoId, txDepOrig, "C", 10_000, 15_000, 2);
        var txDepRev = InsertarTransaccionReversoYAsientoEspejo(esc, txDepOrig, tipoDep, 10_000, esc.SocioAId, "Error depósito con bloqueo");

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE aho_cuenta_ahorro SET saldo_bloqueado = 8000 WHERE cuenta_ahorro_id = @id;",
                new { id = esc.CuentaAId });
        }

        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);

        await using var tx = await uow.Iniciar(TestContext.Current.CancellationToken);
        var res = await compensar.EjecutarEnTransaccion(tx, new(txDepOrig, txDepRev, FechaOperativa), TestContext.Current.CancellationToken);
        await tx.Deshacer(TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-AHO-004", res.Error.Codigo);
    }

    [Fact]
    public async Task CompensarPagoCredito_ConPagoPosteriorVigente_RechazaPorOrdenLifo()
    {
        var esc = SembrarBase();
        var (creditoId, _) = SembrarCreditoCanceladoPorPago(esc, out var txPagoOrig);
        var tipoPago = ObtenerTipoId("PAGO_CRE");
        var txPagoPosterior = InsertarTransaccionYAsiento(esc, tipoPago, 1_000, esc.SocioAId, documentoSoporte: null);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            var canalId = cn.ExecuteScalar<Guid>("SELECT canal_id FROM cre_canal_pago LIMIT 1;");
            cn.Execute(
                "INSERT INTO cre_pago_credito (pago_id, transaccion_id, credito_id, canal_id, valor) VALUES (@pid, @tid, @cid, @canal, 1000);",
                new { pid = Guid.CreateVersion7(), tid = txPagoPosterior, cid = creditoId, canal = canalId });
        }

        var txPagoRev = InsertarTransaccionReversoYAsientoEspejo(esc, txPagoOrig, tipoPago, 11_000, esc.SocioAId, "Intento fuera de orden");
        var (uow, compensar) = CrearCompensar();
        using var sesion = SesionActual.Establecer(SesionActual.UsuarioSistemaId, "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);

        await using var tx = await uow.Iniciar(TestContext.Current.CancellationToken);
        var res = await compensar.EjecutarEnTransaccion(tx, new(txPagoOrig, txPagoRev, FechaOperativa), TestContext.Current.CancellationToken);
        await tx.Deshacer(TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal("E-CRE-REVERSO-ORDEN", res.Error.Codigo);
    }

    private (UnidadDeTrabajo Uow, CompensarReverso Compensar) CrearCompensar()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        return (uow, new CompensarReverso(new ReversoOperacionRepositorio(), traductor));
    }

    private Guid ObtenerTipoId(string codigo)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<Guid>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = @codigo LIMIT 1;", new { codigo });
    }

    private EscenarioC5 SembrarBase()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var periodoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var cuentas = cn.Query<Guid>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE movimiento = 1 LIMIT 2;").ToArray();
        var socioA = Guid.CreateVersion7();
        var socioB = Guid.CreateVersion7();
        var cuentaA = Guid.CreateVersion7();
        var cuentaB = Guid.CreateVersion7();
        var productoAhoId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        var instId = Guid.CreateVersion7();
        var ofId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            SELECT @ejercicioId, 2026, 'ABIERTO'
            WHERE NOT EXISTS (SELECT 1 FROM con_ejercicio WHERE anio = 2026);
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            SELECT @periodoId, (SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1), 11, 'ABIERTO'
            WHERE NOT EXISTS (
                SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
                WHERE e.anio = 2026 AND p.mes = 11
            );
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES('PRV-C5','Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-C5','PRV-C5','Quito');
            INSERT OR IGNORE INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-C5','CAN-C5','Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico)
            VALUES(@instId,'1790055555001','Caja C5','AHORRO','SEPS-C5','2020-01-01','ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','c5@prueba.ec');
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            VALUES(@ofId,@instId,'PAR-C5','OF-C5','Av. Central',1);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@cajaId,@ofId,'VENTANILLA',500000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turnoId,@cajaId,@sys,'2026-11-26',100000,100000,'ABIERTO');
            """,
            new { ejercicioId, periodoId, instId, ofId, cajaId, turnoId, sys = SesionActual.UsuarioSistemaId });
        periodoId = cn.ExecuteScalar<Guid>(
            "SELECT p.periodo_contable_id FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id WHERE e.anio = 2026 AND p.mes = 11 LIMIT 1;");

        for (var i = 0; i < 2; i++)
        {
            var pId = Guid.CreateVersion7();
            var sId = i == 0 ? socioA : socioB;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@pId,'N','C',@ident,'Socio','C5','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
                VALUES(@sId,@pId,@num,'2025-01-01','ACTIVO',0);
                """,
                new { pId, sId, ident = $"175100000{i + 1}", num = $"SOC-C5-{i + 1}" });
        }

        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,vigente_desde)
            VALUES(@productoAhoId,'AHORRO','AHO-C5','Ahorro Vista C5','EN_EVALUACION',0,'2026-01-01');
            INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
            VALUES(@productoAhoId,@productoAhoId,'Riesgo','BAJO','Control','2025-01-01');
            UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@productoAhoId WHERE producto_id=@productoAhoId;
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,saldo_minimo)
            VALUES(@versionProductoId,@productoAhoId,'VISTA',1,1,0);
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@cuentaA,@socioA,'CTA-C5-001','V','DA','2026-01-01',5000,0,'ACTIVA');
            INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,saldo_bloqueado,estado)
            VALUES(@cuentaB,@socioB,'CTA-C5-002','V','DA','2026-01-01',2000,0,'ACTIVA');
            """,
            new { productoAhoId, versionProductoId, cuentaA, socioA, cuentaB, socioB });

        var esc = new EscenarioC5(periodoId, turnoId, cuentas[0], cuentas[1], socioA, socioB, cuentaA, cuentaB, versionProductoId);
        var tipoDep = ObtenerTipoId("DEP_AHO");
        var txIniA = InsertarTransaccionYAsiento(esc, tipoDep, 5000, socioA, null);
        InsertarMovimientoAhorro(cuentaA, versionProductoId, txIniA, "C", 5000, 5000, 1, actualizarCuenta: false);
        var txIniB = InsertarTransaccionYAsiento(esc, tipoDep, 2000, socioB, null);
        InsertarMovimientoAhorro(cuentaB, versionProductoId, txIniB, "C", 2000, 2000, 1, actualizarCuenta: false);

        return esc;
    }

    private Guid InsertarTransaccionYAsiento(EscenarioC5 esc, Guid tipoId, long valor, Guid? socioId, string? documentoSoporte)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        var hash = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray()));
        var hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray()));
        var sys = SesionActual.UsuarioSistemaId;

        var afectaEfectivo = cn.ExecuteScalar<long>("SELECT afecta_efectivo FROM tes_tipo_transaccion WHERE tipo_id = @tipoId;", new { tipoId }) != 0;
        var turnoId = afectaEfectivo ? esc.TurnoId : (Guid?)null;

        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
            VALUES(@asientoId,@num,@periodoId,'2026-11-26','DIARIO','AUTOMATICO','Asiento C5',@valor,@valor,'BORRADOR',@sys,@hashAsiento);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber,referencia)
            VALUES(@d1,@asientoId,@c1,@socioId,@valor,0,@doc);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber,referencia)
            VALUES(@d2,@asientoId,@c2,@socioId,0,@valor,@doc);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asientoId;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,documento_soporte,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@txId,@comp,@turnoId,@tipoId,@socioId,@doc,'2026-11-26','2026-11-26T12:00:00.000Z',@valor,'V',@sys,@asientoId,@hash);
            """,
            new
            {
                asientoId,
                num = $"ASI-C5-{asientoId:N}",
                periodoId = esc.PeriodoId,
                valor,
                sys,
                hashAsiento,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                c1 = esc.CuentaDebeId,
                c2 = esc.CuentaHaberId,
                socioId,
                doc = documentoSoporte,
                txId,
                comp = $"CMP-C5-{txId:N}",
                turnoId,
                tipoId,
                hash,
            });
        return txId;
    }

    private Guid InsertarTransaccionReversoYAsientoEspejo(EscenarioC5 esc, Guid txOriginalId, Guid tipoId, long valor, Guid? socioId, string motivo)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var asientoOrigId = cn.ExecuteScalar<Guid>("SELECT asiento_id FROM tes_transaccion WHERE transaccion_id = @txOriginalId;", new { txOriginalId });
        var asientoRevId = Guid.CreateVersion7();
        var txRevId = Guid.CreateVersion7();
        var hash = Convert.ToHexStringLower(SHA256.HashData(txRevId.ToByteArray()));
        var hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoRevId.ToByteArray()));
        var sys = SesionActual.UsuarioSistemaId;

        var afectaEfectivo = cn.ExecuteScalar<long>("SELECT afecta_efectivo FROM tes_tipo_transaccion WHERE tipo_id = @tipoId;", new { tipoId }) != 0;
        var turnoId = afectaEfectivo ? esc.TurnoId : (Guid?)null;

        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,revierte_asiento_id,motivo_reverso,elaborado_por,hash_registro)
            VALUES(@asientoRevId,@num,@periodoId,'2026-11-26','REVERSO','AUTOMATICO','Reverso C5',@valor,@valor,'BORRADOR',@asientoOrigId,@motivo,@sys,@hashAsiento);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber,referencia)
            VALUES(@d1,@asientoRevId,@c1,@socioId,0,@valor,NULL);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,socio_id,debe,haber,referencia)
            VALUES(@d2,@asientoRevId,@c2,@socioId,@valor,0,NULL);
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @asientoRevId;
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,reversa_de_id,motivo_reverso,registrado_por,asiento_id,hash_registro)
            VALUES(@txRevId,@comp,@turnoId,@tipoId,@socioId,'2026-11-26','2026-11-26T12:05:00.000Z',@valor,'V',@txOriginalId,@motivo,@sys,@asientoRevId,@hash);
            """,
            new
            {
                asientoRevId,
                num = $"ASI-REV-{asientoRevId:N}",
                periodoId = esc.PeriodoId,
                valor,
                asientoOrigId,
                motivo,
                sys,
                hashAsiento,
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                c1 = esc.CuentaDebeId,
                c2 = esc.CuentaHaberId,
                socioId,
                txRevId,
                comp = $"CMP-REV-{txRevId:N}",
                turnoId,
                tipoId,
                txOriginalId,
                hash,
            });
        return txRevId;
    }

    private void InsertarMovimientoAhorro(
        Guid cuentaId,
        Guid versionProductoId,
        Guid txId,
        string naturaleza,
        long valor,
        long saldoResultante,
        long secuencia,
        bool actualizarCuenta = true)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        cn.Execute(
            """
            INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuentaId, @versionProductoId) ON CONFLICT(cuenta_ahorro_id) DO NOTHING;
            INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,version_producto_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
            VALUES(@movId,@txId,@cuentaId,@versionProductoId,@naturaleza,@valor,@saldoResultante,'2026-11-26',@secuencia);
            """,
            new { movId = Guid.CreateVersion7(), txId, cuentaId, versionProductoId, naturaleza, valor, saldoResultante, secuencia });

        if (actualizarCuenta)
        {
            var delta = naturaleza == "C" ? valor : -valor;
            cn.Execute(
                "UPDATE aho_cuenta_ahorro SET saldo_contable = saldo_contable + @delta WHERE cuenta_ahorro_id = @cuentaId;",
                new { delta, cuentaId });
        }
    }

    private (Guid CreditoId, Guid CuotaId) SembrarCreditoCanceladoPorPago(EscenarioC5 esc, out Guid txPagoId, string codigo = "PAGO_CRE")
    {
        var tipoPago = ObtenerTipoId(codigo);
        txPagoId = InsertarTransaccionYAsiento(esc, tipoPago, 11000, esc.SocioAId, null);

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var orgId = Guid.CreateVersion7();
        var sesId = Guid.CreateVersion7();
        var resId = Guid.CreateVersion7();
        var manId = Guid.CreateVersion7();
        var verId = Guid.CreateVersion7();
        var prodId = Guid.CreateVersion7();
        var solId = Guid.CreateVersion7();
        var credId = Guid.CreateVersion7();
        var cuotaId = Guid.CreateVersion7();
        var pagoId = Guid.CreateVersion7();
        var segId = cn.ExecuteScalar<Guid>("SELECT segmento_id FROM cre_segmento_credito WHERE codigo = 'CONSUMO' LIMIT 1;");
        var canalId = cn.ExecuteScalar<Guid>("SELECT canal_id FROM cre_canal_pago LIMIT 1;");

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES('PRV-C5','Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-C5','PRV-C5','Quito');
            INSERT OR IGNORE INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-C5','CAN-C5','Centro','URBANA');
            INSERT INTO gob_organo(organo_id,tipo,es_unipersonal,modalidad_asamblea) VALUES(@orgId,'DIRECTIVO',0,'SOCIOS');
            INSERT INTO gob_sesion(sesion_id,organo_id,clase,modalidad,inicio,socios_habilitados,presentes,quorum,convocatoria_numero)
            VALUES(@sesId,@orgId,'ORDINARIA','PRESENCIAL','2026-01-05T10:00:00.000Z',5,5,1,1);
            INSERT INTO gob_resolucion_organo(resolucion_id,sesion_id,numero,materia,texto,votos_favor,votos_contra,abstenciones,voto_secreto)
            VALUES(@resId,@sesId,'RES-C5-01','CREDITO','Aprobación C5',5,0,0,0);
            INSERT INTO pla_manual_interno(manual_id,tipo) VALUES(@manId,'CREDITO');
            INSERT INTO pla_version_manual(version_manual_id,manual_id,version,resolucion_aprobacion_id,vigente_desde)
            VALUES(@verId,@manId,1,@resId,'2026-01-05');
            INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,monto_minimo_apertura,vigente_desde)
            VALUES(@prodId,'CREDITO','CRE-C5','Crédito C5','EN_EVALUACION',0,'2026-01-01');
            INSERT INTO cre_producto_credito(producto_id,segmento_id,nombre,metodo,tasa_nominal_anual,monto_maximo,plazo_max_meses,pct_encaje,garantes_requeridos)
            VALUES(@prodId,@segId,'Consumo C5','FRANCES',12000000,1000000,36,0,0);
            INSERT INTO cre_solicitud_credito(solicitud_id,socio_id,producto_id,version_manual_id,monto,plazo_meses,destino,capacidad_pago,pct_sobre_activos,socio_es_dignatario,estado)
            VALUES(@solId,@socioId,@prodId,@verId,10000,1,'Consumo',50000,100000,0,'APROBADA');
            INSERT INTO cre_credito(credito_id,numero_operacion,solicitud_id,socio_id,producto_id,monto,numero_cuotas,periodicidad_pago,tipo_origen,origen_operacion,tipo_operacion,destino_financiero,actividad_destino,parroquia_destino_id,fecha_concesion,fecha_vencimiento,tasa_nominal_anual,tasa_efectiva_anual,fecha_desembolso,tasa_maxima_aplicada,saldo_capital,estado_cartera,estado)
            VALUES(@credId,'OP-C5-001',@solId,@socioId,@prodId,10000,1,'MENSUAL','NUEVA','PROPIO','CREDITO','CONSUMO','GENERAL','PAR-C5','2026-11-01','2026-12-01',12000000,12680000,'2026-11-01',16770000,0,'POR_VENCER','CANCELADO');
            INSERT INTO cre_cuota_credito(cuota_id,credito_id,numero,vencimiento,capital,interes,capital_pagado,interes_pagado,estado)
            VALUES(@cuotaId,@credId,1,'2026-12-01',10000,1000,10000,1000,'PAGADA');
            INSERT INTO cre_pago_credito(pago_id,transaccion_id,credito_id,canal_id,valor)
            VALUES(@pagoId,@txPagoId,@credId,@canalId,11000);
            INSERT INTO cre_pago_detalle(pago_detalle_id,pago_id,cuota_id,componente,valor)
            VALUES(@pd1,@pagoId,@cuotaId,'CAPITAL',10000);
            INSERT INTO cre_pago_detalle(pago_detalle_id,pago_id,cuota_id,componente,valor)
            VALUES(@pd2,@pagoId,@cuotaId,'INTERES',1000);
            """,
            new
            {
                orgId,
                sesId,
                resId,
                manId,
                verId,
                prodId,
                segId,
                solId,
                socioId = esc.SocioAId,
                credId,
                cuotaId,
                pagoId,
                txPagoId,
                canalId,
                pd1 = Guid.CreateVersion7(),
                pd2 = Guid.CreateVersion7(),
            });

        return (credId, cuotaId);
    }

    private Guid SembrarCargoPagado(EscenarioC5 esc, long valor)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var conceptoId = Guid.CreateVersion7();
        var cargoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_concepto_cargo(concepto_id,codigo,tipo_valor,valor,vigente_desde)
            VALUES(@conceptoId,'CUOTA_MENSUAL','FIJO',@valor,'2026-01-01');
            INSERT INTO per_cargo_socio(cargo_socio_id,socio_id,concepto_id,fecha,valor,pagado,estado)
            VALUES(@cargoId,@socioId,@conceptoId,'2026-11-01',@valor,@valor,'PAGADO');
            """,
            new { conceptoId, cargoId, socioId = esc.SocioAId, valor });
        return cargoId;
    }

    private sealed record EscenarioC5(
        Guid PeriodoId,
        Guid TurnoId,
        Guid CuentaDebeId,
        Guid CuentaHaberId,
        Guid SocioAId,
        Guid SocioBId,
        Guid CuentaAId,
        Guid CuentaBId,
        Guid VersionProductoId);
}
