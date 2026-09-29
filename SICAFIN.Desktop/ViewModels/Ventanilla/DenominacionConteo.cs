using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Fila del conteo por denominaciones (billetes y monedas de dólar).
/// El subtotal se recalcula solo; la VM suma las filas al total.
/// </summary>
public sealed partial class DenominacionConteo : ObservableObject
{
    public decimal Valor { get; }

    public string Etiqueta => $"$ {Valor:N2}";

    [ObservableProperty]
    private int? _cantidad;

    public decimal Subtotal => Valor * (Cantidad ?? 0);

    internal Action? AlCambiar;

    public DenominacionConteo(decimal valor)
    {
        Valor = valor;
    }

    partial void OnCantidadChanged(int? value)
    {
        OnPropertyChanged(nameof(Subtotal));
        AlCambiar?.Invoke();
    }
}
