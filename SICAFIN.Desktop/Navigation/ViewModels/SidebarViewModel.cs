using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System;
using Avalonia;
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
    public event Action<string>? ItemSelected;
    public event Action? LogoutRequested;

    public SidebarViewModel(string userName, string userRole, Func<string, bool> puedeNavegar)
    {
        ArgumentNullException.ThrowIfNull(puedeNavegar);

        UserName = userName;
        UserRole = string.IsNullOrEmpty(userRole) ? "Usuario" : userRole;
        UserInitial = string.IsNullOrEmpty(userName) ? "?" : userName[..1].ToUpperInvariant();
        VersionTexto = $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}";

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
            new NavigationItem("Inicio", Rutas.Dashboard, isSelected: true, iconKey: MaterialIconKind.HomeOutline),
            new NavigationItem("Socios", Rutas.Socios, iconKey: MaterialIconKind.AccountMultipleOutline),
            new NavigationItem("Créditos", Rutas.Creditos, iconKey: MaterialIconKind.CreditCardOutline),
            new NavigationItem("Ahorros", Rutas.Ahorros, iconKey: MaterialIconKind.PiggyBankOutline),
            new NavigationItem("Aportes", Rutas.Aportes, iconKey: MaterialIconKind.HandshakeOutline),
            new NavigationItem("Ventanilla", Rutas.TurnoCaja, iconKey: MaterialIconKind.CashRegister),
            new NavigationItem("Cobro de cuota", Rutas.CobroCredito, iconKey: MaterialIconKind.CashCheck),
            new NavigationItem("Movimientos contables", Rutas.LibroDiario, iconKey: MaterialIconKind.BookOpenPageVariantOutline),
        }));
    }

    public string UserName { get; }
    public string UserRole { get; }
    public string UserInitial { get; }

    /// <summary>
    /// Versión corta para el pie delgado del sidebar (estilo Mifos: sin tarjeta).
    /// </summary>
    public string VersionTexto { get; }
    public ObservableCollection<object> FlatItems { get; } = new();
    public ObservableCollection<NavigationItem> AccesosRapidos { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    public IEnumerable<object> ItemsVisibles
    {
        get
        {
            var operaciones = FlatItems.OfType<NavigationItem>();
            if (string.IsNullOrWhiteSpace(SearchText)) return operaciones;
            var filtro = SearchText.Trim();
            return operaciones.Where(item => item.Title.Contains(filtro, StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool SinResultados => !ItemsVisibles.OfType<NavigationItem>().Any();

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(ItemsVisibles));
        OnPropertyChanged(nameof(SinResultados));
    }

    [RelayCommand]
    private void AbrirPrimerResultado()
    {
        var primero = ItemsVisibles.OfType<NavigationItem>().FirstOrDefault();
        if (primero is null) return;
        Navigate(primero.RouteKey);
        SearchText = string.Empty;
    }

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
        if (value)
        {
            foreach (var item in FlatItems.OfType<NavigationItem>())
            {
                CollapseAll(item);
            }
        }
    }

    [RelayCommand]
    private void ToggleCollapse() => IsCollapsed = !IsCollapsed;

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
        OnPropertyChanged(nameof(ItemsVisibles));
        OnPropertyChanged(nameof(SinResultados));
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
        DeselectAllAndSelect(FlatItems.OfType<NavigationItem>(), routeKey);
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

        SelectItem(routeKey);
        ItemSelected?.Invoke(routeKey);
    }

    [RelayCommand]
    private void Logout()
    {
        LogoutRequested?.Invoke();
    }
}
