using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;
using Material.Icons;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Convertidores;

namespace SICAFIN.Escritorio.Controles.Navegacion;

/// <summary>Panel lateral de navegación institucional con soporte expandido y compacto.</summary>
public sealed partial class BarraLateral : UserControl
{
    private static readonly ConcurrentDictionary<MaterialIconKind, Geometry> GeometriasMaterial = new();
    private MainWindowViewModel? _modelo;
    private bool _adjunto;
    private bool _sincronizandoSeleccion;
    private bool _sincronizacionSeleccionPendiente;

    /// <summary>Inicializa la barra lateral.</summary>
    public BarraLateral()
    {
        InitializeComponent();
        NavegacionLateral.LayoutUpdated += AlActualizarLayoutNavegacion;
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        VincularModelo();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        DesvincularModelo();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty && _adjunto)
        {
            VincularModelo();
        }
    }

    private void VincularModelo()
    {
        DesvincularModelo();

        _modelo = DataContext as MainWindowViewModel;
        if (_modelo is not null)
        {
            _modelo.PropertyChanged += AlCambiarPropiedadModelo;
        }

        ReconstruirMenu();
    }

    private void DesvincularModelo()
    {
        if (_modelo is not null)
        {
            _modelo.PropertyChanged -= AlCambiarPropiedadModelo;
        }

        _modelo = null;
    }

    private void AlCambiarPropiedadModelo(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.ElementosMenuLateral)
            or nameof(MainWindowViewModel.PantallasBarraLateral))
        {
            ReconstruirMenu();
            return;
        }

        if (e.PropertyName is nameof(MainWindowViewModel.PantallaActiva)
            or nameof(MainWindowViewModel.SeccionAbierta)
            && !_sincronizacionSeleccionPendiente)
        {
            SincronizarSeleccion();
        }
    }

    private void ReconstruirMenu()
    {
        var items = new List<object>();
        if (_modelo is not null)
        {
            if (_modelo.TieneElementosMenuLateral)
            {
                items.Add(new FANavigationViewItemHeader { Content = "Menú principal" });
                foreach (var elemento in _modelo.ElementosMenuLateral)
                {
                    items.Add(CrearItemMenu(elemento));
                }
            }

            if (_modelo.TienePantallasBarraLateral)
            {
                items.Add(new FANavigationViewItemHeader { Content = "Módulos operativos" });
                foreach (var pantalla in _modelo.PantallasBarraLateral)
                {
                    items.Add(CrearItemPantalla(pantalla));
                }
            }
        }

        _sincronizandoSeleccion = true;
        try
        {
            NavegacionLateral.SelectedItem = null;
            NavegacionLateral.MenuItems = items;
        }
        finally
        {
            _sincronizandoSeleccion = false;
        }

        // FluentAvalonia anima la selección contra el indicador visual ya realizado; si se
        // asigna SelectedItem antes del layout, reintenta indefinidamente. Se difiere al
        // primer LayoutUpdated para que los contenedores existan.
        _sincronizacionSeleccionPendiente = true;
    }

    private void AlActualizarLayoutNavegacion(object? sender, EventArgs e)
    {
        if (!_sincronizacionSeleccionPendiente || _sincronizandoSeleccion || _modelo is null)
        {
            return;
        }

        _sincronizacionSeleccionPendiente = false;
        SincronizarSeleccion();
    }

    private static FANavigationViewItem CrearItemMenu(ElementoMenuLateral elemento)
    {
        var item = new FANavigationViewItem
        {
            Content = elemento.Titulo,
            IconSource = CrearFuenteIcono(elemento.Icono),
            Tag = elemento,
        };
        AutomationProperties.SetName(item, elemento.Titulo);
        return item;
    }

    private static FANavigationViewItem CrearItemPantalla(IPantalla pantalla)
    {
        var item = new FANavigationViewItem
        {
            Content = pantalla.Titulo,
            Tag = pantalla,
        };
        AutomationProperties.SetName(item, pantalla.Titulo);

        if (ModuloAIconoConverter.Instancia.Convert(pantalla.Modulo, typeof(Geometry), null, CultureInfo.CurrentCulture) is Geometry geometria)
        {
            item.IconSource = new FAPathIconSource { Data = geometria };
        }

        return item;
    }

    private void SincronizarSeleccion()
    {
        if (_sincronizandoSeleccion || _modelo is null)
        {
            return;
        }

        _sincronizandoSeleccion = true;
        try
        {
            FANavigationViewItem? seleccionado = null;
            foreach (var item in NavegacionLateral.MenuItems.OfType<FANavigationViewItem>())
            {
                var esSeleccionado = item.Tag switch
                {
                    ElementoMenuLateral elemento => elemento.Seleccionado,
                    IPantalla pantalla => _modelo.SeccionAbierta is null
                        && ReferenceEquals(_modelo.PantallaActiva, pantalla),
                    _ => false,
                };
                if (esSeleccionado)
                {
                    seleccionado ??= item;
                }
            }

            NavegacionLateral.SelectedItem = seleccionado;
        }
        finally
        {
            _sincronizandoSeleccion = false;
        }
    }

    private void AlInvocarItem(object? sender, FANavigationViewItemInvokedEventArgs e)
    {
        if (_sincronizandoSeleccion || _modelo is null || e.InvokedItemContainer is not FANavigationViewItem contenedor)
        {
            return;
        }

        switch (contenedor.Tag)
        {
            case ElementoMenuLateral elemento:
                _modelo.AbrirElementoLateralCommand.Execute(elemento);
                break;
            case IPantalla pantalla:
                _modelo.AbrirPantallaCommand.Execute(pantalla);
                break;
        }

        if (!_sincronizacionSeleccionPendiente)
        {
            SincronizarSeleccion();
        }
    }

    private static FAPathIconSource CrearFuenteIcono(MaterialIconKind icono) =>
        new() { Data = ObtenerGeometriaMaterial(icono) };

    private static Geometry ObtenerGeometriaMaterial(MaterialIconKind icono) =>
        GeometriasMaterial.GetOrAdd(icono, static kind =>
            Geometry.Parse(MaterialIconDataProvider.GetData(kind)));
}
