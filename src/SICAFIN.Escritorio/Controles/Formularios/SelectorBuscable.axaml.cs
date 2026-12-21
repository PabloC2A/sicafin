using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>Selector de opciones con filtrado inmediato y desplegable acotado.</summary>
public sealed partial class SelectorBuscable : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<string>> OpcionesProperty =
        AvaloniaProperty.Register<SelectorBuscable, IReadOnlyList<string>>(nameof(Opciones), []);

    public static readonly StyledProperty<IEnumerable?> ElementosProperty =
        AvaloniaProperty.Register<SelectorBuscable, IEnumerable?>(nameof(Elementos));

    public static readonly StyledProperty<string?> PropiedadEtiquetaProperty =
        AvaloniaProperty.Register<SelectorBuscable, string?>(nameof(PropiedadEtiqueta), "Etiqueta");

    public static readonly StyledProperty<Func<object, string>?> SelectorEtiquetaProperty =
        AvaloniaProperty.Register<SelectorBuscable, Func<object, string>?>(nameof(SelectorEtiqueta));

    public static readonly StyledProperty<string> TextoBusquedaProperty =
        AvaloniaProperty.Register<SelectorBuscable, string>(nameof(TextoBusqueda), string.Empty);

    public static readonly StyledProperty<string> MarcadorPosicionProperty =
        AvaloniaProperty.Register<SelectorBuscable, string>(nameof(MarcadorPosicion), "Seleccione o escriba para buscar");

    public static readonly StyledProperty<string?> OpcionSeleccionadaProperty =
        AvaloniaProperty.Register<SelectorBuscable, string?>(nameof(OpcionSeleccionada), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<object?> ElementoSeleccionadoProperty =
        AvaloniaProperty.Register<SelectorBuscable, object?>(nameof(ElementoSeleccionado), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> MaxDropDownHeightProperty =
        AvaloniaProperty.Register<SelectorBuscable, double>(nameof(MaxDropDownHeight), 320);

    public static readonly StyledProperty<bool> DesplegableAbiertoProperty =
        AvaloniaProperty.Register<SelectorBuscable, bool>(nameof(DesplegableAbierto));

    public static readonly StyledProperty<IReadOnlyList<string>> OpcionesFiltradasProperty =
        AvaloniaProperty.Register<SelectorBuscable, IReadOnlyList<string>>(nameof(OpcionesFiltradas), []);

    public static readonly StyledProperty<bool> HayResultadosProperty =
        AvaloniaProperty.Register<SelectorBuscable, bool>(nameof(HayResultados));

    public static readonly StyledProperty<bool> SinResultadosProperty =
        AvaloniaProperty.Register<SelectorBuscable, bool>(nameof(SinResultados), true);

    private static readonly ConcurrentDictionary<(Type Tipo, string Propiedad), Func<object, string?>> CacheEtiquetas = new();

    private readonly List<(object Valor, string Etiqueta)> _opcionesInternas = [];
    private List<(object Valor, string Etiqueta)> _opcionesFiltradasInternas = [];
    private INotifyCollectionChanged? _elementosObservados;
    private INotifyCollectionChanged? _opcionesObservadas;
    private bool _adjunto;
    private bool _suprimirAperturaPorTexto;
    private bool _actualizandoSeleccion;
    private bool _limpiandoPorEdicion;

    public SelectorBuscable()
    {
        InitializeComponent();
    }

    public IReadOnlyList<string> Opciones { get => GetValue(OpcionesProperty); set => SetValue(OpcionesProperty, value); }
    public IEnumerable? Elementos { get => GetValue(ElementosProperty); set => SetValue(ElementosProperty, value); }
    public string? PropiedadEtiqueta { get => GetValue(PropiedadEtiquetaProperty); set => SetValue(PropiedadEtiquetaProperty, value); }
    public Func<object, string>? SelectorEtiqueta { get => GetValue(SelectorEtiquetaProperty); set => SetValue(SelectorEtiquetaProperty, value); }
    public string TextoBusqueda { get => GetValue(TextoBusquedaProperty); set => SetValue(TextoBusquedaProperty, value); }
    public string MarcadorPosicion { get => GetValue(MarcadorPosicionProperty); set => SetValue(MarcadorPosicionProperty, value); }
    public string? OpcionSeleccionada { get => GetValue(OpcionSeleccionadaProperty); set => SetValue(OpcionSeleccionadaProperty, value); }
    public object? ElementoSeleccionado { get => GetValue(ElementoSeleccionadoProperty); set => SetValue(ElementoSeleccionadoProperty, value); }
    public double MaxDropDownHeight { get => GetValue(MaxDropDownHeightProperty); set => SetValue(MaxDropDownHeightProperty, value); }
    public bool DesplegableAbierto { get => GetValue(DesplegableAbiertoProperty); set => SetValue(DesplegableAbiertoProperty, value); }
    public IReadOnlyList<string> OpcionesFiltradas { get => GetValue(OpcionesFiltradasProperty); private set => SetValue(OpcionesFiltradasProperty, value); }
    public bool HayResultados { get => GetValue(HayResultadosProperty); private set => SetValue(HayResultadosProperty, value); }
    public bool SinResultados { get => GetValue(SinResultadosProperty); private set => SetValue(SinResultadosProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DesplegableAbiertoProperty && change.GetNewValue<bool>())
        {
            SincronizarAnchoDesplegable();
            return;
        }

        if (_actualizandoSeleccion)
        {
            return;
        }

        if (change.Property == OpcionSeleccionadaProperty)
        {
            ManejarCambioSeleccionExterna(OpcionSeleccionada);
            return;
        }

        if (change.Property == ElementoSeleccionadoProperty)
        {
            ManejarCambioSeleccionExterna(ElementoSeleccionado);
            return;
        }

        if (change.Property == ElementosProperty
            || change.Property == OpcionesProperty
            || change.Property == PropiedadEtiquetaProperty
            || change.Property == SelectorEtiquetaProperty)
        {
            if (_adjunto && (change.Property == ElementosProperty || change.Property == OpcionesProperty))
            {
                ObservarColecciones();
            }
            ReconstruirOpciones();
            ActualizarOpciones(limpiarSeleccion: false);
            return;
        }

        if (change.Property == TextoBusquedaProperty)
        {
            ActualizarOpciones(limpiarSeleccion: !_suprimirAperturaPorTexto);
            if (!_suprimirAperturaPorTexto && this.FindControl<TextBox>("Entrada")?.IsFocused == true)
            {
                SetCurrentValue(DesplegableAbiertoProperty, true);
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        ObservarColecciones();
        SizeChanged += AlCambiarTamano;
        ReconstruirOpciones();
        ActualizarOpciones(limpiarSeleccion: false);
        SincronizarAnchoDesplegable();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        DejarDeObservarColecciones();
        SizeChanged -= AlCambiarTamano;
        SetCurrentValue(DesplegableAbiertoProperty, false);
        base.OnDetachedFromVisualTree(e);
    }

    private void ObservarColecciones()
    {
        DejarDeObservarColecciones();
        _elementosObservados = Elementos as INotifyCollectionChanged;
        _opcionesObservadas = Opciones as INotifyCollectionChanged;
        if (_elementosObservados is not null)
        {
            _elementosObservados.CollectionChanged += ColeccionCambio;
        }
        if (_opcionesObservadas is not null && !ReferenceEquals(_elementosObservados, _opcionesObservadas))
        {
            _opcionesObservadas.CollectionChanged += ColeccionCambio;
        }
    }

    private void DejarDeObservarColecciones()
    {
        if (_elementosObservados is not null)
        {
            _elementosObservados.CollectionChanged -= ColeccionCambio;
        }
        if (_opcionesObservadas is not null && !ReferenceEquals(_elementosObservados, _opcionesObservadas))
        {
            _opcionesObservadas.CollectionChanged -= ColeccionCambio;
        }
        _elementosObservados = null;
        _opcionesObservadas = null;
    }

    private void ColeccionCambio(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ReconstruirOpciones();
        ActualizarOpciones(limpiarSeleccion: false);
    }

    private void ManejarCambioSeleccionExterna(object? valor)
    {
        if (_limpiandoPorEdicion)
        {
            return;
        }

        _actualizandoSeleccion = true;
        try
        {
            var texto = valor is null ? string.Empty : ObtenerEtiqueta(valor);
            SetCurrentValue(ElementoSeleccionadoProperty, valor);
            SetCurrentValue(OpcionSeleccionadaProperty, valor as string);
            EstablecerTextoSilencioso(texto);
        }
        finally
        {
            _actualizandoSeleccion = false;
        }

        ActualizarOpciones(limpiarSeleccion: false);
    }

    private void ReconstruirOpciones()
    {
        _opcionesInternas.Clear();
        if (Elementos is not null)
        {
            foreach (var elemento in Elementos)
            {
                if (elemento is null)
                {
                    continue;
                }

                _opcionesInternas.Add((elemento, ObtenerEtiqueta(elemento)));
            }

            return;
        }

        foreach (var opcion in Opciones)
        {
            if (opcion is null)
            {
                continue;
            }

            _opcionesInternas.Add((opcion, opcion));
        }
    }

    private void ActualizarOpciones(bool limpiarSeleccion)
    {
        var query = TextoBusqueda.Trim();
        var seleccionActual = ElementoSeleccionado ?? OpcionSeleccionada;
        if (limpiarSeleccion && seleccionActual is not null)
        {
            var etiquetaActual = ObtenerEtiqueta(seleccionActual);
            if (!string.Equals(TextoBusqueda, etiquetaActual, StringComparison.Ordinal))
            {
                _limpiandoPorEdicion = true;
                try
                {
                    SetCurrentValue(ElementoSeleccionadoProperty, null);
                    SetCurrentValue(OpcionSeleccionadaProperty, null);
                }
                finally
                {
                    _limpiandoPorEdicion = false;
                }
            }
        }

        _opcionesFiltradasInternas = string.IsNullOrWhiteSpace(query)
            ? [.. _opcionesInternas]
            : [.. _opcionesInternas.Where(opcion => opcion.Etiqueta.Contains(query, StringComparison.CurrentCultureIgnoreCase))];

        string[] etiquetas = [.. _opcionesFiltradasInternas.Select(opcion => opcion.Etiqueta)];
        SetCurrentValue(OpcionesFiltradasProperty, etiquetas);
        SetCurrentValue(HayResultadosProperty, etiquetas.Length > 0);
        SetCurrentValue(SinResultadosProperty, etiquetas.Length == 0);
    }

    private string ObtenerEtiqueta(object elemento)
    {
        if (elemento is string texto)
        {
            return texto;
        }

        if (SelectorEtiqueta is { } selector)
        {
            return selector(elemento) ?? string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(PropiedadEtiqueta))
        {
            var lector = CacheEtiquetas.GetOrAdd((elemento.GetType(), PropiedadEtiqueta), static clave =>
            {
                var propiedad = clave.Tipo.GetProperty(clave.Propiedad, BindingFlags.Instance | BindingFlags.Public);
                return propiedad is null
                    ? static obj => obj.ToString()
                    : obj => propiedad.GetValue(obj)?.ToString();
            });

            return lector(elemento) ?? string.Empty;
        }

        return elemento.ToString() ?? string.Empty;
    }

    private void EstablecerTextoSilencioso(string texto)
    {
        _suprimirAperturaPorTexto = true;
        try
        {
            SetCurrentValue(TextoBusquedaProperty, texto);
        }
        finally
        {
            _suprimirAperturaPorTexto = false;
        }
    }

    private void AlCambiarTamano(object? sender, SizeChangedEventArgs e)
    {
        SincronizarAnchoDesplegable();
    }

    private void SincronizarAnchoDesplegable()
    {
        if (this.FindControl<Popup>("Desplegable") is { } popup && Bounds.Width > 0)
        {
            popup.Width = Bounds.Width;
        }
    }

    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DesplegableAbierto)
        {
            SetCurrentValue(DesplegableAbiertoProperty, false);
            var seleccionActual = ElementoSeleccionado ?? OpcionSeleccionada;
            EstablecerTextoSilencioso(seleccionActual is null ? string.Empty : ObtenerEtiqueta(seleccionActual));
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Tab)
        {
            SetCurrentValue(DesplegableAbiertoProperty, false);
            return;
        }

        if (e.Key is Key.Down or Key.Up && OpcionesFiltradas.Count > 0)
        {
            SetCurrentValue(DesplegableAbiertoProperty, true);
            if (this.FindControl<ListBox>("ListaOpciones") is { } lista)
            {
                var index = lista.SelectedIndex < 0 ? 0 : lista.SelectedIndex + (e.Key == Key.Down ? 1 : -1);
                lista.SelectedIndex = Math.Clamp(index, 0, OpcionesFiltradas.Count - 1);
                lista.ScrollIntoView(lista.SelectedIndex);
            }

            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && DesplegableAbierto && this.FindControl<ListBox>("ListaOpciones") is { } listaEnter)
        {
            ConfirmarDesdeLista(listaEnter);
            e.Handled = true;
        }
    }

    private void AlAbrirAlPulsarEntrada(object? sender, PointerPressedEventArgs e)
    {
        SetCurrentValue(DesplegableAbiertoProperty, true);
    }

    private void AlAlternarDesplegable(object? sender, RoutedEventArgs e)
    {
        SetCurrentValue(DesplegableAbiertoProperty, !DesplegableAbierto);
        if (DesplegableAbierto)
        {
            this.FindControl<TextBox>("Entrada")?.Focus();
        }
    }

    private void AlSeleccionarConRaton(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is ListBox lista
            && (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } item
            && ItemsControl.ItemsControlFromItemContainer(item) == lista)
        {
            var indice = lista.IndexFromContainer(item);
            if (indice >= 0 && indice < _opcionesFiltradasInternas.Count)
            {
                ConfirmarSeleccion(_opcionesFiltradasInternas[indice]);
            }
        }
    }

    private void ConfirmarDesdeLista(ListBox lista)
    {
        var indice = lista.SelectedIndex;
        if (indice >= 0 && indice < _opcionesFiltradasInternas.Count)
        {
            ConfirmarSeleccion(_opcionesFiltradasInternas[indice]);
            return;
        }

        if (lista.SelectedItem is string texto)
        {
            var coincidencia = _opcionesFiltradasInternas.FirstOrDefault(opcion =>
                string.Equals(opcion.Etiqueta, texto, StringComparison.Ordinal));
            if (coincidencia.Valor is not null)
            {
                ConfirmarSeleccion(coincidencia);
            }
        }
    }

    private void ConfirmarSeleccion((object Valor, string Etiqueta) seleccion)
    {
        _actualizandoSeleccion = true;
        try
        {
            SetCurrentValue(ElementoSeleccionadoProperty, seleccion.Valor);
            SetCurrentValue(OpcionSeleccionadaProperty, seleccion.Valor as string);
            EstablecerTextoSilencioso(seleccion.Etiqueta);
        }
        finally
        {
            _actualizandoSeleccion = false;
        }

        SetCurrentValue(DesplegableAbiertoProperty, false);
        this.FindControl<TextBox>("Entrada")?.Focus();
    }
}
