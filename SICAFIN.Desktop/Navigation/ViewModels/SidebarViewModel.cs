using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Presentation.Validation;

namespace SICAFIN.Desktop.Navigation.ViewModels;

/// <summary>
/// Menú lateral plano estilo Mifos (Main Items con icono + texto, sin acordeones):
/// solo los módulos de SICAFIN. El detalle vive en la topbar y las portadas.
/// Paleta SICAFIN intacta (vista con bloque de accesos + lista plana).
/// Solo muestra las entradas cuya ruta autoriza <c>puedeNavegar</c> (RBAC de la sesión).
/// </summary>
public sealed partial class SidebarViewModel : ObservableViewModel
{
    private int _solicitudNavegacion;
    public event Action<string>? ItemSelected;
    public event Action? LogoutRequested;

    public SidebarViewModel(string userName, string userRole, Func<string, bool> puedeNavegar)
    {
        ArgumentNullException.ThrowIfNull(puedeNavegar);

        VersionTexto = $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}";
        ActualizarSesion(userName, userRole, puedeNavegar);
    }

    public void ActualizarSesion(string userName, string userRole, Func<string, bool> puedeNavegar)
    {
        ArgumentNullException.ThrowIfNull(puedeNavegar);
        UserName = userName;
        UserRole = string.IsNullOrEmpty(userRole) ? "Usuario" : userRole;
        UserInitial = string.IsNullOrEmpty(userName) ? "?" : userName[..1].ToUpperInvariant();
        PuedeConfigurar = new[]
        {
            Rutas.UsuariosSistema, Rutas.RolesPermisos, Rutas.Personal,
            Rutas.Productos, Rutas.Sucursales, Rutas.TerminalesCaja,
            Rutas.ConfiguracionGeneral,
        }.Any(puedeNavegar);
        _solicitudNavegacion++;
        AccesosRapidos.Clear();
        FlatItems.Clear();

        NavigationItem[] accesos =
        [
            new NavigationItem("Ventanilla", Rutas.TurnoCaja, iconKey: MaterialIconKind.CashRegister),
            new NavigationItem("Cobro de cuota", Rutas.CobroCredito, iconKey: MaterialIconKind.CashCheck),
            new NavigationItem("Solicitud de crédito", Rutas.SolicitudCredito, iconKey: MaterialIconKind.CreditCardPlusOutline),
        ];
        foreach (var acceso in accesos.Where(a => puedeNavegar(a.RouteKey)))
        {
            AccesosRapidos.Add(acceso);
        }

        AddSection(puedeNavegar, new NavigationSection("Menú principal", new[]
        {
            new NavigationItem("Inicio", Rutas.Inicio, isSelected: true, iconKey: MaterialIconKind.HomeOutline),
            new NavigationItem("Socios", Rutas.Socios, iconKey: MaterialIconKind.AccountMultipleOutline),
            new NavigationItem("Créditos", Rutas.Creditos, iconKey: MaterialIconKind.CreditCardOutline),
            new NavigationItem("Ahorros", Rutas.Ahorros, iconKey: MaterialIconKind.PiggyBankOutline),
            new NavigationItem("Aportes", Rutas.Aportes, iconKey: MaterialIconKind.HandshakeOutline),
            new NavigationItem("Ventanilla", Rutas.TurnoCaja, iconKey: MaterialIconKind.CashRegister),
            new NavigationItem("Cobro de cuota", Rutas.CobroCredito, iconKey: MaterialIconKind.CashCheck),
        }));
    }

    [ObservableProperty] private string _userName = string.Empty;
    [ObservableProperty] private string _userRole = string.Empty;
    [ObservableProperty] private string _userInitial = string.Empty;

    /// <summary>
    /// El engranaje del bloque usuario solo se muestra si la sesión puede abrir
    /// el módulo de configuración (<c>Rutas.Administracion</c>, solo-sesión).
    /// </summary>
    [ObservableProperty] private bool _puedeConfigurar;

    /// <summary>
    /// Versión corta para el pie delgado del sidebar (estilo Mifos: sin tarjeta).
    /// </summary>
    public string VersionTexto { get; }
    public ObservableCollection<object> FlatItems { get; } = new();
    public ObservableCollection<NavigationItem> AccesosRapidos { get; } = new();

    [ObservableProperty]
    private bool _isCollapsed;

    /// <summary>
    /// Inverso de IsCollapsed para bindings (Avalonia no niega en XAML).
    /// </summary>
    public bool IsExpanded => !IsCollapsed;

    public double SidebarWidth => IsCollapsed ? 64 : 240;

    /// <summary>
    /// Margen derecho del icono de cada item: reserva espacio para el texto en
    /// expandido; en colapsado es 0 para que el icono quede centrado (64px).
    /// </summary>
    public Thickness MargenIconoNav => IsCollapsed ? new Thickness(0) : new Thickness(0, 0, 14, 0);

    partial void OnIsCollapsedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsExpanded));
        OnPropertyChanged(nameof(SidebarWidth));
        OnPropertyChanged(nameof(MargenIconoNav));
        OnPropertyChanged(nameof(ToggleText));
        if (value)
        {
            foreach (var item in FlatItems.OfType<NavigationItem>())
            {
                CollapseAll(item);
            }
        }
    }

    public string ToggleText => IsCollapsed ? "Expandir menú principal" : "Contraer menú principal";

    private static void CollapseAll(NavigationItem item)
    {
        item.IsExpanded = false;
        foreach (var child in item.Children)
        {
            CollapseAll(child);
        }
    }

    private void AddSection(Func<string, bool> puedeNavegar, NavigationSection section)
    {
        FlatItems.Add(section);
        foreach (var item in section.Items.Where(i => puedeNavegar(i.RouteKey)))
        {
            FlatItems.Add(item);
        }
    }

    private static void DeselectAllAndSelect(IEnumerable<NavigationItem> items, string routeKey)
    {
        foreach (var item in items)
        {
            item.IsSelected = item.RouteKey == routeKey;
            DeselectAllAndSelect(item.Children, routeKey);
        }
    }

    public void SelectItem(string routeKey)
    {
        _solicitudNavegacion++;
        DeselectAllAndSelect(FlatItems.OfType<NavigationItem>(), routeKey);
        DeselectAllAndSelect(AccesosRapidos, routeKey);
    }

    private static NavigationItem? FindItem(IEnumerable<NavigationItem> items, string routeKey)
    {
        foreach (var item in items)
        {
            if (item.RouteKey == routeKey)
            {
                return item;
            }

            var found = FindItem(item.Children, routeKey);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    [RelayCommand]
    private void Navigate(string routeKey)
    {
        var clickedItem = FindItem(FlatItems.OfType<NavigationItem>(), routeKey)
            ?? AccesosRapidos.FirstOrDefault(a => a.RouteKey.Equals(routeKey, StringComparison.OrdinalIgnoreCase));
        if (clickedItem is null && !string.Equals(routeKey, Rutas.Administracion, StringComparison.OrdinalIgnoreCase))
            return;

        // Reabrir la entrada activa recreaba la vista y repetía sus consultas.
        if (clickedItem is { IsSelected: true }) return;

        SelectItem(routeKey);
        var solicitud = _solicitudNavegacion;
        if (Avalonia.Application.Current is not null && Dispatcher.UIThread.CheckAccess())
        {
            // Permite pintar la selección antes de construir la pantalla destino.
            // Los clics rápidos conservan únicamente el último destino solicitado.
            Dispatcher.UIThread.Post(() =>
            {
                if (solicitud == _solicitudNavegacion) ItemSelected?.Invoke(routeKey);
            }, DispatcherPriority.Background);
        }
        else
        {
            ItemSelected?.Invoke(routeKey);
        }
    }

    [RelayCommand]
    private void Logout()
    {
        _solicitudNavegacion++;
        LogoutRequested?.Invoke();
    }
}
