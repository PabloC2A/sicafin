using System.ComponentModel;
using SICAFIN.Desktop.ViewModels.Inicio;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.Input;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Controls.Layout;

namespace SICAFIN.Desktop.Views.Inicio;

public sealed partial class InicioView : UserControl
{
    private InicioViewModel? _viewModel;
    private Control? _ultimoFoco;

    public InicioView()
    {
        InitializeComponent();
        AddHandler(GotFocusEvent, (_, e) => _ultimoFoco = e.Source as Control);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) AjustarDistribucion();
        if (change.Property == DataContextProperty && this.IsAttachedToVisualTree()) VincularModelo();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        VincularModelo();
        foreach (var tarjeta in TarjetasAdaptables()) tarjeta.PropertyChanged += CambiarVisibilidad;
        AjustarDistribucion();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= CambiarModelo;
        _viewModel = null;
        _ultimoFoco = null;
        foreach (var tarjeta in TarjetasAdaptables()) tarjeta.PropertyChanged -= CambiarVisibilidad;
        base.OnDetachedFromVisualTree(e);
    }

    private void VincularModelo()
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= CambiarModelo;
        _viewModel = DataContext as InicioViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += CambiarModelo;
    }

    private void CambiarModelo(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InicioViewModel.BloquesVisibles))
            Dispatcher.UIThread.Post(ActualizarPresentacion);
    }

    private IEnumerable<Control> TarjetasAdaptables() => this.GetVisualDescendants()
        .OfType<UniformGrid>().SelectMany(g => g.Children);

    private void CambiarVisibilidad(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty) Dispatcher.UIThread.Post(ActualizarPresentacion);
    }

    private void ActualizarPresentacion()
    {
        AjustarDistribucion();
        var foco = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        var anterior = _ultimoFoco;
        if (anterior is not null && anterior != this
            && (!anterior.IsEffectivelyVisible || !anterior.IsEffectivelyEnabled)
            && (foco is null || foco == anterior))
            Focus();
    }

    private void AjustarDistribucion()
    {
        var ancho = Bounds.Width;
        if (ancho <= 0) return;
        if (this.FindControl<AdaptiveFieldsGrid>("FiltrosPeriodo") is { } filtros)
            filtros.MaxColumns = ancho >= 860 ? 4 : 2;
        AjustarTarjetas("KpiGrid", Math.Clamp((int)(ancho / 198), 1, 5), 12);
        AjustarTarjetas("DetailKpiGrid", ancho >= 1050 ? 4 : ancho >= 500 ? 2 : 1, 12);
        var finanzasEnDosColumnas = ancho >= 850 && _viewModel is { VerFlujo: true, VerMora: true };
        var anchoFlujo = finanzasEnDosColumnas ? (ancho - 14) / 2 : ancho;
        AjustarTarjetas("FlowKpiGrid", anchoFlujo >= 460 ? 3 : 1, 10);
        AjustarTarjetas("AnalisisGrid", ancho >= 650 ? 2 : 1, 12);
        AjustarTarjetas("ComplementosGrid", ancho >= 950 ? 3 : ancho >= 560 ? 2 : 1, 12);
        foreach (var nombre in new[] { "PrincipalGrid", "CajaGrid", "FinanzasGrid" })
            AjustarTarjetas(nombre, ancho >= 850 ? 2 : 1, 14);
    }

    private void AjustarTarjetas(string nombre, int columnas, double espacio)
    {
        if (this.FindControl<UniformGrid>(nombre) is not { } grid) return;
        var controles = grid.Children.Where(c => c.IsVisible).ToArray();
        columnas = Math.Clamp(controles.Length, 1, columnas);
        grid.Columns = columnas;
        for (var i = 0; i < controles.Length; i++)
        {
            var columna = i % columnas;
            var izquierda = espacio * columna / columnas;
            var derecha = espacio * (columnas - 1 - columna) / columnas;
            var abajo = i / columnas < (controles.Length - 1) / columnas ? espacio : 0;
            controles[i].Margin = new Thickness(izquierda, 0, derecha, abajo);
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
