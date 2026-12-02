using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using SICAFIN.Escritorio.Controles.Formularios;

namespace SICAFIN.Escritorio.Controles.Diseno;

/// <summary>
/// Barra adaptable de búsqueda y filtros con acciones explícitas de consulta y limpieza.
/// </summary>
public sealed partial class BarraFiltros : UserControl
{
    /// <summary>Propiedad del texto de búsqueda enlazado con el campo interno.</summary>
    public static readonly StyledProperty<string> TextoBusquedaProperty =
        AvaloniaProperty.Register<BarraFiltros, string>(
            nameof(TextoBusqueda),
            string.Empty,
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Propiedad del texto orientativo del cuadro de búsqueda.</summary>
    public static readonly StyledProperty<string> MarcadorBusquedaProperty =
        AvaloniaProperty.Register<BarraFiltros, string>(nameof(MarcadorBusqueda), "Buscar...");

    /// <summary>Propiedad del comando ejecutado al consultar.</summary>
    public static readonly StyledProperty<ICommand?> ComandoBuscarProperty =
        AvaloniaProperty.Register<BarraFiltros, ICommand?>(nameof(ComandoBuscar));

    /// <summary>Propiedad del comando ejecutado al limpiar filtros.</summary>
    public static readonly StyledProperty<ICommand?> ComandoLimpiarProperty =
        AvaloniaProperty.Register<BarraFiltros, ICommand?>(nameof(ComandoLimpiar));

    /// <summary>Propiedad del contenido de filtros adicionales (selectores o fechas).</summary>
    public static readonly StyledProperty<object?> FiltrosProperty =
        AvaloniaProperty.Register<BarraFiltros, object?>(nameof(Filtros));

    /// <summary>Propiedad que habilita mostrar el botón para limpiar filtros.</summary>
    public static readonly StyledProperty<bool> MostrarBotonLimpiarProperty =
        AvaloniaProperty.Register<BarraFiltros, bool>(nameof(MostrarBotonLimpiar), true);

    /// <summary>Propiedad del modo de búsqueda (explícito o automático).</summary>
    public static readonly StyledProperty<ModoBusqueda> ModoProperty =
        AvaloniaProperty.Register<BarraFiltros, ModoBusqueda>(nameof(Modo), ModoBusqueda.Explicito);

    /// <summary>Propiedad del texto del botón de consulta explícita.</summary>
    public static readonly StyledProperty<string> TextoAplicarProperty =
        AvaloniaProperty.Register<BarraFiltros, string>(nameof(TextoAplicar), "Consultar");

    /// <summary>Propiedad del texto de ayuda mostrado bajo la barra de filtros.</summary>
    public static readonly StyledProperty<string> TextoAyudaProperty =
        AvaloniaProperty.Register<BarraFiltros, string>(nameof(TextoAyuda), string.Empty);

    private string? _claveDisposicion;

    /// <summary>Texto de búsqueda actual.</summary>
    public string TextoBusqueda
    {
        get => GetValue(TextoBusquedaProperty);
        set => SetValue(TextoBusquedaProperty, value);
    }

    /// <summary>Marcador del campo de búsqueda.</summary>
    public string MarcadorBusqueda
    {
        get => GetValue(MarcadorBusquedaProperty);
        set => SetValue(MarcadorBusquedaProperty, value);
    }

    /// <summary>Comando ejecutado al aplicar los criterios.</summary>
    public ICommand? ComandoBuscar
    {
        get => GetValue(ComandoBuscarProperty);
        set => SetValue(ComandoBuscarProperty, value);
    }

    /// <summary>Comando ejecutado al limpiar los filtros.</summary>
    public ICommand? ComandoLimpiar
    {
        get => GetValue(ComandoLimpiarProperty);
        set => SetValue(ComandoLimpiarProperty, value);
    }

    /// <summary>Contenido visual de filtros adicionales.</summary>
    public object? Filtros
    {
        get => GetValue(FiltrosProperty);
        set => SetValue(FiltrosProperty, value);
    }

    /// <summary>Indica si se muestra el botón de limpieza cuando existe comando.</summary>
    public bool MostrarBotonLimpiar
    {
        get => GetValue(MostrarBotonLimpiarProperty);
        set => SetValue(MostrarBotonLimpiarProperty, value);
    }

    /// <summary>Modo de consulta de la barra.</summary>
    public ModoBusqueda Modo
    {
        get => GetValue(ModoProperty);
        set => SetValue(ModoProperty, value);
    }

    /// <summary>Etiqueta del botón de consulta.</summary>
    public string TextoAplicar
    {
        get => GetValue(TextoAplicarProperty);
        set => SetValue(TextoAplicarProperty, value);
    }

    /// <summary>Indicación textual mostrada debajo de la barra.</summary>
    public string TextoAyuda
    {
        get => GetValue(TextoAyudaProperty);
        set => SetValue(TextoAyudaProperty, value);
    }

    /// <summary>Inicializa una nueva barra de filtros.</summary>
    public BarraFiltros()
    {
        InitializeComponent();
        ActualizarEstado();
        ActualizarDisposicionAdaptable();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MostrarBotonLimpiarProperty
            || change.Property == ModoProperty
            || change.Property == ComandoBuscarProperty
            || change.Property == ComandoLimpiarProperty
            || change.Property == TextoBusquedaProperty
            || change.Property == FiltrosProperty
            || change.Property == TextoAyudaProperty)
        {
            ActualizarEstado();
            ActualizarDisposicionAdaptable();
        }

        if (change.Property == BoundsProperty)
        {
            ActualizarDisposicionAdaptable();
        }
    }

    private void ActualizarEstado()
    {
        if (this.FindControl<Button>("BotonAplicar") is { } aplicar)
        {
            aplicar.IsVisible = Modo == ModoBusqueda.Explicito && ComandoBuscar is not null;
        }

        if (this.FindControl<ScrollViewer>("ContenedorFiltros") is { } filtros)
        {
            filtros.IsVisible = Filtros is not null;
        }

        if (this.FindControl<TextBlock>("EstadoFiltros") is { } estado)
        {
            var ayuda = string.IsNullOrWhiteSpace(TextoAyuda)
                ? Modo == ModoBusqueda.Automatico
                    ? "Filtrado automático en la lista cargada."
                    : "Pulse Consultar para actualizar los resultados."
                : TextoAyuda;

            estado.Text = string.IsNullOrWhiteSpace(TextoBusqueda)
                ? ayuda
                : $"Búsqueda: «{TextoBusqueda.Trim()}» · {ayuda}";
        }

        if (this.FindControl<Button>("BotonLimpiar") is { } limpiar)
        {
            limpiar.IsVisible = MostrarBotonLimpiar && ComandoLimpiar is not null;
        }
    }

    private void ActualizarDisposicionAdaptable()
    {
        var cuadricula = this.FindControl<Grid>("DisposicionBarra");
        var filtros = this.FindControl<ScrollViewer>("ContenedorFiltros");
        var acciones = this.FindControl<StackPanel>("ContenedorAcciones");
        if (cuadricula is null || filtros is null || acciones is null)
        {
            return;
        }

        var tieneFiltros = Filtros is not null;
        var angosto = tieneFiltros && Bounds.Width > 0 && Bounds.Width < 880;
        var clave = $"{tieneFiltros}:{angosto}";
        if (_claveDisposicion == clave)
        {
            return;
        }

        _claveDisposicion = clave;
        PseudoClasses.Set(":angosto", angosto);
        cuadricula.ColumnDefinitions = new ColumnDefinitions(!tieneFiltros || angosto ? "*,Auto" : "*,Auto,Auto");
        cuadricula.RowDefinitions = new RowDefinitions(angosto ? "Auto,Auto" : "Auto");
        Grid.SetColumn(filtros, angosto || !tieneFiltros ? 0 : 1);
        Grid.SetColumnSpan(filtros, angosto ? 2 : 1);
        Grid.SetRow(filtros, angosto ? 1 : 0);
        Grid.SetColumn(acciones, angosto || !tieneFiltros ? 1 : 2);
        Grid.SetRow(acciones, 0);
    }
}
