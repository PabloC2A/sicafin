using Material.Icons;
using SICAFIN.Desktop.Navigation.Services;

namespace SICAFIN.Desktop.ViewModels.Navigation;

public sealed class SociosLandingViewModel : ModuleLandingViewModel
{
    public SociosLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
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
    public CreditosLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Créditos";
        Subtitulo = "Solicitud, aprobación, desembolso, cobro y cartera";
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
    public CaptacionesLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Ahorros y aportes";
        Subtitulo = "Libretas de ahorro, aportaciones y plazo fijo";
        AgregarGrupo("Ahorros",
            new LandingLink("Consulta de libretas", "Ficha y movimientos", MaterialIconKind.FileDocumentOutline, "Ahorros"),
            new LandingLink("Apertura de libreta", "Socio, tipo de cuenta y primer depósito", MaterialIconKind.AccountPlusOutline, "AperturaAhorro"),
            new LandingLink("Guardar dinero", "Ingreso de dinero por ventanilla", MaterialIconKind.CashPlus, "DepositoAhorro"),
            new LandingLink("Sacar dinero", "Salida con control de saldo", MaterialIconKind.CashMinus, "RetiroAhorro"),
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
    public CajaLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Caja";
        Subtitulo = "Turnos de ventanilla, arqueo e historial";
        AgregarGrupo("Ventanilla",
            new LandingLink("Turno de caja", "Movimientos de efectivo", MaterialIconKind.CashRegister, "TurnoCaja"),
            new LandingLink("Conteo y cierre de caja", "Contar el dinero y revisar faltantes o sobrantes", MaterialIconKind.Calculator, "ArqueoCaja"),
            new LandingLink("Historial de turnos", "Turnos abiertos y cerrados", MaterialIconKind.History, "HistorialTurnos"));
    }
}

public sealed class ContabilidadLandingViewModel : ModuleLandingViewModel
{
    public ContabilidadLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Contabilidad";
        Subtitulo = "Diario, asientos, balance y plan de cuentas SEPS";
        AgregarGrupo("Operación contable",
            new LandingLink("Movimientos contables", "Ver y anular registros contables", MaterialIconKind.BookSearchOutline, "LibroDiario"),
            new LandingLink("Registro contable manual", "Débito y crédito, cuenta por cuenta", MaterialIconKind.BookPlusOutline, "AsientoManual"),
            new LandingLink("Balance de comprobación", "Sumas y saldos por nivel", MaterialIconKind.ScaleBalance, "Balance"),
            new LandingLink("Cuentas contables", "Cuentas exigidas (SEPS) y equivalencias", MaterialIconKind.FileTreeOutline, "PlanCuentas"),
            new LandingLink("Período contable", "Apertura y cierre de período", MaterialIconKind.CalendarLockOutline, "PeriodoContable"));
    }
}

public sealed class AdminLandingViewModel : ModuleLandingViewModel
{
    public AdminLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Administración";
        Subtitulo = "Usuarios, organización, productos y catálogos";
        AgregarGrupo("Seguridad",
            new LandingLink("Usuarios del sistema", "Crear, bloquear y dar roles", MaterialIconKind.AccountGroupOutline, "UsuariosSistema"),
            new LandingLink("Roles y permisos", "Qué puede hacer cada rol", MaterialIconKind.Security, "RolesPermisos"),
            new LandingLink("Cambiar mi contraseña", "Actualiza tu contraseña", MaterialIconKind.KeyOutline, "CambiarClave"));
        AgregarGrupo("Organización",
            new LandingLink("Personal", "Cajeros y oficiales", MaterialIconKind.AccountTieOutline, "Personal"),
            new LandingLink("Sucursales", "Oficina principal y sucursales", MaterialIconKind.OfficeBuildingOutline, "Sucursales"),
            new LandingLink("Equipos de caja", "Equipos donde atienden los cajeros", MaterialIconKind.DesktopClassic, "TerminalesCaja"));
        AgregarGrupo("Productos",
            new LandingLink("Tipos de crédito y ahorro", "Crédito, ahorro y aporte", MaterialIconKind.PackageVariantClosed, "Productos"));
        AgregarGrupo("Catálogos del sistema",
            new LandingLink("Formas de pago y cargos", "Formas de pago y costo de servicios", MaterialIconKind.CreditCardMultipleOutline, "CatalogosMediosPago"),
            new LandingLink("Calendario y feriados", "Días no laborables", MaterialIconKind.CalendarMonthOutline, "CatalogosCalendario"),
            new LandingLink("Riesgo y atrasos", "Tramos de atraso", MaterialIconKind.ShieldAlertOutline, "CatalogosRiesgo"),
            new LandingLink("Procesos automáticos", "Atrasos, intereses y cierres", MaterialIconKind.CogOutline, "CatalogosProcesos"));
    }
}
