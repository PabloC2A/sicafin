using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Ahorros.Eventos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Ciclo de vida de la cuenta de ahorro (<c>SavingsAccount.approveApplication</c>, <c>rejectApplication</c>,
/// <c>applicantWithdrawsFromApplication</c>, <c>undoApplicationApproval</c>, <c>activate</c> y <c>close</c>): qué estado
/// admite cada transición, con qué fechas y qué deja anotado.
/// </summary>
public sealed class CuentaAhorroCicloDeVidaTests
{
    private static readonly DateOnly Solicitud = new(2026, 3, 10);
    private static readonly DateOnly Aprobacion = new(2026, 3, 11);
    private static readonly DateOnly Activacion = new(2026, 3, 12);

    private static CuentaAhorro Solicitada(TerminosAhorro? terminos = null, int? plazoDias = null) =>
        CuentaAhorro.Solicitar("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            2.5m, Solicitud, plazoDias: plazoDias, terminos: terminos);

    private static CuentaAhorro Aprobada(TerminosAhorro? terminos = null, int? plazoDias = null)
    {
        var cuenta = Solicitada(terminos, plazoDias);
        cuenta.Aprobar(Aprobacion, "SUPERVISOR");
        return cuenta;
    }

    private static CuentaAhorro Activa(TerminosAhorro? terminos = null, int? plazoDias = null)
    {
        var cuenta = Aprobada(terminos, plazoDias);
        cuenta.Activar(Activacion, "CAJERO1");
        return cuenta;
    }

    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    // ---- Solicitud ------------------------------------------------------------------------------

    [Fact]
    public void Solicitar_NaceEnPendienteSinSaldoNiMovimientos_YAvisaDeLaSolicitud()
    {
        var cuenta = Solicitada();

        Assert.Equal(EstadoCuentaAhorro.PendienteAprobacion, cuenta.Estado);
        Assert.Equal(0m, cuenta.Saldo);
        Assert.Empty(cuenta.Movimientos);
        Assert.Equal(Solicitud, cuenta.FechaSolicitud);
        Assert.Null(cuenta.FechaAprobacion);
        Assert.IsType<CuentaAhorroSolicitada>(Assert.Single(cuenta.Eventos));
    }

    [Fact]
    public void Solicitar_ConservaLaFotoDeLosTerminosSinCompartirLaInstancia()
    {
        var terminos = TerminosAhorro.Crear(abono: PeriodoAbono.Anual, saldoMinimoApertura: 40m);

        var cuenta = Solicitada(terminos);

        Assert.Equal(terminos, cuenta.Terminos);
        Assert.NotSame(terminos, cuenta.Terminos);
    }

    [Fact]
    public void LaCuentaPendiente_NoOpera_YDiceElPorQue()
    {
        var cuenta = Solicitada();

        Assert.Contains("pendiente de aprobación",
            Mensaje(() => cuenta.Depositar(10m, "CAJERO1", fechaValor: Solicitud)));
        Assert.Contains("pendiente de aprobación", Mensaje(() => cuenta.AplicarCargo(1m, "CAJERO1")));
        Assert.Contains("pendiente de aprobación", Mensaje(() => cuenta.ConfigurarRetencion(false)));
        Assert.Contains("pendiente de aprobación", Mensaje(() => cuenta.Cerrar(Solicitud, "CAJERO1")));
    }

    // ---- Aprobación -----------------------------------------------------------------------------

    [Fact]
    public void Aprobar_DejaLaFechaYQuienAprobo()
    {
        var cuenta = Solicitada();

        cuenta.Aprobar(Aprobacion, "  SUPERVISOR  ");

        Assert.Equal(EstadoCuentaAhorro.Aprobada, cuenta.Estado);
        Assert.Equal(Aprobacion, cuenta.FechaAprobacion);
        Assert.Equal("SUPERVISOR", cuenta.AprobadaPor);
        Assert.Contains(cuenta.Eventos, e => e is CuentaAhorroAprobada);
    }

    [Fact]
    public void Aprobar_ElMismoDiaDeLaSolicitud_Vale_PeroNoAntes()
    {
        Solicitada().Aprobar(Solicitud, "SUPERVISOR");

        var ex = Mensaje(() => Solicitada().Aprobar(Solicitud.AddDays(-1), "SUPERVISOR"));

        Assert.Contains("anterior a la de la solicitud", ex);
    }

    [Fact]
    public void Aprobar_SinUsuario_Lanza()
    {
        Assert.Contains("usuario", Mensaje(() => Solicitada().Aprobar(Aprobacion, "  ")));
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.Aprobada)]
    [InlineData(EstadoCuentaAhorro.Activa)]
    [InlineData(EstadoCuentaAhorro.Cerrada)]
    [InlineData(EstadoCuentaAhorro.Rechazada)]
    [InlineData(EstadoCuentaAhorro.Desistida)]
    public void Aprobar_SoloLaPendiente(EstadoCuentaAhorro estado)
    {
        var cuenta = EnEstado(estado);

        var ex = Mensaje(() => cuenta.Aprobar(Activacion.AddDays(5), "SUPERVISOR"));

        Assert.Contains("pendiente de aprobación", ex);
    }

    // ---- Deshacer la aprobación ----------------------------------------------------------------

    [Fact]
    public void DeshacerAprobacion_VuelveAPendienteYBorraLaAprobacion()
    {
        var cuenta = Aprobada();

        cuenta.DeshacerAprobacion("SUPERVISOR");

        Assert.Equal(EstadoCuentaAhorro.PendienteAprobacion, cuenta.Estado);
        Assert.Null(cuenta.FechaAprobacion);
        Assert.Null(cuenta.AprobadaPor);
        cuenta.Aprobar(Aprobacion, "OTRO");
        Assert.Equal("OTRO", cuenta.AprobadaPor);
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.PendienteAprobacion)]
    [InlineData(EstadoCuentaAhorro.Activa)]
    [InlineData(EstadoCuentaAhorro.Cerrada)]
    [InlineData(EstadoCuentaAhorro.Rechazada)]
    [InlineData(EstadoCuentaAhorro.Desistida)]
    public void DeshacerAprobacion_SoloLaAprobada(EstadoCuentaAhorro estado)
    {
        var cuenta = EnEstado(estado);

        Assert.Contains("aprobada", Mensaje(() => cuenta.DeshacerAprobacion("SUPERVISOR")));
    }

    // ---- Rechazo y desistimiento ---------------------------------------------------------------

    [Fact]
    public void Rechazar_CierraLaSolicitudConSuMotivoYFecha()
    {
        var cuenta = Solicitada();

        cuenta.Rechazar(Aprobacion, "SUPERVISOR", "  Documentos incompletos ");

        Assert.Equal(EstadoCuentaAhorro.Rechazada, cuenta.Estado);
        Assert.Equal(Aprobacion, cuenta.FechaCierre);
        Assert.Equal("SUPERVISOR", cuenta.CerradaPor);
        Assert.Equal("Documentos incompletos", cuenta.MotivoCierre);
        Assert.Contains(cuenta.Eventos, e => e is CuentaAhorroRechazada { Motivo: "Documentos incompletos" });
    }

    [Fact]
    public void RetirarSolicitud_QuedaDesistidaConSuMotivo()
    {
        var cuenta = Solicitada();

        cuenta.RetirarSolicitud(Aprobacion, "CAJERO1", "El socio ya no la quiere");

        Assert.Equal(EstadoCuentaAhorro.Desistida, cuenta.Estado);
        Assert.Equal("El socio ya no la quiere", cuenta.MotivoCierre);
        Assert.Contains(cuenta.Eventos, e => e is CuentaAhorroSolicitudRetirada);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RechazarYRetirar_ExigenMotivo(string? motivo)
    {
        Assert.Contains("motivo", Mensaje(() => Solicitada().Rechazar(Aprobacion, "SUPERVISOR", motivo!)));
        Assert.Contains("motivo", Mensaje(() => Solicitada().RetirarSolicitud(Aprobacion, "CAJERO1", motivo!)));
    }

    [Fact]
    public void RechazarYRetirar_NoPuedenFecharseAntesDeLaSolicitud()
    {
        Assert.Contains("anterior a la de la solicitud",
            Mensaje(() => Solicitada().Rechazar(Solicitud.AddDays(-1), "SUPERVISOR", "Motivo")));
        Assert.Contains("anterior a la de la solicitud",
            Mensaje(() => Solicitada().RetirarSolicitud(Solicitud.AddDays(-1), "CAJERO1", "Motivo")));
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.Aprobada)]
    [InlineData(EstadoCuentaAhorro.Activa)]
    [InlineData(EstadoCuentaAhorro.Cerrada)]
    [InlineData(EstadoCuentaAhorro.Rechazada)]
    [InlineData(EstadoCuentaAhorro.Desistida)]
    public void RechazarYRetirar_SoloLaPendiente(EstadoCuentaAhorro estado)
    {
        var cuenta = EnEstado(estado);

        Assert.Contains("pendiente de aprobación",
            Mensaje(() => cuenta.Rechazar(Activacion.AddDays(5), "SUPERVISOR", "Motivo")));
        Assert.Contains("pendiente de aprobación",
            Mensaje(() => cuenta.RetirarSolicitud(Activacion.AddDays(5), "CAJERO1", "Motivo")));
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.Rechazada)]
    [InlineData(EstadoCuentaAhorro.Desistida)]
    public void LaSolicitudTerminada_NoVuelveASerAprobadaNiActivada(EstadoCuentaAhorro estado)
    {
        var cuenta = EnEstado(estado);

        Assert.Throws<DomainException>(() => cuenta.Aprobar(Activacion.AddDays(5), "SUPERVISOR"));
        Assert.Throws<DomainException>(() => cuenta.Activar(Activacion.AddDays(5), "CAJERO1"));
        Assert.Throws<DomainException>(() => cuenta.DeshacerAprobacion("SUPERVISOR"));
        Assert.False(cuenta.EstaVigente);
    }

    // ---- Activación ----------------------------------------------------------------------------

    [Fact]
    public void Activar_PoneLaCuentaEnMarchaDesdeSuFecha()
    {
        var cuenta = Aprobada();

        cuenta.Activar(Activacion, "CAJERO1");

        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
        Assert.Equal(Activacion, cuenta.FechaApertura);
        Assert.Equal(Activacion, cuenta.FechaUltimoInteres);
        Assert.Equal("CAJERO1", cuenta.ActivadaPor);
        Assert.Contains(cuenta.Eventos, e => e is CuentaAhorroAbierta);
        cuenta.Depositar(50m, "CAJERO1", fechaValor: Activacion);
        Assert.Equal(50m, cuenta.Saldo);
    }

    [Fact]
    public void Activar_NoPuedeSerAnteriorALaAprobacion()
    {
        var cuenta = Aprobada();

        Assert.Contains("anterior a la de la aprobación",
            Mensaje(() => cuenta.Activar(Aprobacion.AddDays(-1), "CAJERO1")));
        Assert.Equal(EstadoCuentaAhorro.Aprobada, cuenta.Estado);
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.PendienteAprobacion)]
    [InlineData(EstadoCuentaAhorro.Activa)]
    [InlineData(EstadoCuentaAhorro.Cerrada)]
    [InlineData(EstadoCuentaAhorro.Rechazada)]
    [InlineData(EstadoCuentaAhorro.Desistida)]
    public void Activar_SoloLaAprobada(EstadoCuentaAhorro estado)
    {
        var cuenta = EnEstado(estado);

        Assert.Contains("aprobada", Mensaje(() => cuenta.Activar(Activacion.AddDays(5), "CAJERO1")));
        Assert.Contains("aprobada", Mensaje(() => cuenta.ExigirActivable(Activacion.AddDays(5))));
    }

    [Fact]
    public void ExigirActivable_NoCambiaNada()
    {
        var cuenta = Aprobada();

        cuenta.ExigirActivable(Activacion);

        Assert.Equal(EstadoCuentaAhorro.Aprobada, cuenta.Estado);
        Assert.Null(cuenta.ActivadaPor);
    }

    [Fact]
    public void Activar_DeUnDeposito_FijaElVencimientoDesdeLaActivacionYNoDesdeLaSolicitud()
    {
        var cuenta = Aprobada(plazoDias: 90);

        cuenta.Activar(Activacion, "CAJERO1");

        Assert.Equal(Activacion.AddDays(90), cuenta.FechaVencimiento);
        Assert.True(cuenta.EsPlazoFijo);
    }

    [Theory]
    [InlineData(10, UnidadBloqueo.Dias, "2026-03-22")]
    [InlineData(2, UnidadBloqueo.Semanas, "2026-03-26")]
    [InlineData(6, UnidadBloqueo.Meses, "2026-09-12")]
    [InlineData(1, UnidadBloqueo.Anios, "2027-03-12")]
    public void Activar_FijaElBloqueoDeRetirosDesdeLaActivacion(int frecuencia, UnidadBloqueo unidad, string hasta)
    {
        var terminos = TerminosAhorro.Crear(bloqueoFrecuencia: frecuencia, bloqueoUnidad: unidad);
        var cuenta = Aprobada(terminos);
        Assert.Null(cuenta.BloqueadaHasta);

        cuenta.Activar(Activacion, "CAJERO1");

        Assert.Equal(DateOnly.Parse(hasta, System.Globalization.CultureInfo.InvariantCulture), cuenta.BloqueadaHasta);
    }

    [Fact]
    public void ElBloqueoDePlazo_ImpideRetirarAntesPeroNoDepositar()
    {
        var cuenta = Activa(TerminosAhorro.Crear(bloqueoFrecuencia: 10, bloqueoUnidad: UnidadBloqueo.Dias));
        cuenta.Depositar(100m, "CAJERO1", fechaValor: Activacion);

        var antes = Mensaje(() => cuenta.Retirar(10m, "CAJERO1", fechaValor: Activacion.AddDays(9),
            fechaHoy: Activacion.AddDays(9)));
        cuenta.Retirar(10m, "CAJERO1", fechaValor: Activacion.AddDays(10), fechaHoy: Activacion.AddDays(10));

        Assert.Contains("no admite retiros hasta el 22/03/2026", antes);
        Assert.Equal(90m, cuenta.Saldo);
    }

    [Fact]
    public void SinBloqueo_ElRetiroNoTieneFechaMinima()
    {
        var cuenta = Activa();
        cuenta.Depositar(100m, "CAJERO1", fechaValor: Activacion);

        cuenta.Retirar(10m, "CAJERO1", fechaValor: Activacion, fechaHoy: Activacion);

        Assert.Null(cuenta.BloqueadaHasta);
        Assert.Equal(90m, cuenta.Saldo);
    }

    // ---- Abrir en un solo paso (la ventanilla) ------------------------------------------------

    [Fact]
    public void Abrir_SolicitaApruebaYActivaElMismoDia()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2.5m, Solicitud, usuarioId: "CAJERO1");

        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
        Assert.Equal(Solicitud, cuenta.FechaSolicitud);
        Assert.Equal(Solicitud, cuenta.FechaAprobacion);
        Assert.Equal(Solicitud, cuenta.FechaApertura);
        Assert.Equal("CAJERO1", cuenta.AprobadaPor);
        Assert.Equal("CAJERO1", cuenta.ActivadaPor);
        Assert.IsType<CuentaAhorroAbierta>(Assert.Single(cuenta.Eventos));
    }

    [Fact]
    public void Abrir_ConBloqueoDePlazo_LoFijaDesdeLaApertura()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2.5m, Solicitud,
            terminos: TerminosAhorro.Crear(bloqueoFrecuencia: 1, bloqueoUnidad: UnidadBloqueo.Meses));

        Assert.Equal(new DateOnly(2026, 4, 10), cuenta.BloqueadaHasta);
    }

    // ---- Cierre --------------------------------------------------------------------------------

    [Fact]
    public void Cerrar_DejaLaFechaQuienYElMotivo()
    {
        var cuenta = Activa();
        cuenta.Depositar(30m, "CAJERO1", fechaValor: Activacion);
        cuenta.Retirar(30m, "CAJERO1", fechaValor: Activacion.AddDays(2), fechaHoy: Activacion.AddDays(2));

        cuenta.Cerrar(Activacion.AddDays(3), "CAJERO1", "  El socio se mudó ");

        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.Equal(Activacion.AddDays(3), cuenta.FechaCierre);
        Assert.Equal("CAJERO1", cuenta.CerradaPor);
        Assert.Equal("El socio se mudó", cuenta.MotivoCierre);
        Assert.Contains(cuenta.Eventos, e => e is CuentaAhorroCerrada);
        Assert.False(cuenta.EstaVigente);
    }

    [Fact]
    public void Cerrar_NoPuedeSerAnteriorALaActivacion()
    {
        var cuenta = Activa();

        Assert.Contains("anterior a la activación", Mensaje(() => cuenta.Cerrar(Activacion.AddDays(-1), "CAJERO1")));
    }

    [Fact]
    public void Cerrar_NoPuedeSerAnteriorAlUltimoMovimiento()
    {
        var cuenta = Activa();
        cuenta.Depositar(30m, "CAJERO1", fechaValor: Activacion.AddDays(4));
        cuenta.Retirar(30m, "CAJERO1", fechaValor: Activacion.AddDays(5), fechaHoy: Activacion.AddDays(5));

        Assert.Contains("anterior al último movimiento",
            Mensaje(() => cuenta.Cerrar(Activacion.AddDays(2), "CAJERO1")));
        cuenta.Cerrar(Activacion.AddDays(5), "CAJERO1");
    }

    [Fact]
    public void Cerrar_ConSaldo_NoCierra()
    {
        var cuenta = Activa();
        cuenta.Depositar(30m, "CAJERO1", fechaValor: Activacion);

        Assert.Contains("tiene saldo", Mensaje(() => cuenta.Cerrar(Activacion, "CAJERO1")));
        Assert.Equal(EstadoCuentaAhorro.Activa, cuenta.Estado);
    }

    [Fact]
    public void Cerrar_SinMotivo_Vale()
    {
        var cuenta = Activa();

        cuenta.Cerrar(Activacion, "CAJERO1");

        Assert.Null(cuenta.MotivoCierre);
    }

    // ---- Vigencia y mensajes -------------------------------------------------------------------

    [Theory]
    [InlineData(EstadoCuentaAhorro.PendienteAprobacion, true)]
    [InlineData(EstadoCuentaAhorro.Aprobada, true)]
    [InlineData(EstadoCuentaAhorro.Activa, true)]
    [InlineData(EstadoCuentaAhorro.Cerrada, false)]
    [InlineData(EstadoCuentaAhorro.Rechazada, false)]
    [InlineData(EstadoCuentaAhorro.Desistida, false)]
    public void EstaVigente_SoloLaSolicitudVivaOLaCuentaActiva(EstadoCuentaAhorro estado, bool vigente)
    {
        Assert.Equal(vigente, EnEstado(estado).EstaVigente);
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.PendienteAprobacion, "pendiente de aprobación")]
    [InlineData(EstadoCuentaAhorro.Aprobada, "aún no se activa")]
    [InlineData(EstadoCuentaAhorro.Cerrada, "está cerrada")]
    [InlineData(EstadoCuentaAhorro.Rechazada, "fue rechazada")]
    [InlineData(EstadoCuentaAhorro.Desistida, "fue retirada")]
    public void MotivoNoOpera_DiceElEstadoDeLaCuenta(EstadoCuentaAhorro estado, string fragmento)
    {
        Assert.Contains(fragmento, EnEstado(estado).MotivoNoOpera);
    }

    [Fact]
    public void MotivoNoOpera_DeLaCuentaActiva_EsVacio()
    {
        Assert.Empty(Activa().MotivoNoOpera);
    }

    private static CuentaAhorro EnEstado(EstadoCuentaAhorro estado)
    {
        var cuenta = Solicitada();
        switch (estado)
        {
            case EstadoCuentaAhorro.PendienteAprobacion:
                break;
            case EstadoCuentaAhorro.Aprobada:
                cuenta.Aprobar(Aprobacion, "SUPERVISOR");
                break;
            case EstadoCuentaAhorro.Activa:
                cuenta.Aprobar(Aprobacion, "SUPERVISOR");
                cuenta.Activar(Activacion, "CAJERO1");
                break;
            case EstadoCuentaAhorro.Cerrada:
                cuenta.Aprobar(Aprobacion, "SUPERVISOR");
                cuenta.Activar(Activacion, "CAJERO1");
                cuenta.Cerrar(Activacion, "CAJERO1");
                break;
            case EstadoCuentaAhorro.Rechazada:
                cuenta.Rechazar(Aprobacion, "SUPERVISOR", "Motivo");
                break;
            case EstadoCuentaAhorro.Desistida:
                cuenta.RetirarSolicitud(Aprobacion, "CAJERO1", "Motivo");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(estado), estado, null);
        }

        return cuenta;
    }
}
