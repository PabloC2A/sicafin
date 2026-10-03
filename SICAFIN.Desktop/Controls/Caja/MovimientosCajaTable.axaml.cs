using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using SICAFIN.Application.Caja.Dtos;

namespace SICAFIN.Desktop.Controls.Caja;

/// <summary>Columnas y viewport comunes para los movimientos del turno y del historial.</summary>
public sealed partial class MovimientosCajaTable : UserControl
{
    public static readonly StyledProperty<IEnumerable<MovimientoCajaDto>?> MovimientosProperty =
        AvaloniaProperty.Register<MovimientosCajaTable, IEnumerable<MovimientoCajaDto>?>(nameof(Movimientos));
    public IEnumerable<MovimientoCajaDto>? Movimientos
    {
        get => GetValue(MovimientosProperty);
        set => SetValue(MovimientosProperty, value);
    }
    public MovimientosCajaTable() => InitializeComponent();
}
