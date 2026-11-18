using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioFichaViewModel
{
    [ObservableProperty] private string? _errorConsulta;
    [ObservableProperty] private string? _errorCuentas;
    [ObservableProperty] private string? _errorCreditos;
    private readonly Dictionary<Guid, string> _nombresProductos = new();
    public IEnumerable<CreditoVinculado> CreditosVinculados => CreditosSocio.Where(CreditoVisible).Select(c =>
        new CreditoVinculado(c, _nombresProductos.GetValueOrDefault(c.ProductoCreditoId, "Línea de crédito")));
    public bool MostrarSinCreditos => !Ocupado && string.IsNullOrWhiteSpace(ErrorCreditos) && !CreditosVinculados.Any();
    public bool HayAhorros => AhorrosVisibles.Any();
    public bool HayAportes => AportesVisibles.Any();
    public bool MostrarSinAhorros => !Ocupado && string.IsNullOrWhiteSpace(ErrorCuentas) && !HayAhorros;
    public bool MostrarSinAportes => !Ocupado && string.IsNullOrWhiteSpace(ErrorCuentas) && !HayAportes;
    [ObservableProperty] private string? _errorCargos;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    public bool MostrarSinSocio => Detalle is null && !Ocupado && !HayErrorConsulta;
    public bool PuedeUsarFicha => Detalle is not null && !Ocupado && !HayErrorConsulta;
    public bool PuedeUsarCargos => PuedeUsarFicha && string.IsNullOrWhiteSpace(ErrorCargos);
    public bool PuedeCobrarCargo => PuedeUsarCargos && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);
    public bool PuedeGestionarEstadoCargo => PuedeUsarCargos && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesAprobar);
    public bool MostrarSinCuentas => !Ocupado && string.IsNullOrWhiteSpace(ErrorCuentas)
        && string.IsNullOrWhiteSpace(ErrorCreditos) && CuentasAhorro.Count == 0 && CuentasAporte.Count == 0 && CreditosSocio.Count == 0;
    public bool MostrarSinCargos => !Ocupado && string.IsNullOrWhiteSpace(ErrorCargos) && Cargos.Count == 0;
    private void NotificarListasFicha()
    {
        NotificarFiltrosCuenta();
        OnPropertyChanged(nameof(ResumenTotalCreditos));
        OnPropertyChanged(nameof(ResumenCargosPendientes));
        OnPropertyChanged(nameof(ResumenCreditos));
        OnPropertyChanged(nameof(ResumenUltimoCredito));
        OnPropertyChanged(nameof(ResumenAhorros));
        OnPropertyChanged(nameof(ResumenAportes));
        OnPropertyChanged(nameof(AhorrosVisibles));
        OnPropertyChanged(nameof(AportesVisibles));
        OnPropertyChanged(nameof(CreditosVinculados));
        OnPropertyChanged(nameof(MostrarSinCreditos));
        OnPropertyChanged(nameof(HayAhorros));
        OnPropertyChanged(nameof(HayAportes));
        OnPropertyChanged(nameof(MostrarSinAhorros));
        OnPropertyChanged(nameof(MostrarSinAportes));
        OnPropertyChanged(nameof(MostrarSinCuentas));
        OnPropertyChanged(nameof(MostrarSinCargos));
    }
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Detalle) or nameof(Ocupado) or nameof(ErrorConsulta) or nameof(ErrorCargos) or nameof(ErrorCuentas) or nameof(ErrorCreditos))
        {
            OnPropertyChanged(nameof(HayErrorConsulta));
            OnPropertyChanged(nameof(MostrarSinSocio));
            OnPropertyChanged(nameof(PuedeUsarFicha));
            OnPropertyChanged(nameof(PuedeUsarCargos));
            OnPropertyChanged(nameof(PuedeEditarDatos));
            OnPropertyChanged(nameof(PuedeCobrarCargo));
            OnPropertyChanged(nameof(PuedeGestionarEstadoCargo));
            NotificarListasFicha();
        }
    }
}
