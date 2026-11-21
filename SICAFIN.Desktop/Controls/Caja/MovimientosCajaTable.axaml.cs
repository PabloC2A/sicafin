using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using SICAFIN.Application.Caja.Dtos;

namespace SICAFIN.Desktop.Controls.Caja;

/// <summary>Columnas y viewport comunes para los movimientos del turno y del historial.</summary>
public sealed partial class MovimientosCajaTable : UserControl
{
    public static readonly StyledProperty<IEnumerable<MovimientoCajaDto>?> MovimientosProperty =
        AvaloniaProperty.Register<MovimientosCajaTable, IEnumerable<MovimientoCajaDto>?>(nameof(Movimientos));
    public static readonly StyledProperty<Control?> FooterProperty =
        AvaloniaProperty.Register<MovimientosCajaTable, Control?>(nameof(Footer));
    public IEnumerable<MovimientoCajaDto>? Movimientos
    {
        get => GetValue(MovimientosProperty);
        set => SetValue(MovimientosProperty, value);
    }
    public Control? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }
    public MovimientosCajaTable() => InitializeComponent();

    private void NombrarMovimiento(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is ListBoxItem { Content: MovimientoCajaDto movimiento } fila)
            AutomationProperties.SetName(fila, $"{movimiento.Tipo} del {movimiento.Fecha:dd/MM/yyyy HH:mm}");
    }
}
