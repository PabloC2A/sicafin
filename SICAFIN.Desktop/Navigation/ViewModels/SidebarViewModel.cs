using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Models;

namespace SICAFIN.Desktop.Navigation.ViewModels;

/// <summary>
/// Menú lateral plano estilo Mifos (Main Items con icono + texto, sin acordeones):
/// solo los módulos de SICAFIN. El detalle vive en la topbar y las portadas.
/// Paleta SICAFIN intacta (vista con bloque de accesos + lista plana).
/// </summary>
public partial class SidebarViewModel : ObservableViewModel
{
    public event Action<string>? ItemSelected;
    public event Action? LogoutRequested;

    public SidebarViewModel(string userName, string userRole = "Administrador")
    {
        UserName = userName;
        UserRole = string.IsNullOrEmpty(userRole) ? "Usuario" : userRole;
        UserInitial = string.IsNullOrEmpty(userName) ? "?" : userName[..1].ToUpperInvariant();

        AccesosRapidos.Add(new NavigationItem("Ventanilla", "TurnoCaja", iconKey: MaterialIconKind.CashRegister));
        AccesosRapidos.Add(new NavigationItem("Cobro de cuota", "CobroCredito", iconKey: MaterialIconKind.CashCheck));
        AccesosRapidos.Add(new NavigationItem("Solicitud de crédito", "SolicitudCredito", iconKey: MaterialIconKind.CreditCardPlusOutline));

        AddSection(new NavigationSection("Main Items", new[]
        {
            new NavigationItem("Inicio", "Dashboard", isSelected: true, iconKey: MaterialIconKind.HomeOutline),
            new NavigationItem("Socios", "Socios", iconKey: MaterialIconKind.AccountMultipleOutline),
            new NavigationItem("Préstamos", "Creditos", iconKey: MaterialIconKind.CreditCardOutline),
            new NavigationItem("Ahorros", "Ahorros", iconKey: MaterialIconKind.PiggyBankOutline),
            new NavigationItem("Aportaciones", "Aportes", iconKey: MaterialIconKind.HandshakeOutline),
            new NavigationItem("Ventanilla", "TurnoCaja", iconKey: MaterialIconKind.CashRegister),
            new NavigationItem("Cobro de cuota", "CobroCredito", iconKey: MaterialIconKind.CashCheck),
            new NavigationItem("Libro diario", "LibroDiario", iconKey: MaterialIconKind.BookOpenPageVariantOutline),
            new NavigationItem("Asiento manual", "AsientoManual", iconKey: MaterialIconKind.BookPlusOutline),
            new NavigationItem("Plan de cuentas", "PlanCuentas", iconKey: MaterialIconKind.FormatListNumbered),
            new NavigationItem("Reportes", "Reportes", iconKey: MaterialIconKind.FileChartOutline),
            new NavigationItem("Usuarios", "UsuariosSistema", iconKey: MaterialIconKind.AccountGroupOutline),
            new NavigationItem("Personal", "Personal", iconKey: MaterialIconKind.AccountTieOutline),
        }));
    }

    public string UserName { get; }
    public string UserRole { get; }
    public string UserInitial { get; }
    public ObservableCollection<object> FlatItems { get; } = new();
    public ObservableCollection<NavigationItem> AccesosRapidos { get; } = new();

    [ObservableProperty]
    private bool _isCollapsed;

    /// <summary>
    /// Inverso de IsCollapsed para bindings (Avalonia no niega en XAML).
    /// </summary>
    public bool IsExpanded => !IsCollapsed;

    public double SidebarWidth => IsCollapsed ? 76 : 260;

    partial void OnIsCollapsedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsExpanded));
        OnPropertyChanged(nameof(SidebarWidth));
        if (value)
        {
            foreach (var item in FlatItems.OfType<NavigationItem>())
            {
                CollapseAll(item);
            }
        }
    }

    private static void CollapseAll(NavigationItem item)
    {
        item.IsExpanded = false;
        foreach (var child in item.Children)
        {
            CollapseAll(child);
        }
    }

    private void AddSection(NavigationSection section)
    {
        FlatItems.Add(section);
        foreach (var item in section.Items)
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
        if (clickedItem is null)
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
