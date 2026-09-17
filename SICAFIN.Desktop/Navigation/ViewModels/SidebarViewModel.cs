using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Models;

namespace SICAFIN.Desktop.Navigation.ViewModels;

/// <summary>
/// Menú lateral único estilo Mifos: todas las secciones en un solo sidenav.
/// El grupo visible sigue al módulo activo de la topbar (SetModuloActivo).
/// Paleta SICAFIN intacta (vista sin cambios).
/// </summary>
public partial class SidebarViewModel : ViewModelBase
{
    public event Action<string>? ItemSelected;
    public event Action? LogoutRequested;

    public SidebarViewModel(string userName, string userRole = "Administrador")
    {
        UserName = userName;
        UserRole = string.IsNullOrEmpty(userRole) ? "Usuario" : userRole;
        UserInitial = string.IsNullOrEmpty(userName) ? "?" : userName[..1].ToUpper();

        AddSection(new NavigationSection("General", new[]
        {
            new NavigationItem("Inicio", "Dashboard", isSelected: true, iconKey: MaterialIconKind.HomeOutline),
        }));

        AddSection(new NavigationSection("Socios", CrearMenuSocios()));
        AddSection(new NavigationSection("Créditos", CrearMenuCreditos()));
        AddSection(new NavigationSection("Captaciones", CrearMenuCaptaciones()));
        AddSection(new NavigationSection("Caja", CrearMenuCaja()));
        AddSection(new NavigationSection("Contabilidad", CrearMenuContabilidad()));
        AddSection(new NavigationSection("Configuración", CrearMenuConfiguracion()));
    }

    public string UserName { get; }
    public string UserRole { get; }
    public string UserInitial { get; }
    public ObservableCollection<object> FlatItems { get; } = new();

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

    private static NavigationItem[] CrearMenuSocios()
    {
        var sociosItem = new NavigationItem("Socios", "MenuSocios", iconKey: MaterialIconKind.AccountMultipleOutline);
        sociosItem.Children.Add(new NavigationItem("Padrón de socios", "Socios", iconKey: MaterialIconKind.AccountGroupOutline));
        sociosItem.Children.Add(new NavigationItem("Registrar socio", "RegistrarSocio", iconKey: MaterialIconKind.AccountPlusOutline));
        sociosItem.Children.Add(new NavigationItem("Ficha del socio", "FichaSocio", iconKey: MaterialIconKind.FileDocumentOutline));

        return [sociosItem];
    }

    private static NavigationItem[] CrearMenuCreditos()
    {
        var prestamosItem = new NavigationItem("Préstamos", "MenuPrestamos", iconKey: MaterialIconKind.CreditCardOutline);
        prestamosItem.Children.Add(new NavigationItem("Consulta / Tabla", "Creditos", iconKey: MaterialIconKind.FileDocumentOutline));
        prestamosItem.Children.Add(new NavigationItem("Solicitud de Crédito", "SolicitudCredito", iconKey: MaterialIconKind.CreditCardPlusOutline));
        prestamosItem.Children.Add(new NavigationItem("Cobro en Ventanilla", "CobroCredito", iconKey: MaterialIconKind.CashCheck));
        prestamosItem.Children.Add(new NavigationItem("Aprobación y Desembolso", "AprobacionCredito", iconKey: MaterialIconKind.CheckDecagramOutline));
        prestamosItem.Children.Add(new NavigationItem("Cartera y Reestructura", "CarteraCredito", iconKey: MaterialIconKind.Finance));

        return [prestamosItem];
    }

    private static NavigationItem[] CrearMenuCaptaciones()
    {
        var ahorrosItem = new NavigationItem("Ahorros", "MenuAhorros", iconKey: MaterialIconKind.PiggyBankOutline);
        ahorrosItem.Children.Add(new NavigationItem("Consulta / Ficha", "Ahorros", iconKey: MaterialIconKind.FileDocumentOutline));
        ahorrosItem.Children.Add(new NavigationItem("Apertura", "AperturaAhorro", iconKey: MaterialIconKind.AccountPlusOutline));
        ahorrosItem.Children.Add(new NavigationItem("Depósito", "DepositoAhorro", iconKey: MaterialIconKind.CashPlus));
        ahorrosItem.Children.Add(new NavigationItem("Retiro", "RetiroAhorro", iconKey: MaterialIconKind.CashMinus));
        ahorrosItem.Children.Add(new NavigationItem("Mantenimiento y Cierre", "MantenimientoAhorro", iconKey: MaterialIconKind.PercentOutline));

        var aportesItem = new NavigationItem("Aportaciones", "MenuAportes", iconKey: MaterialIconKind.HandshakeOutline);
        aportesItem.Children.Add(new NavigationItem("Consulta / Ficha", "Aportes", iconKey: MaterialIconKind.FileDocumentOutline));
        aportesItem.Children.Add(new NavigationItem("Apertura de Cuenta", "AperturaAporte", iconKey: MaterialIconKind.AccountPlusOutline));
        aportesItem.Children.Add(new NavigationItem("Compra Certificados", "CompraCertificados", iconKey: MaterialIconKind.CertificateOutline));
        aportesItem.Children.Add(new NavigationItem("Liquidación y Cierre", "CierreAporte", iconKey: MaterialIconKind.CashMinus));
        aportesItem.Children.Add(new NavigationItem("Excedentes y Dividendos", "ExcedentesAporte", iconKey: MaterialIconKind.Finance));

        var dpfItem = new NavigationItem("Depósito a Plazo Fijo", "MenuDPF", iconKey: MaterialIconKind.CertificateOutline);
        dpfItem.Children.Add(new NavigationItem("Depósito", "DepositoPlazoFijo", iconKey: MaterialIconKind.CashPlus));
        dpfItem.Children.Add(new NavigationItem("Pagos", "PagosPlazoFijo", iconKey: MaterialIconKind.CashMinus));
        dpfItem.Children.Add(new NavigationItem("Interés Anticipado", "InteresAnticipado", iconKey: MaterialIconKind.PercentOutline));

        return [ahorrosItem, aportesItem, dpfItem];
    }

    private static NavigationItem[] CrearMenuCaja()
    {
        var ventanillaItem = new NavigationItem("Ventanilla", "MenuVentanilla", iconKey: MaterialIconKind.CashRegister);
        ventanillaItem.Children.Add(new NavigationItem("Turno de Caja", "TurnoCaja", iconKey: MaterialIconKind.CashRegister));
        ventanillaItem.Children.Add(new NavigationItem("Arqueo y Cierre", "ArqueoCaja", iconKey: MaterialIconKind.Calculator));
        ventanillaItem.Children.Add(new NavigationItem("Historial de Turnos", "HistorialTurnos", iconKey: MaterialIconKind.History));

        return [ventanillaItem];
    }

    private static NavigationItem[] CrearMenuContabilidad()
    {
        return
        [
            new NavigationItem("Libro diario", "LibroDiario", iconKey: MaterialIconKind.BookOpenPageVariantOutline),
            new NavigationItem("Balance de comprobación", "Balance", iconKey: MaterialIconKind.ScaleBalance),
            new NavigationItem("Asiento manual", "AsientoManual", iconKey: MaterialIconKind.BookPlusOutline),
            new NavigationItem("Periodo contable", "PeriodoContable", iconKey: MaterialIconKind.CalendarMonthOutline),
            new NavigationItem("Plan de cuentas", "PlanCuentas", iconKey: MaterialIconKind.FormatListNumbered)
        ];
    }

    private static NavigationItem[] CrearMenuConfiguracion()
    {
        var productosItem = new NavigationItem("Catálogo de Productos", "MenuProductos", iconKey: MaterialIconKind.PackageVariantClosed);
        productosItem.Children.Add(new NavigationItem("Líneas de Crédito", "ProductosCredito", iconKey: MaterialIconKind.CreditCardOutline));
        productosItem.Children.Add(new NavigationItem("Productos de Ahorro", "ProductosAhorro", iconKey: MaterialIconKind.PiggyBankOutline));
        productosItem.Children.Add(new NavigationItem("Certificados de Aporte", "ProductosAporte", iconKey: MaterialIconKind.CertificateOutline));

        var cajasItem = new NavigationItem("Puntos de Caja", "MenuPuntosCaja", iconKey: MaterialIconKind.CashRegister);
        cajasItem.Children.Add(new NavigationItem("Terminales de Caja", "TerminalesCaja", iconKey: MaterialIconKind.DesktopClassic));

        var catalogosItem = new NavigationItem("Catálogos del Sistema", "MenuCatalogos", iconKey: MaterialIconKind.BookCogOutline);
        catalogosItem.Children.Add(new NavigationItem("Medios de Pago y Cargos", "CatalogosMediosPago", iconKey: MaterialIconKind.CreditCardMultipleOutline));
        catalogosItem.Children.Add(new NavigationItem("Calendario y Feriados", "CatalogosCalendario", iconKey: MaterialIconKind.CalendarMonthOutline));
        catalogosItem.Children.Add(new NavigationItem("Riesgo y Mora", "CatalogosRiesgo", iconKey: MaterialIconKind.ShieldAlertOutline));
        catalogosItem.Children.Add(new NavigationItem("Procesos Programados", "CatalogosProcesos", iconKey: MaterialIconKind.CogOutline));

        var seguridadItem = new NavigationItem("Seguridad y Accesos", "Seguridad", iconKey: MaterialIconKind.ShieldAccountOutline);
        seguridadItem.Children.Add(new NavigationItem("Usuarios del Sistema", "UsuariosSistema", iconKey: MaterialIconKind.AccountGroupOutline));
        seguridadItem.Children.Add(new NavigationItem("Roles y Permisos", "RolesPermisos", iconKey: MaterialIconKind.Security));
        seguridadItem.Children.Add(new NavigationItem("Cambiar mi Clave", "CambiarClave", iconKey: MaterialIconKind.KeyOutline));

        return [productosItem, cajasItem, catalogosItem, seguridadItem,
            new NavigationItem("Personal", "Personal", iconKey: MaterialIconKind.AccountTieOutline),
            new NavigationItem("Agencias y sucursales", "Sucursales", iconKey: MaterialIconKind.OfficeBuildingOutline)];
    }

    private void AddSection(NavigationSection section)
    {
        FlatItems.Add(section);
        foreach (var item in section.Items)
        {
            FlatItems.Add(item);
        }
    }

    private void DeselectAllAndSelect(IEnumerable<NavigationItem> items, string routeKey)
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

    /// <summary>
    /// Acordeón contextual: expande los grupos de la sección del módulo activo
    /// (topbar) y contrae el resto. Con módulo nulo no toca nada.
    /// </summary>
    public void SetModuloActivo(string? modulo)
    {
        if (string.IsNullOrWhiteSpace(modulo))
            return;

        string? seccionActual = null;
        foreach (var entry in FlatItems)
        {
            if (entry is NavigationSection seccion)
            {
                seccionActual = seccion.Title;
                continue;
            }

            if (entry is NavigationItem item && item.HasChildren)
                item.IsExpanded = EsSeccionDelModulo(seccionActual, modulo);
        }
    }

    private static bool EsSeccionDelModulo(string? seccion, string modulo)
    {
        if (string.IsNullOrWhiteSpace(seccion))
            return false;

        if (modulo.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            return seccion.Equals("Configuración", StringComparison.OrdinalIgnoreCase);

        return Normalizar(seccion).Equals(Normalizar(modulo), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalizar(string texto)
    {
        var descompuesto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        foreach (var c in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }

        return sb.ToString();
    }

    private NavigationItem? FindItem(IEnumerable<NavigationItem> items, string routeKey)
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

    private NavigationItem? FindParent(IEnumerable<NavigationItem> items, string childRouteKey)
    {
        foreach (var item in items)
        {
            if (item.Children.Any(c => c.RouteKey == childRouteKey))
            {
                return item;
            }

            var found = FindParent(item.Children, childRouteKey);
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
        var clickedItem = FindItem(FlatItems.OfType<NavigationItem>(), routeKey);

        // Colapsado: tocar un grupo expande el sidebar (estilo Mifos).
        if (IsCollapsed && clickedItem is { HasChildren: true })
        {
            IsCollapsed = false;
            return;
        }

        if (clickedItem is { HasChildren: true })
        {
            var willExpand = !clickedItem.IsExpanded;

            if (willExpand)
            {
                foreach (var topItem in FlatItems.OfType<NavigationItem>().Where(i => i.HasChildren && i != clickedItem))
                {
                    topItem.IsExpanded = false;
                }
            }

            clickedItem.IsExpanded = willExpand;
            return;
        }

        var parent = FindParent(FlatItems.OfType<NavigationItem>(), routeKey);
        if (parent != null)
        {
            parent.IsExpanded = true;
        }

        SelectItem(routeKey);
        ItemSelected?.Invoke(routeKey);
    }

    [RelayCommand]
    private void Logout()
    {
        LogoutRequested?.Invoke();
    }
}
