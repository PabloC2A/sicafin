using System.Globalization;
using System.Linq;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation;
using SICAFIN.Desktop.Shell;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioFichaViewModel
{
    [ObservableProperty] private bool _mostrarCuentasCerradas;
    public System.Collections.Generic.IEnumerable<SICAFIN.Application.Ahorros.Dtos.CuentaAhorroDto> AhorrosVisibles => CuentasAhorro.Where(c => MostrarCuentasCerradas || c.EstaActiva);
    public System.Collections.Generic.IEnumerable<SICAFIN.Application.Aportes.Dtos.CuentaAporteDto> AportesVisibles => CuentasAporte.Where(c => MostrarCuentasCerradas || c.EstaActiva);
    private bool CreditoVisible(SICAFIN.Application.Creditos.Dtos.CreditoDto c) => MostrarCuentasCerradas || c.Estado is not (nameof(SICAFIN.Domain.Creditos.EstadoCredito.Pagado) or nameof(SICAFIN.Domain.Creditos.EstadoCredito.Rechazado));
    partial void OnMostrarCuentasCerradasChanged(bool value) => NotificarListasFicha();
    public string FechaIngresoIdentidad => Detalle?.FechaIngreso.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture) ?? "—";
    public bool VerSolicitudCredito => PermisosPorRuta.PuedeNavegar(Rutas.SolicitudCredito, _sesion.Tiene);
    public bool VerAperturaAhorro => PermisosPorRuta.PuedeNavegar(Rutas.AperturaAhorro, _sesion.Tiene);
    public bool VerAperturaAporte => PermisosPorRuta.PuedeNavegar(Rutas.AperturaAporte, _sesion.Tiene);
    public bool VerAplicaciones => VerSolicitudCredito || VerAperturaAhorro || VerAperturaAporte;
    public bool PuedeAbrirProductos => VerAplicaciones && Detalle?.EstaActivo == true;
    public string ResumenTotalCreditos => Ocupado ? "…" : !string.IsNullOrWhiteSpace(ErrorCreditos) ? "No disponible" : CreditosSocio.Count.ToString(CultureInfo.CurrentCulture);
    public string ResumenCargosPendientes => !string.IsNullOrWhiteSpace(ErrorCargos) ? "No se pudieron consultar los cargos." : Cargos.Any(c => c.EstaPendiente) ? $"{Cargos.Count(c => c.EstaPendiente)} cargos pendientes · $ {Cargos.Where(c => c.EstaPendiente).Sum(c => c.SaldoPendiente).ToString("N2", CultureInfo.CurrentCulture)}" : "No se han encontrado cargos pendientes.";
    [ObservableProperty] private int _filtroCuentas;
    public bool VerCreditos => FiltroCuentas is 0 or 1 && CreditosVinculados.Any();
    public bool VerAhorros => FiltroCuentas is 0 or 2 && AhorrosVisibles.Any();
    public bool VerAportes => FiltroCuentas is 0 or 3 && AportesVisibles.Any();
    public bool SinCuentasDelFiltro => !Ocupado && string.IsNullOrWhiteSpace(ErrorCuentas) && string.IsNullOrWhiteSpace(ErrorCreditos) && !VerCreditos && !VerAhorros && !VerAportes;
    public bool FiltroTodos => FiltroCuentas == 0;
    public bool FiltroCreditos => FiltroCuentas == 1;
    public bool FiltroAhorros => FiltroCuentas == 2;
    public bool FiltroAportes => FiltroCuentas == 3;
    public string ChipTodos => "Todos | " + (AhorrosVisibles.Count()+AportesVisibles.Count()+CreditosVinculados.Count()).ToString(CultureInfo.CurrentCulture);
    public string ChipCreditos => "Créditos | " + CreditosVinculados.Count().ToString(CultureInfo.CurrentCulture);
    public string ChipAhorros => "Ahorros | " + AhorrosVisibles.Count().ToString(CultureInfo.CurrentCulture);
    public string ChipAportes => "Aportes | " + AportesVisibles.Count().ToString(CultureInfo.CurrentCulture);
    public string FiltroCuentasTexto => FiltroCuentas switch { 1 => "Cuentas de crédito", 2 => "Libretas de ahorro", 3 => "Cuentas de aportes", _ => "Todas las cuentas del socio" };
    partial void OnFiltroCuentasChanged(int value)
    {
        NotificarFiltrosCuenta();
    }
    private void NotificarFiltrosCuenta()
    {
        foreach (var nombre in new[] { nameof(VerCreditos), nameof(VerAhorros), nameof(VerAportes), nameof(SinCuentasDelFiltro), nameof(FiltroTodos), nameof(FiltroCreditos), nameof(FiltroAhorros), nameof(FiltroAportes), nameof(ChipTodos), nameof(ChipCreditos), nameof(ChipAhorros), nameof(ChipAportes), nameof(FiltroCuentasTexto) }) OnPropertyChanged(nombre);
    }
    [RelayCommand] private void FiltrarCuenta(string? filtro) { if (int.TryParse(filtro, out var i) && i is >= 0 and <= 3) FiltroCuentas = i; }
    [RelayCommand] private void IrAPestana(string? indice) { if (int.TryParse(indice, out var i) && i is >= 0 and <= 6) SelectedTabIndex = i; }
    [RelayCommand] private void NuevoProducto(string? tipo)
    {
        if (!PuedeAbrirProductos || Detalle is null) return;
        var socio = Detalle.AOperativo();
        if (tipo == "ahorro" && VerAperturaAhorro) _navigationStore.SolicitarNavegacion(Rutas.AperturaAhorro, new AhorroRegistroContext(socio, Guid.Empty));
        else if (tipo == "credito" && VerSolicitudCredito) _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito, socio);
        else if (tipo == "aporte" && VerAperturaAporte) _navigationStore.SolicitarNavegacion(Rutas.AperturaAporte, socio);
    }
}
