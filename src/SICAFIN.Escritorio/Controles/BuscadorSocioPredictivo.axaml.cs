using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Utils;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.MarkupExtensions;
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
        Entrada.SocioConfirmado += AlConfirmarSocio;
        Entrada.TextoConfirmado += AlConfirmarTexto;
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
        Entrada.AsyncPopulator = SugerirAsync;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _revision++;
        Entrada.IsDropDownOpen = false;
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
        Dispatcher.UIThread.Post(async () =>
        {
            if (revision == _revision && Modelo is { } modelo)
            {
                await modelo.SeleccionarAsync(opcion);
            }
        });
    }

    private async void AlConfirmarTexto(string? texto)
    {
        _revision++;
        if (Modelo is { } modelo)
        {
            await modelo.BuscarTextoAsync(texto);
        }
    }
}

/// <summary>Distingue la confirmación de una sugerencia del resaltado con las flechas.</summary>
public sealed class EntradaPredictivaSocio : AutoCompleteBox
{
    private ISelectionAdapter? _adaptador;

    internal event Action<OpcionBusquedaSocio>? SocioConfirmado;
    internal event Action<string?>? TextoConfirmado;

    protected override Type StyleKeyOverride => typeof(AutoCompleteBox);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<TextBox>("PART_TextBox") is not { } entrada)
        {
            return;
        }

        // La plantilla de AutoCompleteBox configura su propia caja de texto.
        // Aplique en esa parte los mismos recursos que usa una entrada normal.
        entrada.Bind(TextBox.CornerRadiusProperty, new DynamicResourceExtension("RadioMediano"));
        entrada.Bind(TextBox.PaddingProperty, new DynamicResourceExtension("RellenoControl"));
        entrada.Bind(TextBox.BackgroundProperty, new DynamicResourceExtension("ColorFondoEntrada"));
        entrada.Bind(TextBox.MinHeightProperty, new DynamicResourceExtension("AltoMinimoControl"));
        entrada.SetCurrentValue(TextBox.MaxLengthProperty, 200);
        var lupa = new PathIcon
        {
            Name = "LupaBusquedaSocio",
            Data = IconosSicafin.ObtenerGeometria(IconoSicafin.Buscar),
            Width = 18,
            Height = 18,
            Margin = new Thickness(10, 0, 0, 0),
            IsHitTestVisible = false,
        };
        lupa.Bind(PathIcon.ForegroundProperty, new DynamicResourceExtension("ColorTextoSecundario"));
        entrada.SetCurrentValue(TextBox.InnerLeftContentProperty, lupa);
    }

    protected override ISelectionAdapter? GetSelectionAdapterPart(INameScope nameScope)
    {
        if (_adaptador is not null)
        {
            _adaptador.Commit -= AlConfirmar;
        }

        _adaptador = base.GetSelectionAdapterPart(nameScope);
        if (_adaptador is not null)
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
            var texto = Text;
            e.Handled = true;
            IsDropDownOpen = false;
            TextoConfirmado?.Invoke(texto);
            return;
        }

        base.OnKeyDown(e);
    }

    private void AlConfirmar(object? sender, RoutedEventArgs e)
    {
        if (_adaptador?.SelectedItem is OpcionBusquedaSocio opcion)
        {
            SocioConfirmado?.Invoke(opcion);
        }
    }
}
