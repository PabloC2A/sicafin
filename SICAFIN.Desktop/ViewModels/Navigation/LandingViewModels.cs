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
            new LandingLink("Padrón de socios", "Consulta y administración de fichas", MaterialIconKind.AccountGroupOutline, "Socios"),
            new LandingLink("Registrar socio", "Alta de socio por pasos", MaterialIconKind.AccountPlusOutline, "RegistrarSocio"),
            new LandingLink("Ficha del socio", "Datos, direcciones y cargos", MaterialIconKind.AccountDetailsOutline, "FichaSocio"));
    }
}

public sealed class CreditosLandingViewModel : ModuleLandingViewModel
{
    public CreditosLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Préstamos";
        Subtitulo = "Solicitud, aprobación, desembolso, cobro y cartera";
        AgregarGrupo("Ciclo de crédito",
            new LandingLink("Consulta de créditos", "Ficha, tabla y transacciones", MaterialIconKind.FileDocumentOutline, "Creditos"),
            new LandingLink("Solicitud de crédito", "Ingreso con garante y garantía", MaterialIconKind.CreditCardPlusOutline, "SolicitudCredito"),
            new LandingLink("Cobro en ventanilla", "Cobro y reversión de cuotas", MaterialIconKind.CashCheck, "CobroCredito"),
            new LandingLink("Aprobación y desembolso", "Revisión gerencial y activación", MaterialIconKind.CheckDecagramOutline, "AprobacionCredito"),
            new LandingLink("Cartera y cobranza", "Mora, reestructura y garantes", MaterialIconKind.Finance, "CarteraCredito"));
    }
}

public sealed class CaptacionesLandingViewModel : ModuleLandingViewModel
{
    public CaptacionesLandingViewModel(NavigationStore navigationStore) : base(navigationStore)
    {
        Titulo = "Captaciones";
        Subtitulo = "Libretas de ahorro, aportaciones y plazo fijo";
        AgregarGrupo("Ahorros",
            new LandingLink("Consulta de libretas", "Ficha y movimientos", MaterialIconKind.FileDocumentOutline, "Ahorros"),
            new LandingLink("Apertura de libreta", "Socio, producto y depósito inicial", MaterialIconKind.AccountPlusOutline, "AperturaAhorro"),
            new LandingLink("Depósito", "Acreditación en ventanilla", MaterialIconKind.CashPlus, "DepositoAhorro"),
            new LandingLink("Retiro", "Débito con validación de saldo", MaterialIconKind.CashMinus, "RetiroAhorro"),
            new LandingLink("Mantenimiento", "Interés, cargos y cierre", MaterialIconKind.PercentOutline, "MantenimientoAhorro"));
        AgregarGrupo("Aportaciones",
            new LandingLink("Cuentas de aporte", "Ficha y movimientos", MaterialIconKind.FileDocumentOutline, "Aportes"),
            new LandingLink("Apertura de cuenta", "Socio y producto de aporte", MaterialIconKind.AccountPlusOutline, "AperturaAporte"),
            new LandingLink("Compra de certificados", "Adquisición en ventanilla", MaterialIconKind.CertificateOutline, "CompraCertificados"),
            new LandingLink("Liquidación y excedentes", "Cierre, dividendos y excedentes", MaterialIconKind.Finance, "CierreAporte"));
        AgregarGrupo("Depósito a plazo fijo",
            new LandingLink("Constituir DPF", "Plazo, tasa y vencimiento", MaterialIconKind.CashPlus, "DepositoPlazoFijo"),
            new LandingLink("Cartera de DPF", "Consulta y liquidación al vencer", MaterialIconKind.CashMinus, "PagosPlazoFijo"));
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
            new LandingLink("Arqueo y cierre", "Conteo físico y diferencias", MaterialIconKind.Calculator, "ArqueoCaja"),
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
            new LandingLink("Libro diario", "Consulta y reversión de asientos", MaterialIconKind.BookSearchOutline, "LibroDiario"),
            new LandingLink("Asiento manual", "Partidas al debe y al haber", MaterialIconKind.BookPlusOutline, "AsientoManual"),
            new LandingLink("Balance de comprobación", "Sumas y saldos por nivel", MaterialIconKind.ScaleBalance, "Balance"),
            new LandingLink("Plan de cuentas", "Catálogo SEPS y mapeos", MaterialIconKind.FileTreeOutline, "PlanCuentas"),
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
            new LandingLink("Usuarios del sistema", "Altas, bloqueos y roles", MaterialIconKind.AccountGroupOutline, "UsuariosSistema"),
            new LandingLink("Roles y permisos", "Perfiles de acceso", MaterialIconKind.Security, "RolesPermisos"),
            new LandingLink("Cambiar mi clave", "Actualización de contraseña", MaterialIconKind.KeyOutline, "CambiarClave"));
        AgregarGrupo("Organización",
            new LandingLink("Personal", "Cajeros y oficiales", MaterialIconKind.AccountTieOutline, "Personal"),
            new LandingLink("Agencias y sucursales", "Matriz y agencias", MaterialIconKind.OfficeBuildingOutline, "Sucursales"),
            new LandingLink("Terminales de caja", "Puntos de ventanilla", MaterialIconKind.DesktopClassic, "TerminalesCaja"));
        AgregarGrupo("Productos",
            new LandingLink("Catálogo de productos", "Crédito, ahorro y aporte", MaterialIconKind.PackageVariantClosed, "Productos"));
        AgregarGrupo("Catálogos del sistema",
            new LandingLink("Medios de pago y cargos", "Formas de pago y tarifario", MaterialIconKind.CreditCardMultipleOutline, "CatalogosMediosPago"),
            new LandingLink("Calendario y feriados", "Días no laborables", MaterialIconKind.CalendarMonthOutline, "CatalogosCalendario"),
            new LandingLink("Riesgo y mora", "Canastas y rangos", MaterialIconKind.ShieldAlertOutline, "CatalogosRiesgo"),
            new LandingLink("Procesos programados", "Mora, interés y cierre", MaterialIconKind.CogOutline, "CatalogosProcesos"));
    }
}
