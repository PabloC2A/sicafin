using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Convertidores;

namespace SICAFIN.Escritorio.Controles.Navegacion;

/// <summary>Panel lateral de navegación institucional con soporte expandido y compacto.</summary>
public sealed partial class BarraLateral : UserControl
{
    private MainWindowViewModel? _modelo;
    private bool _adjunto;
    private bool _sincronizandoSeleccion;
    private bool _sincronizacionSeleccionPendiente;

    /// <summary>Inicializa la barra lateral.</summary>
    public BarraLateral()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        VincularModelo(diferirSeleccion: true);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        CancelarSincronizacionDiferida();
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

    private void VincularModelo(bool diferirSeleccion = false)
    {
        DesvincularModelo();

        _modelo = DataContext as MainWindowViewModel;
        if (_modelo is not null)
        {
            _modelo.PropertyChanged += AlCambiarPropiedadModelo;
        }

        ReconstruirMenu(diferirSeleccion);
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

    private void ReconstruirMenu(bool diferirSeleccion = false)
    {
        var elementos = _modelo?.ElementosMenuLateral ?? [];
        var pantallas = _modelo?.PantallasBarraLateral ?? [];
        if (ReutilizarItems(elementos, pantallas))
        {
            if (diferirSeleccion && elementos.Count + pantallas.Count > 0)
            {
                DiferirSincronizacion();
            }
            else if (!_sincronizacionSeleccionPendiente)
            {
                SincronizarSeleccion();
            }

            return;
        }

        CancelarSincronizacionDiferida();
        var items = new List<object>();
        if (_modelo is not null)
        {
            if (_modelo.TieneElementosMenuLateral)
            {
                items.Add(new FANavigationViewItemHeader { Content = "Menú principal" });
                foreach (var elemento in elementos)
                {
                    items.Add(CrearItemMenu(elemento));
                }
            }

            if (_modelo.TienePantallasBarraLateral)
            {
                items.Add(new FANavigationViewItemHeader { Content = "Módulos operativos" });
                foreach (var pantalla in pantallas)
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
        if (_modelo is not null && items.Count > 0)
        {
            DiferirSincronizacion();
        }
    }

    private bool ReutilizarItems(IReadOnlyList<ElementoMenuLateral> elementos, IReadOnlyList<IPantalla> pantallas)
    {
        var actuales = NavegacionLateral.MenuItems.OfType<FANavigationViewItem>().ToArray();
        if (actuales.Length != elementos.Count + pantallas.Count)
        {
            return false;
        }

        for (var indice = 0; indice < elementos.Count; indice++)
        {
            if (actuales[indice].Tag is not ElementoMenuLateral anterior
                || !string.Equals(anterior.Clave, elementos[indice].Clave, StringComparison.Ordinal)
                || !string.Equals(anterior.Titulo, elementos[indice].Titulo, StringComparison.Ordinal))
            {
                return false;
            }
        }

        for (var indice = 0; indice < pantallas.Count; indice++)
        {
            if (!ReferenceEquals(actuales[elementos.Count + indice].Tag, pantallas[indice]))
            {
                return false;
            }
        }

        for (var indice = 0; indice < elementos.Count; indice++)
        {
            var item = actuales[indice];
            var elemento = elementos[indice];
            if (item.Tag is ElementoMenuLateral anterior && anterior.Icono != elemento.Icono)
            {
                item.IconSource = FuentesIconoMaterial.Crear(elemento.Icono);
            }

            item.Tag = elemento;
        }

        return true;
    }

    private void DiferirSincronizacion()
    {
        if (!_sincronizacionSeleccionPendiente)
        {
            _sincronizacionSeleccionPendiente = true;
            NavegacionLateral.LayoutUpdated += AlActualizarLayoutNavegacion;
        }
    }

    private void CancelarSincronizacionDiferida()
    {
        if (_sincronizacionSeleccionPendiente)
        {
            NavegacionLateral.LayoutUpdated -= AlActualizarLayoutNavegacion;
            _sincronizacionSeleccionPendiente = false;
        }
    }

    private void AlActualizarLayoutNavegacion(object? sender, EventArgs e)
    {
        if (!_sincronizacionSeleccionPendiente || _sincronizandoSeleccion || _modelo is null)
        {
            return;
        }

        CancelarSincronizacionDiferida();
        SincronizarSeleccion();
    }

    private static FANavigationViewItem CrearItemMenu(ElementoMenuLateral elemento)
    {
        var item = new FANavigationViewItem
        {
            Content = elemento.Titulo,
            IconSource = FuentesIconoMaterial.Crear(elemento.Icono),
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

        if (ModuloAIconoConverter.Instancia.Convert(pantalla.Modulo, typeof(Geometry), null, CultureInfo.InvariantCulture) is Geometry geometria)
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

            if (!ReferenceEquals(NavegacionLateral.SelectedItem, seleccionado))
            {
                NavegacionLateral.SelectedItem = seleccionado;
            }
        }
        finally
        {
            _sincronizandoSeleccion = false;
        }
    }

    private void AlInvocarItem(object? sender, FANavigationViewItemInvokedEventArgs e)
    {
        if (_sincronizandoSeleccion || !_adjunto || _modelo is not { } modelo
            || e.InvokedItemContainer is not FANavigationViewItem contenedor)
        {
            return;
        }

        var destino = contenedor.Tag;
        // Deje que NavigationView termine ItemInvoked antes de cambiar sus elementos.
        Dispatcher.UIThread.Post(() =>
        {
            if (!_adjunto || !ReferenceEquals(modelo, _modelo)
                || !NavegacionLateral.MenuItems.Contains(contenedor))
            {
                return;
            }

            switch (destino)
            {
                case ElementoMenuLateral elemento when modelo.AbrirElementoLateralCommand.CanExecute(elemento):
                    modelo.AbrirElementoLateralCommand.Execute(elemento);
                    break;
                case IPantalla pantalla when modelo.AbrirPantallaCommand.CanExecute(pantalla):
                    modelo.AbrirPantallaCommand.Execute(pantalla);
                    break;
            }

            if (!_sincronizacionSeleccionPendiente)
            {
                SincronizarSeleccion();
            }
        });
    }
}
