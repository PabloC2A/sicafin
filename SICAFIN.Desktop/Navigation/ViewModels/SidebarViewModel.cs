using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Models;

namespace SICAFIN.Desktop.Navigation.ViewModels;

public partial class SidebarViewModel : ViewModelBase
{
    public event Action<string>? ItemSelected;
    public event Action? LogoutRequested;

    public SidebarViewModel(ModuleType moduleType, string userName, string userRole = "Administrador")
    {
        ModuleType = moduleType;
        UserName = userName;
        UserRole = string.IsNullOrEmpty(userRole) ? "Usuario" : userRole;
        UserInitial = string.IsNullOrEmpty(userName) ? "?" : userName[..1].ToUpper();

        AddSection(new NavigationSection("General", new[]
        {
            new NavigationItem("Inicio", "Dashboard", isSelected: true, iconKey: MaterialIconKind.HomeOutline),
        }));

        switch (moduleType)
        {
            case ModuleType.Financiero:
                AddSection(new NavigationSection("Area Financiera", CrearMenuFinanciero()));
                break;

            case ModuleType.Contable:
                AddSection(new NavigationSection("Area Contable", CrearMenuContable()));
                break;

            case ModuleType.Reporteria:
                break;

            case ModuleType.Configuracion:
                AddSection(new NavigationSection("Configuracion del Sistema", CrearMenuConfiguracion()));
                break;
        }
    }

    public ModuleType ModuleType { get; }
    public string UserName { get; }
    public string UserRole { get; }
    public string UserInitial { get; }
    public ObservableCollection<object> FlatItems { get; } = new();

    private static NavigationItem[] CrearMenuFinanciero()
    {
        var clientesItem = new NavigationItem("Clientes", "MenuClientes", iconKey: MaterialIconKind.AccountMultipleOutline);
        clientesItem.Children.Add(new NavigationItem("Padrón de clientes", "PadronClientes", iconKey: MaterialIconKind.AccountGroupOutline));
        clientesItem.Children.Add(new NavigationItem("Registrar cliente", "RegistrarCliente", iconKey: MaterialIconKind.AccountPlusOutline));
        clientesItem.Children.Add(new NavigationItem("Actualizar cliente", "ActualizarCliente", iconKey: MaterialIconKind.AccountEditOutline));
        clientesItem.Children.Add(new NavigationItem("Ficha de cliente", "FichaCliente", iconKey: MaterialIconKind.FileDocumentOutline));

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

        var prestamosItem = new NavigationItem("Préstamos", "MenuPrestamos", iconKey: MaterialIconKind.CreditCardOutline);
        prestamosItem.Children.Add(new NavigationItem("Consulta / Tabla", "Creditos", iconKey: MaterialIconKind.FileDocumentOutline));
        prestamosItem.Children.Add(new NavigationItem("Solicitud de Crédito", "SolicitudCredito", iconKey: MaterialIconKind.CreditCardPlusOutline));
        prestamosItem.Children.Add(new NavigationItem("Cobro en Ventanilla", "CobroCredito", iconKey: MaterialIconKind.CashCheck));
        prestamosItem.Children.Add(new NavigationItem("Aprobación y Desembolso", "AprobacionCredito", iconKey: MaterialIconKind.CheckDecagramOutline));
        prestamosItem.Children.Add(new NavigationItem("Cartera y Reestructura", "CarteraCredito", iconKey: MaterialIconKind.Finance));

        var dpfItem = new NavigationItem("Depósito a Plazo Fijo", "MenuDPF", iconKey: MaterialIconKind.CertificateOutline);
        dpfItem.Children.Add(new NavigationItem("Depósito", "DepositoPlazoFijo", iconKey: MaterialIconKind.CashPlus));
        dpfItem.Children.Add(new NavigationItem("Pagos", "PagosPlazoFijo", iconKey: MaterialIconKind.CashMinus));
        dpfItem.Children.Add(new NavigationItem("Interés Anticipado", "InteresAnticipado", iconKey: MaterialIconKind.PercentOutline));

        var ventanillaItem = new NavigationItem("Ventanilla", "MenuVentanilla", iconKey: MaterialIconKind.CashRegister);
        ventanillaItem.Children.Add(new NavigationItem("Depósitos / Retiros", "DepositosRetiros", iconKey: MaterialIconKind.CashFast));
        ventanillaItem.Children.Add(new NavigationItem("Liquidación Cuenta", "LiquidacionCuenta", iconKey: MaterialIconKind.BankTransfer));
        ventanillaItem.Children.Add(new NavigationItem("Liquidación de Ctas. Inactivas", "LiquidacionCtasInactiva", iconKey: MaterialIconKind.BankTransfer));
        ventanillaItem.Children.Add(new NavigationItem("Ingreso de Cuenta Nueva", "AperturaAhorro", iconKey: MaterialIconKind.AccountPlusOutline));
        ventanillaItem.Children.Add(new NavigationItem("Cobro de Crédito", "CobroCredito", iconKey: MaterialIconKind.CashCheck));
        ventanillaItem.Children.Add(new NavigationItem("Turno de Caja", "TurnoCaja", iconKey: MaterialIconKind.CashRegister));
        ventanillaItem.Children.Add(new NavigationItem("Arqueo y Cierre", "ArqueoCaja", iconKey: MaterialIconKind.Calculator));

        return [clientesItem, ahorrosItem, aportesItem, prestamosItem, dpfItem, ventanillaItem];
    }

    private static NavigationItem[] CrearMenuContable()
    {
        return
        [
            new NavigationItem("Periodo contable", "PeriodoContable", iconKey: MaterialIconKind.CalendarMonthOutline)
        ];
    }

    private static NavigationItem[] CrearMenuConfiguracion()
    {
        var productosItem = new NavigationItem("Catálogo de Productos", "MenuProductos", iconKey: MaterialIconKind.PackageVariantClosed);
        productosItem.Children.Add(new NavigationItem("Líneas de Crédito", "ProductosCredito", iconKey: MaterialIconKind.CreditCardOutline));
        productosItem.Children.Add(new NavigationItem("Productos de Ahorro", "ProductosAhorro", iconKey: MaterialIconKind.PiggyBankOutline));
        productosItem.Children.Add(new NavigationItem("Certificados de Aporte", "ProductosAporte", iconKey: MaterialIconKind.CertificateOutline));

        var captacionItem = new NavigationItem("Parametros de Captacion", "ParametrosCaptacion", iconKey: MaterialIconKind.PiggyBankOutline);
        captacionItem.Children.Add(new NavigationItem("Tasas de interes captacion", "ConfigurarTasasCaptacion", iconKey: MaterialIconKind.PercentOutline));
        captacionItem.Children.Add(new NavigationItem("Tasa de ahorro a la vista", "TasaAhorroVista", iconKey: MaterialIconKind.PercentOutline));

        var seguridadItem = new NavigationItem("Seguridad y Accesos", "Seguridad", iconKey: MaterialIconKind.ShieldAccountOutline);
        seguridadItem.Children.Add(new NavigationItem("Usuarios del Sistema", "UsuariosSistema", iconKey: MaterialIconKind.AccountGroupOutline));
        seguridadItem.Children.Add(new NavigationItem("Roles y Permisos", "RolesPermisos", iconKey: MaterialIconKind.Security));
        seguridadItem.Children.Add(new NavigationItem("Cambiar mi Clave", "CambiarClave", iconKey: MaterialIconKind.KeyOutline));

        var cajasItem = new NavigationItem("Puntos de Caja", "MenuPuntosCaja", iconKey: MaterialIconKind.CashRegister);
        cajasItem.Children.Add(new NavigationItem("Terminales de Caja", "TerminalesCaja", iconKey: MaterialIconKind.DesktopClassic));

        var catalogosItem = new NavigationItem("Catálogos del Sistema", "MenuCatalogos", iconKey: MaterialIconKind.BookCogOutline);
        catalogosItem.Children.Add(new NavigationItem("Medios de Pago y Cargos", "CatalogosMediosPago", iconKey: MaterialIconKind.CreditCardMultipleOutline));
        catalogosItem.Children.Add(new NavigationItem("Calendario y Feriados", "CatalogosCalendario", iconKey: MaterialIconKind.CalendarMonthOutline));
        catalogosItem.Children.Add(new NavigationItem("Riesgo y Mora", "CatalogosRiesgo", iconKey: MaterialIconKind.ShieldAlertOutline));
        catalogosItem.Children.Add(new NavigationItem("Procesos Programados", "CatalogosProcesos", iconKey: MaterialIconKind.CogOutline));

        return
        [
            seguridadItem,
            productosItem,
            cajasItem,
            catalogosItem,
            new NavigationItem("Parametros del Sistema", "ParametrosSistema", iconKey: MaterialIconKind.CogOutline),
            new NavigationItem("Identidad institucional", "DatosInstitucionales", iconKey: MaterialIconKind.Domain),
            new NavigationItem("Fecha de trabajo", "CambiarFechaTrabajo", iconKey: MaterialIconKind.CalendarEdit),
            new NavigationItem("Periodo contable", "AbrirPeriodoContable", iconKey: MaterialIconKind.CalendarMonthOutline),
            new NavigationItem("Catalogo geografico", "CatalogoGeografico", iconKey: MaterialIconKind.MapMarkerOutline),
            new NavigationItem("Actividad economica", "CatalogoActividad", iconKey: MaterialIconKind.BriefcaseOutline),
            new NavigationItem("Contadores de documentos", "ContadoresDocumento", iconKey: MaterialIconKind.Counter),
            captacionItem
        ];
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
