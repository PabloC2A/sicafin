using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>
/// Caja de búsqueda reutilizable con botón de consulta explícita, limpieza de texto y soporte
/// de ejecución mediante la tecla <see cref="Key.Enter"/>.
/// </summary>
public sealed partial class CampoBusqueda : UserControl
{
    /// <summary>Propiedad del texto de búsqueda capturado.</summary>
    public static readonly StyledProperty<string> TextoBusquedaProperty =
        AvaloniaProperty.Register<CampoBusqueda, string>(
            nameof(TextoBusqueda),
            string.Empty,
            defaultBindingMode: BindingMode.TwoWay);

    private ICommand? _comandoLimpiarSuscrito;

    /// <summary>Propiedad del texto orientativo mostrado cuando el campo está vacío.</summary>
    public static readonly StyledProperty<string> MarcadorPosicionProperty =
        AvaloniaProperty.Register<CampoBusqueda, string>(nameof(MarcadorPosicion), "Buscar...");

    /// <summary>Propiedad de longitud máxima permitida en la entrada.</summary>
    public static readonly StyledProperty<int> LongitudMaximaProperty =
        AvaloniaProperty.Register<CampoBusqueda, int>(nameof(LongitudMaxima), 200);

    /// <summary>Propiedad del comando ejecutado al consultar.</summary>
    public static readonly StyledProperty<ICommand?> ComandoBuscarProperty =
        AvaloniaProperty.Register<CampoBusqueda, ICommand?>(nameof(ComandoBuscar));

    /// <summary>Propiedad del comando ejecutado al limpiar el criterio.</summary>
    public static readonly StyledProperty<ICommand?> ComandoLimpiarProperty =
        AvaloniaProperty.Register<CampoBusqueda, ICommand?>(nameof(ComandoLimpiar));

    /// <summary>Propiedad del modo de disparo de búsqueda.</summary>
    public static readonly StyledProperty<ModoBusqueda> ModoProperty =
        AvaloniaProperty.Register<CampoBusqueda, ModoBusqueda>(nameof(Modo), ModoBusqueda.Explicito);

    /// <summary>Propiedad que habilita mostrar el botón de búsqueda explícita.</summary>
    public static readonly StyledProperty<bool> MostrarBotonBuscarProperty =
        AvaloniaProperty.Register<CampoBusqueda, bool>(nameof(MostrarBotonBuscar), true);

    /// <summary>Propiedad que habilita mostrar el botón para limpiar texto.</summary>
    public static readonly StyledProperty<bool> MostrarBotonLimpiarProperty =
        AvaloniaProperty.Register<CampoBusqueda, bool>(nameof(MostrarBotonLimpiar), true);

    /// <summary>Texto de búsqueda actual.</summary>
    public string TextoBusqueda
    {
        get => GetValue(TextoBusquedaProperty);
        set => SetValue(TextoBusquedaProperty, value);
    }

    /// <summary>Marcador de posición mostrado en el cuadro de entrada.</summary>
    public string MarcadorPosicion
    {
        get => GetValue(MarcadorPosicionProperty);
        set => SetValue(MarcadorPosicionProperty, value);
    }

    /// <summary>Cantidad máxima de caracteres admitidos.</summary>
    public int LongitudMaxima
    {
        get => GetValue(LongitudMaximaProperty);
        set => SetValue(LongitudMaximaProperty, value);
    }

    /// <summary>Comando de consulta que recibe <see cref="TextoBusqueda"/> como parámetro.</summary>
    public ICommand? ComandoBuscar
    {
        get => GetValue(ComandoBuscarProperty);
        set => SetValue(ComandoBuscarProperty, value);
    }

    /// <summary>Comando ejecutado al pulsar limpiar.</summary>
    public ICommand? ComandoLimpiar
    {
        get => GetValue(ComandoLimpiarProperty);
        set => SetValue(ComandoLimpiarProperty, value);
    }

    /// <summary>Modo de disparo de búsqueda.</summary>
    public ModoBusqueda Modo
    {
        get => GetValue(ModoProperty);
        set => SetValue(ModoProperty, value);
    }

    /// <summary>Indica si se muestra el botón de búsqueda en modo explícito.</summary>
    public bool MostrarBotonBuscar
    {
        get => GetValue(MostrarBotonBuscarProperty);
        set => SetValue(MostrarBotonBuscarProperty, value);
    }

    /// <summary>Indica si se muestra el botón de limpieza cuando hay texto.</summary>
    public bool MostrarBotonLimpiar
    {
        get => GetValue(MostrarBotonLimpiarProperty);
        set => SetValue(MostrarBotonLimpiarProperty, value);
    }

    /// <summary>Inicializa un nuevo campo de búsqueda.</summary>
    public CampoBusqueda()
    {
        InitializeComponent();
        ActualizarVisibilidadBotones();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ComandoLimpiarProperty && IsLoaded)
        {
            SuscribirComandoLimpiar();
        }

        if (change.Property == TextoBusquedaProperty
            || change.Property == ModoProperty
            || change.Property == MostrarBotonBuscarProperty
            || change.Property == MostrarBotonLimpiarProperty
            || change.Property == ComandoBuscarProperty
            || change.Property == ComandoLimpiarProperty)
        {
            ActualizarVisibilidadBotones();
        }
    }

    /// <inheritdoc />
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (this.FindControl<TextBox>("EntradaBusqueda") is { } entrada)
        {
            entrada.KeyDown -= AlPresionarTecla;
            entrada.KeyDown += AlPresionarTecla;
        }

        SuscribirComandoLimpiar();
        ActualizarVisibilidadBotones();
    }

    /// <inheritdoc />
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        if (this.FindControl<TextBox>("EntradaBusqueda") is { } entrada)
        {
            entrada.KeyDown -= AlPresionarTecla;
        }

        DesuscribirComandoLimpiar();
        base.OnUnloaded(e);
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ComandoBuscar?.CanExecute(TextoBusqueda) == true)
        {
            ComandoBuscar.Execute(TextoBusqueda);
            e.Handled = true;
        }
    }

    private void AlLimpiar(object? sender, RoutedEventArgs e)
    {
        if (ComandoLimpiar is { } comandoLimpiar)
        {
            if (!comandoLimpiar.CanExecute(null))
            {
                return;
            }

            TextoBusqueda = string.Empty;
            comandoLimpiar.Execute(null);
            return;
        }

        TextoBusqueda = string.Empty;
        if (Modo == ModoBusqueda.Explicito && ComandoBuscar?.CanExecute(TextoBusqueda) == true)
        {
            ComandoBuscar.Execute(TextoBusqueda);
        }
    }

    private void SuscribirComandoLimpiar()
    {
        if (ReferenceEquals(_comandoLimpiarSuscrito, ComandoLimpiar))
        {
            return;
        }

        DesuscribirComandoLimpiar();
        if (ComandoLimpiar is { } comando)
        {
            comando.CanExecuteChanged += AlCambiarEjecucionLimpiar;
            _comandoLimpiarSuscrito = comando;
        }
    }

    private void DesuscribirComandoLimpiar()
    {
        if (_comandoLimpiarSuscrito is { } comando)
        {
            comando.CanExecuteChanged -= AlCambiarEjecucionLimpiar;
            _comandoLimpiarSuscrito = null;
        }
    }

    private void AlCambiarEjecucionLimpiar(object? sender, EventArgs e) => ActualizarVisibilidadBotones();

    private void ActualizarVisibilidadBotones()
    {
        if (this.FindControl<Button>("BotonBuscar") is { } buscar)
        {
            buscar.IsVisible = Modo == ModoBusqueda.Explicito && MostrarBotonBuscar && ComandoBuscar is not null;
        }

        if (this.FindControl<Button>("BotonLimpiar") is { } limpiar)
        {
            limpiar.IsVisible = MostrarBotonLimpiar && !string.IsNullOrEmpty(TextoBusqueda);
            limpiar.IsEnabled = ComandoLimpiar?.CanExecute(null) ?? true;
        }
    }
}
