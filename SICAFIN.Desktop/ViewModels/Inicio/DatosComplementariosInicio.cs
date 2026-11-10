using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Controls.Charts;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>Datos de presentación que esperan consultas institucionales agregadas.</summary>
public sealed partial class DatosComplementariosInicio : ObservableObject
{
    [ObservableProperty] private string _ahorroTotal = "—";
    [ObservableProperty] private string _detalleAhorro = "Información no disponible";
    [ObservableProperty] private string _carteraTotal = "—";
    [ObservableProperty] private string _detalleCartera = "Información no disponible";
    [ObservableProperty] private string _totalCreditos = "—";
    [ObservableProperty] private string _porcentajeRecuperacion = "—";
    [ObservableProperty] private string _saldoProyectado = "Información aún no disponible";
    [ObservableProperty] private string _detalleProyeccion = "Crecimiento estimado y fecha de cierre: —";

    public ObservableCollection<DatoGrafico> ComposicionCartera { get; } = [];
    public ObservableCollection<DatoGrafico> RecuperacionCartera { get; } = [];
    public ObservableCollection<SocioMayorAhorroInicio> MayoresAhorros { get; } = [];
    public bool HayComposicionCartera => ComposicionCartera.Count > 0;
    public bool HayRecuperacion => RecuperacionCartera.Count > 0;
    public bool HayMayoresAhorros => MayoresAhorros.Count > 0;

    public DatosComplementariosInicio()
    {
        ComposicionCartera.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayComposicionCartera));
        RecuperacionCartera.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayRecuperacion));
        MayoresAhorros.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayMayoresAhorros));
    }
}

public sealed record SocioMayorAhorroInicio(int Posicion, string Nombre, string SaldoTexto);
