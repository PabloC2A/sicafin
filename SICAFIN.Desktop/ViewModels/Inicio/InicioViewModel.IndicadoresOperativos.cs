using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Inicio;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed partial class InicioViewModel
{
    private const string SinDato = "—";
    private const string RequiereAgencia = "Solicite a Administración vincular su usuario con personal activo de una única agencia.";

    [ObservableProperty] private bool _cargandoVencimientos;
    [ObservableProperty] private string _cuotasProximas = SinDato;
    [ObservableProperty] private string _detalleCuotasProximas = string.Empty;
    [ObservableProperty] private string _turnosAbiertosSupervision = SinDato;
    [ObservableProperty] private string _detalleSupervisionCaja = string.Empty;

    public bool VerVencimientos => Mostrar(BloqueInicio.Vencimientos);
    public bool VerSupervisionCaja => Mostrar(BloqueInicio.SupervisionCaja);
    public bool VerIndicadoresOperativos => VerVencimientos || VerSupervisionCaja;
    public bool HayAvisoCierreTurno => TurnoActivo is { EstaAbierto: true } turno
        && turno.AperturaEn < _hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
    public string AvisoCierreTurno { get; } = "Su turno sigue abierto desde un día anterior. Revise el efectivo y el arqueo en Ventanilla.";

    partial void OnFechaActualChanged(string value) => OnPropertyChanged(nameof(HayAvisoCierreTurno));

    private void PublicarVencimientos(VencimientosCreditoInicioDto datos)
    {
        if (!datos.Disponible)
        {
            CuotasProximas = "Agencia sin asignar";
            DetalleCuotasProximas = RequiereAgencia;
            return;
        }
        var cuotas = datos.CantidadCuotas == 1 ? "cuota" : "cuotas";
        CuotasProximas = FormattableString.Invariant($"{datos.CantidadCuotas:N0} {cuotas}");
        var creditos = datos.CantidadCreditos == 1 ? "crédito" : "créditos";
        DetalleCuotasProximas = FormattableString.Invariant(
            $"{datos.Agencia ?? "Todas las agencias"} · {datos.FechaDesde:dd/MM/yyyy} – {datos.FechaHasta:dd/MM/yyyy} · {datos.CantidadCreditos:N0} {creditos} · ${datos.MontoPendiente:N2} por cobrar (capital e interés).");
    }

    private void PublicarSupervisionCaja(SupervisionCajaInicioDto datos)
    {
        if (datos.Agencia is null)
        {
            TurnosAbiertosSupervision = "Agencia sin asignar";
            DetalleSupervisionCaja = RequiereAgencia;
            return;
        }
        TurnosAbiertosSupervision = FormattableString.Invariant(
            $"{datos.TurnosAbiertos:N0} {(datos.TurnosAbiertos == 1 ? "turno abierto" : "turnos abiertos")}");
        DetalleSupervisionCaja = FormattableString.Invariant(
            $"{datos.Agencia} · {datos.TurnosAnteriores:N0} de días anteriores pendientes de cierre.");
    }
}
