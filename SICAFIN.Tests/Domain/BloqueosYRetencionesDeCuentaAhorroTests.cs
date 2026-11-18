using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Ahorros.Eventos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Bloqueos y retención de fondos de la cuenta de ahorro. Un bloqueo frena la ventanilla (depósitos o retiros) y no al
/// sistema (interés, cargos, retención de impuesto). Una retención baja lo disponible sin mover el saldo; con gravamen puede
/// superar lo disponible hasta el límite pactado.
/// </summary>
public sealed class BloqueosYRetencionesDeCuentaAhorroTests
{
    private static readonly DateOnly Dia = new(2026, 10, 14);
    private const string Usuario = "GERENTE1";

    private static CuentaAhorro Cuenta(decimal saldo = 1000m, TerminosAhorro? terminos = null)
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000501", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 12m, Dia, terminos: terminos);
        if (saldo > 0)
            cuenta.Depositar(saldo, Dia, "CAJERO1");
        cuenta.LimpiarEventos();
        return cuenta;
    }

    private static TerminosAhorro ConGravamen(decimal limite = 500m) =>
        TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: limite);

    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    // ---- Bloqueos ---------------------------------------------------------------------------------

    [Fact]
    public void BloqueoDeCreditos_FrenaLosDepositosPeroNoLosRetiros()
    {
        var cuenta = Cuenta();

        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Orden judicial", Usuario);

        Assert.Contains("créditos bloqueados (Orden judicial)", Mensaje(() => cuenta.Depositar(10m, Dia, "CAJERO1")));
        cuenta.Retirar(10m, Dia, "CAJERO1");
        Assert.Equal(990m, cuenta.Saldo);
    }

    [Fact]
    public void BloqueoDeDebitos_FrenaLosRetirosPeroNoLosDepositos()
    {
        var cuenta = Cuenta();

        cuenta.Bloquear(AlcanceDeBloqueo.Debitos, "Embargo", Usuario);

        Assert.Contains("débitos bloqueados (Embargo)", Mensaje(() => cuenta.Retirar(10m, Dia, "CAJERO1")));
        cuenta.Depositar(10m, Dia, "CAJERO1");
        Assert.Equal(1010m, cuenta.Saldo);
    }

    [Fact]
    public void BloqueoTotal_FrenaDepositosYRetiros()
    {
        var cuenta = Cuenta();

        cuenta.Bloquear(AlcanceDeBloqueo.Total, "Fallecimiento del titular", Usuario);

        Assert.True(cuenta.EstaBloqueadaTotalmente);
        Assert.Throws<DomainException>(() => cuenta.Depositar(10m, Dia, "CAJERO1"));
        Assert.Throws<DomainException>(() => cuenta.Retirar(10m, Dia, "CAJERO1"));
    }

    [Fact]
    public void ElSistemaNoSeFrena_CargoInteresYRetencionDeImpuestoSiguenSuCurso()
    {
        var cuenta = Cuenta();
        cuenta.Bloquear(AlcanceDeBloqueo.Total, "Embargo", Usuario);

        cuenta.AplicarCargo(2m, Dia, "SISTEMA", "Mantenimiento");
        cuenta.Devengar(Dia.AddDays(5));
        var interes = cuenta.Abonar(Dia.AddDays(5), Dia.AddDays(5), "SISTEMA");
        cuenta.AplicarRetencion(0.01m, Dia.AddDays(5), "SISTEMA");

        Assert.NotNull(interes);
        Assert.Equal(1.64m, interes.Monto);
        Assert.Equal(999.63m, cuenta.Saldo);
    }

    [Fact]
    public void DeshacerUnDeposito_EsUnDebitoYLoFrenaElBloqueoDeDebitos()
    {
        var cuenta = Cuenta(saldo: 0m);
        var deposito = cuenta.Depositar(50m, Dia, "CAJERO1");
        cuenta.Bloquear(AlcanceDeBloqueo.Debitos, "Embargo", Usuario);

        Assert.Contains("débitos bloqueados", Mensaje(() => cuenta.Deshacer(deposito.Id, Dia, "CAJERO1", "Error")));
        Assert.Equal(50m, cuenta.Saldo);
    }

    [Fact]
    public void DeshacerUnRetiro_EsUnCreditoYLoFrenaElBloqueoDeCreditos()
    {
        var cuenta = Cuenta();
        var retiro = cuenta.Retirar(50m, Dia, "CAJERO1");
        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", Usuario);

        Assert.Contains("créditos bloqueados", Mensaje(() => cuenta.Deshacer(retiro.Id, Dia, "CAJERO1", "Error")));
        Assert.Equal(950m, cuenta.Saldo);
    }

    [Theory]
    [InlineData(AlcanceDeBloqueo.Creditos, "ya tiene los créditos bloqueados")]
    [InlineData(AlcanceDeBloqueo.Debitos, "ya tiene los débitos bloqueados")]
    [InlineData(AlcanceDeBloqueo.Total, "ya está bloqueada totalmente")]
    public void BloquearDeNuevoElMismoAlcance_SeRechaza(AlcanceDeBloqueo alcance, string esperado)
    {
        var cuenta = Cuenta();
        cuenta.Bloquear(alcance, "Primero", Usuario);

        Assert.Contains(esperado, Mensaje(() => cuenta.Bloquear(alcance, "Otra vez", Usuario)));
    }

    [Fact]
    public void BloqueoTotalSobreUnoParcial_BloqueaLoQueFaltaYConservaElMotivoOriginal()
    {
        var cuenta = Cuenta();
        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Primer motivo", Usuario);

        cuenta.Bloquear(AlcanceDeBloqueo.Total, "Segundo motivo", Usuario);

        Assert.True(cuenta.EstaBloqueadaTotalmente);
        Assert.Equal("Primer motivo", cuenta.MotivoBloqueoDeCreditos);
        Assert.Equal("Segundo motivo", cuenta.MotivoBloqueoDeDebitos);
    }

    [Fact]
    public void Desbloquear_ExigeQueEseBloqueoExista()
    {
        var cuenta = Cuenta();
        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", Usuario);

        Assert.Contains("no tiene los débitos bloqueados", Mensaje(() => cuenta.Desbloquear(AlcanceDeBloqueo.Debitos, Usuario)));
        Assert.Contains("no está bloqueada totalmente", Mensaje(() => cuenta.Desbloquear(AlcanceDeBloqueo.Total, Usuario)));
        Assert.True(cuenta.BloqueoDeCreditos);
    }

    [Fact]
    public void DesbloquearUnAlcanceDeUnTotal_DejaElOtroPuesto()
    {
        var cuenta = Cuenta();
        cuenta.Bloquear(AlcanceDeBloqueo.Total, "Orden", Usuario);

        cuenta.Desbloquear(AlcanceDeBloqueo.Creditos, Usuario);

        Assert.False(cuenta.BloqueoDeCreditos);
        Assert.Null(cuenta.MotivoBloqueoDeCreditos);
        Assert.True(cuenta.BloqueoDeDebitos);
        cuenta.Depositar(10m, Dia, "CAJERO1");
        Assert.Throws<DomainException>(() => cuenta.Retirar(10m, Dia, "CAJERO1"));
    }

    [Fact]
    public void DesbloquearElTotal_LimpiaAmbosBloqueosYLosMotivos()
    {
        var cuenta = Cuenta();
        cuenta.Bloquear(AlcanceDeBloqueo.Total, "Orden", Usuario);

        cuenta.Desbloquear(AlcanceDeBloqueo.Total, Usuario);

        Assert.False(cuenta.TieneBloqueo);
        Assert.Null(cuenta.MotivoBloqueoDeCreditos);
        Assert.Null(cuenta.MotivoBloqueoDeDebitos);
        cuenta.Retirar(10m, Dia, "CAJERO1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BloquearSinMotivo_SeRechaza(string motivo)
    {
        var cuenta = Cuenta();

        Assert.Contains("motivo", Mensaje(() => cuenta.Bloquear(AlcanceDeBloqueo.Total, motivo, Usuario)));
        Assert.False(cuenta.TieneBloqueo);
    }

    [Fact]
    public void BloquearConMotivoLargo_SeRechaza()
    {
        var cuenta = Cuenta();

        Assert.Contains("100 caracteres",
            Mensaje(() => cuenta.Bloquear(AlcanceDeBloqueo.Total, new string('x', 101), Usuario)));
    }

    [Fact]
    public void AlcanceInexistente_SeRechaza()
    {
        var cuenta = Cuenta();

        Assert.Contains("alcance", Mensaje(() => cuenta.Bloquear((AlcanceDeBloqueo)99, "Motivo", Usuario)));
    }

    [Fact]
    public void UnaSolicitudNoSePuedeBloquear()
    {
        var solicitada = CuentaAhorro.Solicitar("AHO-01-000502", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Dia);

        Assert.Contains("pendiente de aprobación",
            Mensaje(() => solicitada.Bloquear(AlcanceDeBloqueo.Total, "Motivo", Usuario)));
    }

    [Fact]
    public void BloquearYDesbloquear_AnotanSusEventos()
    {
        var cuenta = Cuenta();

        cuenta.Bloquear(AlcanceDeBloqueo.Debitos, "Embargo", Usuario);
        cuenta.Desbloquear(AlcanceDeBloqueo.Debitos, Usuario);

        var bloqueada = Assert.Single(cuenta.Eventos.OfType<CuentaAhorroBloqueada>());
        Assert.Equal(AlcanceDeBloqueo.Debitos, bloqueada.Alcance);
        Assert.Equal("Embargo", bloqueada.Motivo);
        Assert.Single(cuenta.Eventos.OfType<CuentaAhorroDesbloqueada>());
    }

    // ---- Retención de fondos ---------------------------------------------------------------------

    [Fact]
    public void Retener_BajaLoDisponibleSinMoverElSaldo()
    {
        var cuenta = Cuenta();

        cuenta.RetenerFondos(300m, "Garantía de un crédito", gravamen: false, Dia, Usuario);

        Assert.Equal(1000m, cuenta.Saldo);
        Assert.Equal(300m, cuenta.FondosRetenidos);
        Assert.Equal(700m, cuenta.SaldoDisponible);
        Assert.Single(cuenta.Eventos.OfType<FondosDeCuentaRetenidos>());
    }

    [Fact]
    public void ElRetiroNoPuedeUsarLosFondosRetenidos()
    {
        var cuenta = Cuenta();
        cuenta.RetenerFondos(300m, "Garantía", gravamen: false, Dia, Usuario);

        var mensaje = Mensaje(() => cuenta.Retirar(701m, Dia, "CAJERO1"));

        Assert.Contains("Saldo insuficiente", mensaje);
        Assert.Contains($"fondos retenidos {300m.ToString("N2", System.Globalization.CultureInfo.CurrentCulture)}", mensaje);
        cuenta.Retirar(700m, Dia, "CAJERO1");
        Assert.Equal(300m, cuenta.Saldo);
    }

    [Fact]
    public void RetenerMasDeLoDisponibleSinGravamen_SeRechaza()
    {
        var cuenta = Cuenta();
        cuenta.RetenerFondos(600m, "Primera", gravamen: false, Dia, Usuario);

        Assert.Contains($"supera lo disponible ({400m.ToString("N2", System.Globalization.CultureInfo.CurrentCulture)})",
            Mensaje(() => cuenta.RetenerFondos(401m, "Segunda", gravamen: false, Dia, Usuario)));
        Assert.Equal(600m, cuenta.FondosRetenidos);
    }

    [Fact]
    public void LiberarRestauraLoDisponible_YSoloUnaVez()
    {
        var cuenta = Cuenta();
        var retencion = cuenta.RetenerFondos(300m, "Garantía", gravamen: false, Dia, Usuario);

        cuenta.LiberarFondos(retencion.Id, Dia, Usuario);

        Assert.Equal(0m, cuenta.FondosRetenidos);
        Assert.Equal(1000m, cuenta.SaldoDisponible);
        Assert.False(retencion.EstaVigente);
        Assert.Equal(Usuario, retencion.LiberadaPor);
        Assert.Contains("ya fue liberada", Mensaje(() => cuenta.LiberarFondos(retencion.Id, Dia, Usuario)));
    }

    [Fact]
    public void LiberarUnaRetencionAjena_SeRechaza()
    {
        var cuenta = Cuenta();
        var otra = Cuenta();
        var ajena = otra.RetenerFondos(100m, "Otra cuenta", gravamen: false, Dia, Usuario);

        Assert.Contains("no pertenece a esta cuenta", Mensaje(() => cuenta.LiberarFondos(ajena.Id, Dia, Usuario)));
    }

    [Fact]
    public void RetenerSinMotivo_OConMontoInvalido_SeRechaza()
    {
        var cuenta = Cuenta();

        Assert.Contains("motivo", Mensaje(() => cuenta.RetenerFondos(10m, " ", gravamen: false, Dia, Usuario)));
        Assert.Contains("mayor a cero", Mensaje(() => cuenta.RetenerFondos(0m, "Motivo", gravamen: false, Dia, Usuario)));
        Assert.Contains("2 decimales", Mensaje(() => cuenta.RetenerFondos(1.005m, "Motivo", gravamen: false, Dia, Usuario)));
        Assert.Empty(cuenta.Retenciones);
    }

    [Fact]
    public void LaFechaNoPuedeSerAnteriorALaActivacionNiAlUltimoMovimiento()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000503", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 12m, Dia.AddDays(-3));
        cuenta.Depositar(100m, Dia, "CAJERO1");

        Assert.Contains("anterior a la activación",
            Mensaje(() => cuenta.RetenerFondos(10m, "Motivo", gravamen: false, Dia.AddDays(-4), Usuario)));
        Assert.Contains("anterior al último movimiento",
            Mensaje(() => cuenta.RetenerFondos(10m, "Motivo", gravamen: false, Dia.AddDays(-1), Usuario)));
    }

    [Fact]
    public void Gravamen_ExigeQueLaCuentaLoHayaPactado()
    {
        var cuenta = Cuenta();

        Assert.Contains("no pactó gravamen",
            Mensaje(() => cuenta.RetenerFondos(10m, "Garantía", gravamen: true, Dia, Usuario)));
    }

    [Fact]
    public void Gravamen_PuedeSuperarLoDisponible_PeroNoElLimitePactado()
    {
        var cuenta = Cuenta(saldo: 100m, terminos: ConGravamen(limite: 500m));

        cuenta.RetenerFondos(400m, "Garantía de crédito", gravamen: true, Dia, Usuario);

        Assert.Equal(400m, cuenta.FondosRetenidos);
        Assert.Equal(-300m, cuenta.SaldoDisponible);
        Assert.Contains("supera el límite",
            Mensaje(() => cuenta.RetenerFondos(101m, "Otro", gravamen: true, Dia, Usuario)));
        cuenta.RetenerFondos(100m, "Otro", gravamen: true, Dia, Usuario);
    }

    [Fact]
    public void ConFondosRetenidosPorEncimaDelSaldo_NoSePuedeRetirarNiCobrarCargos()
    {
        var cuenta = Cuenta(saldo: 100m, terminos: ConGravamen());
        cuenta.RetenerFondos(300m, "Garantía", gravamen: true, Dia, Usuario);

        Assert.Throws<DomainException>(() => cuenta.Retirar(1m, Dia, "CAJERO1"));
        Assert.Throws<DomainException>(() => cuenta.AplicarCargo(1m, Dia, "SISTEMA", "Mantenimiento"));
    }

    [Fact]
    public void LaRetencionDeImpuestoNoLaFrenanLosFondosRetenidos()
    {
        // Un gravamen no puede detener el abono de interés: la retención sale del interés recién abonado.
        var cuenta = Cuenta(saldo: 100m, terminos: ConGravamen());
        cuenta.RetenerFondos(100m, "Garantía", gravamen: true, Dia, Usuario);

        cuenta.AplicarRetencion(0.50m, Dia, "SISTEMA");

        Assert.Equal(99.50m, cuenta.Saldo);
    }

    [Fact]
    public void DeshacerUnDeposito_NoPuedeDejarFondosRetenidosSinRespaldo()
    {
        var cuenta = Cuenta(saldo: 0m);
        var deposito = cuenta.Depositar(100m, Dia, "CAJERO1");
        cuenta.RetenerFondos(100m, "Garantía", gravamen: false, Dia, Usuario);

        Assert.Contains("Saldo insuficiente", Mensaje(() => cuenta.Deshacer(deposito.Id, Dia, "CAJERO1", "Error")));
    }

    [Fact]
    public void Cerrar_ExigeSinFondosRetenidosNiBloqueos()
    {
        var cuenta = Cuenta(saldo: 0m, terminos: ConGravamen());
        var retencion = cuenta.RetenerFondos(100m, "Garantía", gravamen: true, Dia, Usuario);

        Assert.Contains("fondos retenidos", Mensaje(() => cuenta.Cerrar(Dia, Usuario)));
        cuenta.LiberarFondos(retencion.Id, Dia, Usuario);

        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", Usuario);
        Assert.Contains("está bloqueada", Mensaje(() => cuenta.Cerrar(Dia, Usuario)));
        cuenta.Desbloquear(AlcanceDeBloqueo.Creditos, Usuario);

        cuenta.Cerrar(Dia, Usuario);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
    }
}
