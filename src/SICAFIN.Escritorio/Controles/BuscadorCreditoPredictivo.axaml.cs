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

/// <summary>Entrada predictiva de crédito con confirmación explícita de sugerencia o texto.</summary>
public sealed partial class BuscadorCreditoPredictivo : UserControl
{
    public static readonly StyledProperty<BuscadorCreditoPredictivoViewModel?> ModeloProperty =
        AvaloniaProperty.Register<BuscadorCreditoPredictivo, BuscadorCreditoPredictivoViewModel?>(nameof(Modelo));

    private int _revision;

    public BuscadorCreditoPredictivo() => InitializeComponent();

    public BuscadorCreditoPredictivoViewModel? Modelo
    {
        get => GetValue(ModeloProperty);
        set => SetValue(ModeloProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Entrada.CreditoConfirmado += AlConfirmarCredito;
        Entrada.TextoConfirmado += AlConfirmarTexto;
        Entrada.TextoEditado += AlEditarTexto;
        Entrada.AsyncPopulator = SugerirAsync;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _revision++;
        Entrada.CreditoConfirmado -= AlConfirmarCredito;
        Entrada.TextoConfirmado -= AlConfirmarTexto;
        Entrada.TextoEditado -= AlEditarTexto;
        Entrada.SetCurrentValue(AutoCompleteBox.IsDropDownOpenProperty, false);
        Entrada.AsyncPopulator = null;
        Entrada.ItemsSource = null;
        Modelo?.CancelarConsultas();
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
        return revision == _revision && ReferenceEquals(Modelo, modelo)
            && string.Equals(Entrada.Text, texto, StringComparison.Ordinal) ? opciones : [];
    }

    private void AlEditarTexto(string? texto)
    {
        _revision++;
        Entrada.ItemsSource = null;
        Modelo?.NotificarEdicionTexto(texto);
    }

    private void AlConfirmarCredito(OpcionBusquedaCredito opcion)
    {
        var revision = ++_revision;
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
        if (Modelo is not { } modelo)
        {
            return;
        }
        if (modelo.TieneBusquedaTexto)
        {
            _ = EjecutarConfirmacionAsync(() => modelo.BuscarTextoAsync(texto));
        }
        else
        {
            Entrada.BuscarPorTexto(texto);
        }
    }

    private static async Task EjecutarConfirmacionAsync(Func<Task> confirmar)
    {
        try { await confirmar(); }
        catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException)
        {
        }
        catch (Exception error)
        {
            Trace.TraceError("No se pudo confirmar la búsqueda de crédito ({0}).", error.GetType().Name);
        }
    }
}

/// <summary>AutoCompleteBox con lupa de confirmación y edición observable.</summary>
public sealed class EntradaPredictivaCredito : AutoCompleteBox
{
    private static readonly Cursor CursorBuscar = new(StandardCursorType.Hand);
    private CancellationTokenSource? _busquedaCts;
    private ISelectionAdapter? _adaptador;
    private Button? _botonBuscar;
    private TextBox? _entrada;
    private bool _observaConfirmacion;
    private int _revision;

    internal event Action<OpcionBusquedaCredito>? CreditoConfirmado;
    internal event Action<string?>? TextoConfirmado;
    internal event Action<string?>? TextoEditado;

    protected override Type StyleKeyOverride => typeof(AutoCompleteBox);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DesconectarBoton();
        DesconectarEntrada();
        if (_adaptador is not null)
        {
            _adaptador.Commit -= AlConfirmar;
        }

        _adaptador = null;
        _entrada = null;
        _botonBuscar = null;
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<TextBox>("PART_TextBox") is not { } entrada)
        {
            return;
        }
        _entrada = entrada;
        entrada.SetCurrentValue(TextBox.MaxLengthProperty, 200);
        var icono = new PathIcon
        {
            Name = "LupaBusquedaCredito",
            Data = IconosSicafin.ObtenerGeometria(IconoSicafin.Buscar),
            Width = 18,
            Height = 18,
            IsHitTestVisible = false,
        };
        _botonBuscar = new Button
        {
            Name = "BotonBuscarCredito",
            Content = icono,
            Focusable = false,
            Cursor = CursorBuscar,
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
        if (_observaConfirmacion)
        {
            entrada.TextChanged += AlCambiarTexto;
        }
        entrada.SetCurrentValue(TextBox.InnerLeftContentProperty, _botonBuscar);
        if (e.NameScope.Find<Popup>("PART_Popup") is { } popup)
        {
            popup.ShouldUseOverlayLayer = true;
            popup.OverlayInputPassThroughElement = _botonBuscar;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _observaConfirmacion = true;
        if (_entrada is not null)
        {
            _entrada.TextChanged += AlCambiarTexto;
        }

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
        _revision++;
        _busquedaCts?.Cancel();
        DesconectarBoton();
        DesconectarEntrada();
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
            && (!IsDropDownOpen || _adaptador?.SelectedItem is not OpcionBusquedaCredito))
        {
            e.Handled = true;
            ConfirmarTexto();
            return;
        }
        base.OnKeyDown(e);
    }

    private void AlCambiarTexto(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox { IsFocused: true } caja
            || (_adaptador?.SelectedItem is OpcionBusquedaCredito seleccionada
                && string.Equals(seleccionada.Etiqueta, caja.Text, StringComparison.Ordinal)))
        {
            return;
        }

        _revision++;
        _busquedaCts?.Cancel();
        TextoEditado?.Invoke(caja.Text);
    }

    private void DesconectarBoton()
    {
        if (_botonBuscar is not null)
        {
            _botonBuscar.Click -= AlPulsarBuscar;
        }
    }
    private void DesconectarEntrada()
    {
        if (_entrada is null)
        {
            return;
        }
        _entrada.TextChanged -= AlCambiarTexto;
    }
    private void AlPulsarBuscar(object? sender, RoutedEventArgs e)
    {
        if (IsDropDownOpen && _adaptador?.SelectedItem is OpcionBusquedaCredito opcion)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
            CreditoConfirmado?.Invoke(opcion);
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
    internal void BuscarPorTexto(string? texto)
    {
        if (!string.IsNullOrWhiteSpace(texto) && AsyncPopulator is not null)
        {
            _ = BuscarYMostrarAsync(texto);
        }
    }
    private async Task BuscarYMostrarAsync(string texto)
    {
        var revision = ++_revision;
        _busquedaCts?.Cancel();
        using var cancelacion = new CancellationTokenSource();
        _busquedaCts = cancelacion;
        try
        {
            var resultados = (await AsyncPopulator!(texto, cancelacion.Token)).ToArray();
            if (revision == _revision && _observaConfirmacion && string.Equals(Text, texto, StringComparison.Ordinal))
            {
                ItemsSource = resultados;
                SetCurrentValue(IsDropDownOpenProperty, resultados.Length > 0);
            }
        }
        catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException)
        {
        }
        catch (Exception error) when (error is not (OperationCanceledException or ObjectDisposedException))
        {
            Trace.TraceError("No se pudo mostrar la búsqueda de crédito ({0}).", error.GetType().Name);
        }
        finally
        {
            if (ReferenceEquals(_busquedaCts, cancelacion))
            {
                _busquedaCts = null;
            }
        }
    }
    private void AlConfirmar(object? sender, RoutedEventArgs e)
    {
        if (_adaptador?.SelectedItem is OpcionBusquedaCredito opcion)
        {
            CreditoConfirmado?.Invoke(opcion);
        }
    }
}
