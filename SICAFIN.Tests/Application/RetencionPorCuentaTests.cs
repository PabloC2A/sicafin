using NSubstitute;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// La cuenta decide si retiene y con qué grupo (la bandera y el grupo de impuesto del producto). Antes la retención era un
/// grupo global buscado por nombre y todas las cuentas retenían igual; ahora cada cuenta retiene lo suyo en la misma
/// corrida. Invariante: saldo = depósitos + interés − retención.
/// </summary>
public sealed class RetencionPorCuentaTests
{
    private static readonly DateOnly Corte = new(2026, 10, 3);

    private static GrupoImpuesto Grupo(string nombre, decimal porcentaje, bool activo = true)
    {
        var grupo = GrupoImpuesto.Crear(nombre);
        grupo.AgregarTramo($"{nombre} {porcentaje}%", porcentaje, new DateOnly(2024, 1, 1), null, "4.1.01.15.05", "2.5.05.10");
        if (!activo)
            grupo.Desactivar();
        return grupo;
    }

    private static CuentaAhorro Cuenta(int n, bool retiene, Guid? grupo, decimal deposito = 1200m)
    {
        var cuenta = CuentaAhorro.Abrir($"AHO-01-{n:D6}", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 12m, new DateOnly(2026, 9, 3),
            retieneImpuesto: retiene, grupoImpuestoId: grupo);
        if (deposito > 0)
            cuenta.Depositar(deposito, cuenta.FechaApertura, "CAJERO1");
        return cuenta;
    }

    private static IGrupoImpuestoRepositorio Grupos(params GrupoImpuesto[] existentes)
    {
        var grupos = Substitute.For<IGrupoImpuestoRepositorio>();
        grupos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(g => g.Id == (Guid)call[0]!));
        return grupos;
    }

    // ---- Resolutor ------------------------------------------------------------------

    [Fact]
    public async Task CuentaQueNoRetiene_NoConsultaGrupos()
    {
        var grupos = Grupos();
        var cuenta = Cuenta(1, retiene: false, grupo: null);

        var r = await new RetencionPorCuenta(grupos).TramoAsync(cuenta, Corte, CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Null(r.Valor);
        await grupos.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CuentaQueRetiene_UsaElTramoVigenteALaFecha()
    {
        // La tarifa cambia el 2027-01-01: el 2026-12-31 rige la vieja, el 2027-01-01 la nueva.
        var grupo = Grupo("RETENCION", 2m);
        grupo.CambiarTarifa("RETENCION 3%", 3m, new DateOnly(2027, 1, 1), new DateOnly(2026, 10, 3));
        var cuenta = Cuenta(1, retiene: true, grupo: grupo.Id);
        var resolutor = new RetencionPorCuenta(Grupos(grupo));

        var antes = await resolutor.TramoAsync(cuenta, new DateOnly(2026, 12, 31), CancellationToken.None);
        var despues = await resolutor.TramoAsync(cuenta, new DateOnly(2027, 1, 1), CancellationToken.None);

        Assert.Equal(2m, antes.Valor!.Porcentaje);
        Assert.Equal(3m, despues.Valor!.Porcentaje);
    }

    [Fact]
    public async Task SinTramoVigenteALaFecha_RechazaEnVezDePagarElInteresBruto()
    {
        var grupo = Grupo("RETENCION", 2m); // rige desde 2024-01-01
        var cuenta = Cuenta(1, retiene: true, grupo: grupo.Id);

        var r = await new RetencionPorCuenta(Grupos(grupo)).TramoAsync(cuenta, new DateOnly(2023, 6, 1), CancellationToken.None);

        // Una cuenta que retiene sin tarifa vigente no puede liquidar interés: pagarlo bruto sería omitir el impuesto.
        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("no tiene tarifa vigente", r.Errores[0].Mensaje);
        Assert.Contains("AHO-01-000001", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task CuentaExonerada_NoNecesitaTarifaVigente()
    {
        var grupo = Grupo("RETENCION", 2m); // rige desde 2024-01-01
        var cuenta = Cuenta(1, retiene: true, grupo: grupo.Id);
        cuenta.ConfigurarRetencion(false);

        var r = await new RetencionPorCuenta(Grupos(grupo)).TramoAsync(cuenta, new DateOnly(2023, 6, 1), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Null(r.Valor);
    }

    [Fact]
    public async Task GrupoInexistente_RechazaEnVezDeOmitirElImpuesto()
    {
        var cuenta = Cuenta(1, retiene: true, grupo: Guid.CreateVersion7());

        var r = await new RetencionPorCuenta(Grupos()).TramoAsync(cuenta, Corte, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("ya no existe", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task GrupoInactivo_Rechaza()
    {
        var grupo = Grupo("RETENCION", 2m, activo: false);
        var cuenta = Cuenta(1, retiene: true, grupo: grupo.Id);

        var r = await new RetencionPorCuenta(Grupos(grupo)).TramoAsync(cuenta, Corte, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("inactivo", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task ElGrupoSeConsultaUnaSolaVezPorCorrida()
    {
        var grupo = Grupo("RETENCION", 2m);
        var grupos = Grupos(grupo);
        var resolutor = new RetencionPorCuenta(grupos);

        for (var i = 1; i <= 5; i++)
            await resolutor.TramoAsync(Cuenta(i, true, grupo.Id), Corte, CancellationToken.None);

        await grupos.Received(1).ObtenerPorIdAsync(grupo.Id, Arg.Any<CancellationToken>());
    }

    // ---- Lote mensual: cada cuenta retiene lo suyo ---------------------------------------

    private static EjecutarInteresMensualHandler HandlerMensual(
        List<CuentaAhorro> activas, IGrupoImpuestoRepositorio grupos, IAsientoRepositorio asientos, IUnitOfWork uow)
    {
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(activas);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Corte);

        return new EjecutarInteresMensualHandler(cuentas, grupos, asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICierreContableRepositorio>(), uow, fecha);
    }

    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    [Fact]
    public async Task LoteMensual_CadaCuentaRetieneSegunSuPropiaConfiguracion()
    {
        var dosPorCiento = Grupo("RETENCION_2", 2m);
        var diezPorCiento = Grupo("RETENCION_10", 10m);

        var a = Cuenta(1, true, dosPorCiento.Id);
        var b = Cuenta(2, true, diezPorCiento.Id);
        var c = Cuenta(3, false, null);
        var d = Cuenta(4, true, dosPorCiento.Id);
        d.ConfigurarRetencion(false); // apagada a nivel de cuenta (DISABLE_AT_ACCOUNT_LEVEL)

        var asientos = ContabilidadPruebas.Asientos();
        var handler = HandlerMensual([a, b, c, d], Grupos(dosPorCiento, diezPorCiento), asientos, Uow());

        var r = await handler.Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(4, r.Valor);

        // 1200 al 12 % desde el 3 de septiembre hasta el corte de septiembre (27 días): 10,65 de interés bruto. Son 27 y no
        // 30 porque el lote corre el 3 de octubre y el abono del periodo de septiembre cierra el 30.
        Assert.Equal(1200m + 10.65m - 0.21m, a.Saldo);   // 2 % de 10,65 = 0,213 → 0,21
        Assert.Equal(1200m + 10.65m - 1.06m, b.Saldo);   // 10 % de 10,65 = 1,065 → 1,06 (empate: HALF_EVEN al par)
        Assert.Equal(1200m + 10.65m, c.Saldo);           // su producto no retiene
        Assert.Equal(1200m + 10.65m, d.Saldo);           // la cuenta quedó exonerada

        foreach (var cuenta in new[] { a, b, c, d })
            AssertSaldoEsDepositosMasInteresMenosRetencion(cuenta);

        int[] retenciones = [1, 1, 0, 0];
        Assert.Equal(retenciones, new[] { a, b, c, d }.Select(x => x.Movimientos.Count(m => m.Tipo == TipoMovimientoAhorro.Retencion)));

        // Solo las dos cuentas que retuvieron generan asiento de retención.
        await asientos.Received(2).AgregarAsync(
            Arg.Is<AsientoContable>(x => x.Origen == "AHORRO_RETENCION"), Arg.Any<CancellationToken>());
        await asientos.Received(4).AgregarAsync(
            Arg.Is<AsientoContable>(x => x.Origen == "AHORRO_INTERES"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoteMensual_CuentaConGrupoQueNoExiste_RechazaElLoteSinGuardar()
    {
        var sana = Cuenta(1, false, null);
        var rota = Cuenta(2, true, Guid.CreateVersion7()); // su grupo ya no existe
        var uow = Uow();

        var r = await HandlerMensual([sana, rota], Grupos(), ContabilidadPruebas.Asientos(), uow)
            .Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("ya no existe", r.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoteMensual_InformaTodasLasCuentasConRetencionInvalida_YNoTocaNinguna()
    {
        var sana = Cuenta(1, false, null);
        var sinGrupo = Cuenta(2, true, Guid.CreateVersion7());            // su grupo ya no existe
        var inactivo = Grupo("INACTIVO", 2m, activo: false);
        var conGrupoInactivo = Cuenta(3, true, inactivo.Id);
        var futuro = GrupoImpuesto.Crear("FUTURO");
        futuro.AgregarTramo("FUTURO 2%", 2m, new DateOnly(2027, 1, 1), null, "4.1.01.15.05", "2.5.05.10");
        var sinTarifa = Cuenta(4, true, futuro.Id);                        // aún no tiene tarifa vigente
        var uow = Uow();

        var r = await HandlerMensual([sana, sinGrupo, conGrupoInactivo, sinTarifa],
                Grupos(inactivo, futuro), ContabilidadPruebas.Asientos(), uow)
            .Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        // El lote se rechaza completo, pero dice cuáles son las tres cuentas a corregir (no solo la primera).
        Assert.False(r.EsExitoso);
        Assert.Equal(3, r.Errores.Count);
        Assert.Contains(r.Errores, e => e.Mensaje.Contains("AHO-01-000002") && e.Mensaje.Contains("ya no existe"));
        Assert.Contains(r.Errores, e => e.Mensaje.Contains("AHO-01-000003") && e.Mensaje.Contains("inactivo"));
        Assert.Contains(r.Errores, e => e.Mensaje.Contains("AHO-01-000004") && e.Mensaje.Contains("no tiene tarifa vigente"));

        // Se valida antes de aplicar: ni siquiera la cuenta sana recibió interés.
        Assert.Equal(1200m, sana.Saldo);
        Assert.DoesNotContain(sana.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Interes);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoteMensual_ConMuchasCuentasInvalidas_ResumeElMensaje()
    {
        var rotas = Enumerable.Range(1, 25).Select(n => Cuenta(n, true, Guid.CreateVersion7())).ToList();

        var r = await HandlerMensual(rotas, Grupos(), ContabilidadPruebas.Asientos(), Uow())
            .Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal(21, r.Errores.Count); // 20 cuentas + el resumen del resto
        Assert.Contains("5 cuentas más", r.Errores[^1].Mensaje);
    }

    [Fact]
    public async Task LoteMensual_CuentaSinInteres_NoSeValidaYNoFrenaElLote()
    {
        // Sin saldo no hay interés ni retención: su grupo roto no es motivo para rechazar el corte de los demás.
        var sinSaldo = Cuenta(1, true, Guid.CreateVersion7(), deposito: 0m);
        var sana = Cuenta(2, false, null);

        var r = await HandlerMensual([sinSaldo, sana], Grupos(), ContabilidadPruebas.Asientos(), Uow())
            .Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(1, r.Valor);
        Assert.Equal(1200m + 10.65m, sana.Saldo);
        Assert.Equal(0m, sinSaldo.Saldo);
    }

    [Fact]
    public async Task LoteMensual_ProductoSinRetencion_NoGeneraMovimientoNiAsientoDeRetencion()
    {
        var cuenta = Cuenta(1, false, null);
        var asientos = ContabilidadPruebas.Asientos();

        var r = await HandlerMensual([cuenta], Grupos(), asientos, Uow())
            .Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.DoesNotContain(cuenta.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Retencion);
        await asientos.DidNotReceive().AgregarAsync(
            Arg.Is<AsientoContable>(x => x.Origen == "AHORRO_RETENCION"), Arg.Any<CancellationToken>());
    }

    // ---- Capitalización suelta y liquidación de plazo fijo ---------------------------------

    [Fact]
    public async Task CapitalizarInteres_UsaLaConfiguracionDeLaCuenta()
    {
        var grupo = Grupo("RETENCION_10", 10m);
        var conRetencion = Cuenta(1, true, grupo.Id);
        var sinRetencion = Cuenta(2, false, null);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(conRetencion.Id, Arg.Any<CancellationToken>()).Returns(conRetencion);
        cuentas.ObtenerPorIdAsync(sinRetencion.Id, Arg.Any<CancellationToken>()).Returns(sinRetencion);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Corte);
        var handler = new CapitalizarInteresConRetencionHandler(cuentas, Grupos(grupo), ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICierreContableRepositorio>(), Uow(), fecha);

        var neto1 = await handler.Handle(new CapitalizarInteresConRetencion(conRetencion.Id, "T"), CancellationToken.None);
        var neto2 = await handler.Handle(new CapitalizarInteresConRetencion(sinRetencion.Id, "T"), CancellationToken.None);

        // Hasta ayer (29 días, 4 de septiembre al 2 de octubre): 11,44 de interés; el 10 % retiene 1,14.
        Assert.Equal(11.44m - 1.14m, neto1.Valor);
        Assert.Equal(11.44m, neto2.Valor);
    }

    [Fact]
    public async Task LiquidarDpf_RetieneSegunLaCuentaYElSaldoFinalLoReflejaExacto()
    {
        var grupo = Grupo("RETENCION_10", 10m);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000072", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 6m, new DateOnly(2025, 1, 1), 360,
            retieneImpuesto: true, grupoImpuestoId: grupo.Id);
        cuenta.Depositar(1000m, cuenta.FechaApertura, "T");

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Transferencia", esEfectivo: false));
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 2, 1));

        var handler = new LiquidarDpfHandler(cuentas, medios,
            Substitute.For<SICAFIN.Domain.Caja.ITurnoCajaRepositorio>(), Grupos(grupo),
            ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>(),
            Substitute.For<ICargoCuentaAhorroRepositorio>(), Uow(), fecha);

        var r = await handler.Handle(new LiquidarDpf(cuenta.Id, Guid.CreateVersion7(), null, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        // 395 días al 6 % (del 1 de enero de 2025 al 31 de enero de 2026, hasta ayer): 1000 × 6 / 100 / 365 × 395 = 64,93;
        // el 10 % retiene 6,49; se liquida 1000 + 64,93 − 6,49 = 1058,44.
        Assert.Equal(1058.44m, r.Valor);
        Assert.Equal(6.49m, cuenta.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.Retencion).Monto);
    }

    [Fact]
    public async Task CapitalizarConRetencion_LaRetencionSeAcreditaEnLaCuentaDelTramo()
    {
        var grupo = Grupo("RETENCION_10", 10m);
        var cuenta = Cuenta(1, true, grupo.Id);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var asientos = ContabilidadPruebas.Asientos();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Corte);
        var handler = new CapitalizarInteresConRetencionHandler(cuentas, Grupos(grupo), asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICierreContableRepositorio>(), Uow(), fecha);

        var r = await handler.Handle(new CapitalizarInteresConRetencion(cuenta.Id, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.EstaBalanceado && a.Partidas.Any(p => p.CuentaCodigo == "2.5.05.10" && p.Haber > 0m)),
            Arg.Any<CancellationToken>());

        // El devengo va aparte; el interés y su retención son una sola operación: los dos asientos comparten grupo.
        var grupos = asientos.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
            .Select(c => (AsientoContable)c.GetArguments()[0]!)
            .Where(a => a.Origen is "AHORRO_INTERES" or "AHORRO_RETENCION")
            .Select(a => a.GrupoTransaccionId)
            .ToList();
        Assert.Equal(2, grupos.Count);
        Assert.NotNull(grupos[0]);
        Assert.Equal(grupos[0], grupos[1]);
    }

    [Fact]
    public async Task CapitalizarConRetencion_SiLaCuentaDelTramoNoExiste_NoGuardaNada()
    {
        // El interés ya se asentó en memoria cuando falla la retención: la unidad de trabajo no se guarda.
        var grupo = Grupo("RETENCION_10", 10m);
        var cuenta = Cuenta(1, true, grupo.Id);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => (string)call[0]! == "2.5.05.10" ? null : CuentaContable.Crear((string)call[0]!, "Cuenta", true));
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Corte);
        var uow = Uow();
        var handler = new CapitalizarInteresConRetencionHandler(cuentas, Grupos(grupo), ContabilidadPruebas.Asientos(),
            plan, ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICierreContableRepositorio>(), uow, fecha);

        var r = await handler.Handle(new CapitalizarInteresConRetencion(cuenta.Id, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    private static void AssertSaldoEsDepositosMasInteresMenosRetencion(CuentaAhorro cuenta)
    {
        decimal Suma(TipoMovimientoAhorro tipo) => cuenta.Movimientos.Where(m => m.Tipo == tipo).Sum(m => m.Monto);

        var esperado = Suma(TipoMovimientoAhorro.Deposito) + Suma(TipoMovimientoAhorro.Interes)
            - Suma(TipoMovimientoAhorro.Retencion);
        Assert.Equal(esperado, cuenta.Saldo);
    }
}
