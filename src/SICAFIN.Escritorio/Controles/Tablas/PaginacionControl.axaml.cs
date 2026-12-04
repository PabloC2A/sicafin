using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Controles.Tablas;

/// <summary>
/// Barra de paginación reutilizable conectada a <c>IPaginable</c> (migrada 1:1 de <c>PaginationControl</c>).
/// </summary>
public sealed partial class PaginacionControl : UserControl
{
    /// <summary>Propiedad adjunta que marca el botón correspondiente a la página activa.</summary>
    public static readonly AttachedProperty<bool> EsActualProperty =
        AvaloniaProperty.RegisterAttached<PaginacionControl, Button, bool>("EsActual");

    static PaginacionControl()
    {
        EsActualProperty.Changed.AddClassHandler<Button>((boton, _) =>
            boton.Classes.Set("actual", GetEsActual(boton)));
    }

    /// <summary>Inicializa el control de paginación.</summary>
    public PaginacionControl()
    {
        InitializeComponent();
    }

    /// <summary>Obtiene si el botón representa la página actual.</summary>
    public static bool GetEsActual(Button boton)
    {
        ArgumentNullException.ThrowIfNull(boton);
        return boton.GetValue(EsActualProperty);
    }

    /// <summary>Establece si el botón representa la página actual.</summary>
    public static void SetEsActual(Button boton, bool valor)
    {
        ArgumentNullException.ThrowIfNull(boton);
        boton.SetValue(EsActualProperty, valor);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            PseudoClasses.Set(":estrecho", Bounds.Width < 1120);
        }
    }
}
