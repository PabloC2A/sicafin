using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Utils;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Primitivos;

namespace SICAFIN.Escritorio.Controles;

/// <summary>Entrada única de búsqueda y selección para las pantallas de Socios.</summary>
public sealed partial class BuscadorSocioPredictivo : UserControl
{
    /// <summary>Modelo que suministra sugerencias y recibe la operación del usuario.</summary>
    public static readonly StyledProperty<BuscadorSocioPredictivoViewModel?> ModeloProperty =
        AvaloniaProperty.Register<BuscadorSocioPredictivo, BuscadorSocioPredictivoViewModel?>(nameof(Modelo));

    private int _revision;

    public BuscadorSocioPredictivo()
    {
        InitializeComponent();
    }

    /// <inheritdoc cref="ModeloProperty"/>
    public BuscadorSocioPredictivoViewModel? Modelo
    {
        get => GetValue(ModeloProperty);
        set => SetValue(ModeloProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Entrada.SocioConfirmado += AlConfirmarSocio;
        Entrada.TextoConfirmado += AlConfirmarTexto;
        Entrada.AsyncPopulator = SugerirAsync;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _revision++;
        Entrada.SocioConfirmado -= AlConfirmarSocio;
        Entrada.TextoConfirmado -= AlConfirmarTexto;
        Entrada.SetCurrentValue(AutoCompleteBox.IsDropDownOpenProperty, false);
        Entrada.AsyncPopulator = null;
        Entrada.ItemsSource = null;
        base.OnDetachedFromVisualTree(e);
    }

    private async Task<IEnumerable<object>> SugerirAsync(string? texto, CancellationToken cancellationToken)
    {
        if (Modelo is not { } modelo)
        {
            return [];
        }

        var revision = _revision;
        var opciones = await modelo.SugerirAsync(texto, cancellationToken);
        return revision == _revision && ReferenceEquals(Modelo, modelo) && string.Equals(Entrada.Text, texto, StringComparison.Ordinal) ? opciones : [];
    }

    private void AlConfirmarSocio(OpcionBusquedaSocio opcion)
    {
        var revision = ++_revision;
        // Deje que AutoCompleteBox termine de cerrar la lista antes de cambiar de vista.
        Dispatcher.UIThread.Post(() =>
        {
            if (revision == _revision && Modelo is { } modelo)
            {
                _ = EjecutarConfirmacionAsync(() => modelo.SeleccionarAsync(opcion));
            }
        });
    }

    private void AlConfirmarTexto(string? texto)
    {
        _revision++;
        if (Modelo is { } modelo)
        {
            _ = EjecutarConfirmacionAsync(() => modelo.BuscarTextoAsync(texto));
        }
    }

    private static async Task EjecutarConfirmacionAsync(Func<Task> confirmar)
    {
        try
        {
            await confirmar();
        }
        catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException)
        {
            // La confirmación quedó obsoleta al cancelar o cerrar la sesión.
        }
        catch (Exception error)
        {
            Trace.TraceError("No se pudo confirmar la búsqueda de socios ({0}).", error.GetType().Name);
        }
    }
}

/// <summary>Distingue la confirmación de una sugerencia del resaltado con las flechas.</summary>
public sealed class EntradaPredictivaSocio : AutoCompleteBox
{
    private ISelectionAdapter? _adaptador;
    private Button? _botonBuscar;

    internal event Action<OpcionBusquedaSocio>? SocioConfirmado;
    internal event Action<string?>? TextoConfirmado;

    protected override Type StyleKeyOverride => typeof(AutoCompleteBox);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DesconectarBotonBuscar();
        _botonBuscar = null;
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<TextBox>("PART_TextBox") is not { } entrada)
        {
            return;
        }

        entrada.SetCurrentValue(TextBox.MaxLengthProperty, 200);
        var lupa = new PathIcon
        {
            Name = "LupaBusquedaSocio",
            Data = IconosSicafin.ObtenerGeometria(IconoSicafin.Buscar),
            Width = 18,
            Height = 18,
            IsHitTestVisible = false,
        };
        lupa.Classes.Add("lupa-busqueda-socio");
        _botonBuscar = new Button
        {
            Name = "BotonBuscarSocio",
            Content = lupa,
            Focusable = false,
            Cursor = new Cursor(StandardCursorType.Hand),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 2),
        };
        AutomationProperties.SetName(_botonBuscar, "Buscar");
        ToolTip.SetTip(_botonBuscar, "Buscar (Enter)");
        if (_observaConfirmacion)
        {
            _botonBuscar.Click += AlPulsarBuscar;
        }

        entrada.SetCurrentValue(TextBox.InnerLeftContentProperty, _botonBuscar);
        if (e.NameScope.Find<Popup>("PART_Popup") is { } popup)
        {
            popup.ShouldUseOverlayLayer = true;
            popup.OverlayInputPassThroughElement = _botonBuscar;
        }
    }

    private bool _observaConfirmacion;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _observaConfirmacion = true;
        if (_botonBuscar is not null)
        {
            _botonBuscar.Click += AlPulsarBuscar;
        }
        if (_adaptador is not null)
        {
            _adaptador.Commit += AlConfirmar;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _observaConfirmacion = false;
        DesconectarBotonBuscar();
        if (_adaptador is not null)
        {
            _adaptador.Commit -= AlConfirmar;
        }

        base.OnDetachedFromVisualTree(e);
    }

    protected override ISelectionAdapter? GetSelectionAdapterPart(INameScope nameScope)
    {
        if (_adaptador is not null)
        {
            _adaptador.Commit -= AlConfirmar;
        }

        _adaptador = base.GetSelectionAdapterPart(nameScope);
        if (_observaConfirmacion && _adaptador is not null)
        {
            _adaptador.Commit += AlConfirmar;
        }

        return _adaptador;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!e.Handled && IsEnabled && e.Key == Key.Enter
            && (!IsDropDownOpen || _adaptador?.SelectedItem is not OpcionBusquedaSocio))
        {
            e.Handled = true;
            ConfirmarTexto();
            return;
        }

        base.OnKeyDown(e);
    }

    private void DesconectarBotonBuscar()
    {
        if (_botonBuscar is not null)
        {
            _botonBuscar.Click -= AlPulsarBuscar;
        }
    }

    private void AlPulsarBuscar(object? sender, RoutedEventArgs e)
    {
        if (IsDropDownOpen && _adaptador?.SelectedItem is OpcionBusquedaSocio opcion)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
            SocioConfirmado?.Invoke(opcion);
        }
        else
        {
            ConfirmarTexto();
        }
    }

    private void ConfirmarTexto()
    {
        var texto = Text;
        SetCurrentValue(IsDropDownOpenProperty, false);
        TextoConfirmado?.Invoke(texto);
    }

    private void AlConfirmar(object? sender, RoutedEventArgs e)
    {
        if (_adaptador?.SelectedItem is OpcionBusquedaSocio opcion)
        {
            SocioConfirmado?.Invoke(opcion);
        }
    }
}
