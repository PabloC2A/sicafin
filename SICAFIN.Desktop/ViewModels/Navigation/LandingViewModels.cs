using System.Linq;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Desktop.ViewModels.Navigation;

public sealed class SociosLandingViewModel : ModuleLandingViewModel
{
    public SociosLandingViewModel(NavigationStore navigationStore, SesionActual? sesion = null) : base(navigationStore, sesion)
    {
        Titulo = "Socios";
        Subtitulo = "Padrón general, registro y fichas de socios";
        AgregarGrupo("Gestión de socios",
            new LandingLink("Lista de socios", "Ver y gestionar fichas", MaterialIconKind.AccountGroupOutline, "Socios"),
            new LandingLink("Registrar socio", "Registro paso a paso", MaterialIconKind.AccountPlusOutline, "RegistrarSocio"),
            new LandingLink("Ficha del socio", "Datos, direcciones y cargos", MaterialIconKind.AccountDetailsOutline, "FichaSocio"));
    }
}

public sealed class CreditosLandingViewModel : ModuleLandingViewModel
{
    public CreditosLandingViewModel(NavigationStore navigationStore, SesionActual? sesion = null) : base(navigationStore, sesion)
    {
        Titulo = "Créditos";
        Subtitulo = "Solicitud, aprobación, entrega, cobro y atrasos";
        AgregarGrupo("Ciclo de crédito",
            new LandingLink("Consulta de créditos", "Ficha, tabla y movimientos", MaterialIconKind.FileDocumentOutline, "Creditos"),
            new LandingLink("Solicitud de crédito", "Datos del socio y su respaldo", MaterialIconKind.CreditCardPlusOutline, "SolicitudCredito"),
            new LandingLink("Cobro en ventanilla", "Cobro y devolución de cuotas", MaterialIconKind.CashCheck, "CobroCredito"),
            new LandingLink("Aprobación y entrega", "Revisión y entrega del crédito", MaterialIconKind.CheckDecagramOutline, "AprobacionCredito"),
            new LandingLink("Créditos y cobros", "Atrasos, arreglos de pago y respaldos", MaterialIconKind.Finance, "CarteraCredito"));
    }
}

public sealed class CaptacionesLandingViewModel : ModuleLandingViewModel
{
    public CaptacionesLandingViewModel(NavigationStore navigationStore, SesionActual? sesion = null) : base(navigationStore, sesion)
    {
        Titulo = "Ahorros y aportes";
        Subtitulo = "Libretas de ahorro, aportaciones y plazo fijo";
        AgregarGrupo("Ahorros",
            new LandingLink("Consulta de libretas", "Ficha y movimientos", MaterialIconKind.FileDocumentOutline, "Ahorros"),
            new LandingLink("Abrir cuenta de ahorro", "Titular, producto y depósito inicial", MaterialIconKind.AccountPlusOutline, "AperturaAhorro"),
            new LandingLink("Solicitudes de ahorro", "Aprobar y activar cuentas", MaterialIconKind.ClipboardCheckOutline, "SolicitudesAhorro"),
            new LandingLink("Transferir entre libretas", "Movimiento interno sin caja", MaterialIconKind.BankTransfer, "TransferenciaAhorro"),
            new LandingLink("Depositar", "Ingreso de dinero por ventanilla", MaterialIconKind.CashPlus, "DepositoAhorro"),
            new LandingLink("Retirar", "Salida con control de saldo", MaterialIconKind.CashMinus, "RetiroAhorro"),
            new LandingLink("Ajustes", "Intereses, cargos y cierre", MaterialIconKind.PercentOutline, "MantenimientoAhorro"));
        AgregarGrupo("Aportaciones",
            new LandingLink("Cuentas de aporte", "Ficha y movimientos", MaterialIconKind.FileDocumentOutline, "Aportes"),
            new LandingLink("Apertura de cuenta", "Socio y producto de aporte", MaterialIconKind.AccountPlusOutline, "AperturaAporte"),
            new LandingLink("Compra de certificados", "Compra por ventanilla", MaterialIconKind.CertificateOutline, "CompraCertificados"),
            new LandingLink("Cierre y ganancias", "Cierre de cuenta y pago de ganancias", MaterialIconKind.Finance, "CierreAporte"));
        AgregarGrupo("Depósito a plazo fijo",
            new LandingLink("Ahorro a plazo fijo", "Plazo, tasa y fecha de retiro", MaterialIconKind.CashPlus, "DepositoPlazoFijo"),
            new LandingLink("Plazos fijos vigentes", "Ver y cerrar al cumplir el plazo", MaterialIconKind.CashMinus, "PagosPlazoFijo"));
    }
}

public sealed class CajaLandingViewModel : ModuleLandingViewModel
{
    public CajaLandingViewModel(NavigationStore navigationStore, SesionActual? sesion = null) : base(navigationStore, sesion)
    {
        Titulo = "Caja";
        Subtitulo = "Turnos de ventanilla, conteo y cierre";
        AgregarGrupo("Ventanilla",
            new LandingLink("Turno de caja", "Movimientos de efectivo", MaterialIconKind.CashRegister, "TurnoCaja"),
            new LandingLink("Conteo y cierre de caja", "Contar el dinero y revisar faltantes o sobrantes", MaterialIconKind.Calculator, "ArqueoCaja"),
            new LandingLink("Historial de turnos", "Turnos abiertos y cerrados", MaterialIconKind.History, "HistorialTurnos"));
    }
}

public sealed class ContabilidadLandingViewModel : ModuleLandingViewModel
{
    public ContabilidadLandingViewModel(NavigationStore navigationStore, SesionActual? sesion = null) : base(navigationStore, sesion)
    {
        Titulo = "Contabilidad";
        Subtitulo = "Movimientos, registros, balance y cuentas";
        AgregarGrupo("Operación contable",
            new LandingLink("Movimientos contables", "Ver y anular registros contables", MaterialIconKind.BookSearchOutline, "LibroDiario"),
            new LandingLink("Registro contable manual", "Débito y crédito, cuenta por cuenta", MaterialIconKind.BookPlusOutline, "AsientoManual"),
            new LandingLink("Balance de comprobación", "Sumas y saldos por nivel", MaterialIconKind.ScaleBalance, "Balance"),
            new LandingLink("Cuentas contables", "Cuentas exigidas (SEPS) y equivalencias", MaterialIconKind.FileTreeOutline, "PlanCuentas"),
            new LandingLink("Resúmenes anuales", "Registros por cuenta, oficina y moneda", MaterialIconKind.CalendarSearch, "ResumenesAnuales"),
            new LandingLink("Cierres contables por agencia", "Historial y eliminación del último cierre contable", MaterialIconKind.CalendarLockOutline, "CierresContables"),
            new LandingLink("Período contable", "Apertura y cierre de período", MaterialIconKind.CalendarLockOutline, "PeriodoContable"));
    }
}

public sealed class AdminLandingViewModel : ModuleLandingViewModel
{
    public AdminLandingViewModel(NavigationStore store, SesionActual? sesion = null) : base(store, sesion)
    {
        Titulo = "Administración"; Subtitulo = "Seleccione la sección que desea gestionar";
        LandingLink[] links =
        [
            new LandingLink("Usuarios", "Cuentas de acceso", MaterialIconKind.AccountGroupOutline, "UsuariosSistema"),
            new LandingLink("Organización", "Sucursales y personal", MaterialIconKind.OfficeBuildingOutline, "Organizacion"),
            new LandingLink("Sistema", "Roles y configuración", MaterialIconKind.CogOutline, "Sistema"),
            new LandingLink("Productos", "Créditos, ahorros y aportes", MaterialIconKind.PackageVariantClosed, "Productos"),
        ];
        if (sesion is not null)
        {
            links = links.Where(link => link.RouteKey switch
            {
                Rutas.Organizacion => PermisosPorRuta.PuedeNavegar(Rutas.Sucursales, sesion.Tiene)
                    || PermisosPorRuta.PuedeNavegar(Rutas.Personal, sesion.Tiene)
                    || PermisosPorRuta.PuedeNavegar(Rutas.TerminalesCaja, sesion.Tiene),
                Rutas.Sistema => PermisosPorRuta.PuedeNavegar(Rutas.RolesPermisos, sesion.Tiene)
                    || PermisosPorRuta.PuedeNavegar(Rutas.ConfiguracionGeneral, sesion.Tiene),
                _ => PermisosPorRuta.PuedeNavegar(link.RouteKey, sesion.Tiene),
            }).ToArray();
        }
        AgregarGrupo("Secciones", links);
    }
}
