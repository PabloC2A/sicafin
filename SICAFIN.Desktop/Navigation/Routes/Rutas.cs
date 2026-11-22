namespace SICAFIN.Desktop.Navigation.Routes;

/// <summary>
/// Claves de ruta del Shell. Toda navegación (código, sidebar y XAML vía
/// <c>x:Static</c>) usa estas constantes: una clave mal escrita no compila.
/// </summary>
public static class Rutas
{
    public const string Inicio = nameof(Inicio);
    public const string CentroNotificaciones = nameof(CentroNotificaciones);
    public const string Socios = nameof(Socios);
    public const string RegistrarSocio = nameof(RegistrarSocio);
    public const string FichaSocio = nameof(FichaSocio);
    public const string EditarSocio = nameof(EditarSocio);
    public const string Clientes = nameof(Clientes);
    public const string PadronClientes = nameof(PadronClientes);
    public const string RegistrarCliente = nameof(RegistrarCliente);
    public const string ActualizarCliente = nameof(ActualizarCliente);
    public const string FichaCliente = nameof(FichaCliente);
    public const string Ahorros = nameof(Ahorros);
    public const string AperturaAhorro = nameof(AperturaAhorro);
    public const string SolicitudesAhorro = nameof(SolicitudesAhorro);
    public const string TransferenciaAhorro = nameof(TransferenciaAhorro);
    public const string DepositoAhorro = nameof(DepositoAhorro);
    public const string RetiroAhorro = nameof(RetiroAhorro);
    public const string MantenimientoAhorro = nameof(MantenimientoAhorro);
    public const string LiquidacionAhorro = nameof(LiquidacionAhorro);
    public const string DepositoPlazoFijo = nameof(DepositoPlazoFijo);
    public const string PagosPlazoFijo = nameof(PagosPlazoFijo);
    public const string InteresAnticipado = nameof(InteresAnticipado);
    public const string Aportes = nameof(Aportes);
    public const string AperturaAporte = nameof(AperturaAporte);
    public const string CompraCertificados = nameof(CompraCertificados);
    public const string CierreAporte = nameof(CierreAporte);
    public const string LiquidacionAporte = nameof(LiquidacionAporte);
    public const string ExcedentesAporte = nameof(ExcedentesAporte);
    public const string Creditos = nameof(Creditos);
    public const string Prestamos = nameof(Prestamos);
    public const string SolicitudCredito = nameof(SolicitudCredito);
    public const string NuevoCredito = nameof(NuevoCredito);
    public const string CobroCredito = nameof(CobroCredito);
    public const string AjustesCobranzaCredito = nameof(AjustesCobranzaCredito);
    public const string AprobacionCredito = nameof(AprobacionCredito);
    public const string DesembolsoCredito = nameof(DesembolsoCredito);
    public const string CarteraCredito = nameof(CarteraCredito);
    public const string Restructuracion = nameof(Restructuracion);
    public const string CobranzaRecuperacion = nameof(CobranzaRecuperacion);
    public const string Reportes = nameof(Reportes);
    public const string LibroDiario = nameof(LibroDiario);
    public const string Balance = nameof(Balance);
    public const string AsientoManual = nameof(AsientoManual);
    public const string PeriodoContable = nameof(PeriodoContable);
    public const string CierresContables = nameof(CierresContables);
    public const string ResumenesAnuales = nameof(ResumenesAnuales);
    public const string Respaldos = nameof(Respaldos);
    public const string PlanCuentas = nameof(PlanCuentas);
    public const string Seguridad = nameof(Seguridad);
    public const string UsuariosSistema = nameof(UsuariosSistema);
    public const string RolesPermisos = nameof(RolesPermisos);
    public const string CambiarClave = nameof(CambiarClave);
    public const string Organizacion = nameof(Organizacion);
    public const string Sistema = nameof(Sistema);
    public const string Productos = nameof(Productos);
    public const string ProductosCredito = nameof(ProductosCredito);
    public const string ProductosAhorro = nameof(ProductosAhorro);
    public const string ProductosAporte = nameof(ProductosAporte);
    public const string TurnoCaja = nameof(TurnoCaja);
    public const string AperturaTurno = nameof(AperturaTurno);
    public const string ArqueoCaja = nameof(ArqueoCaja);
    public const string HistorialTurnos = nameof(HistorialTurnos);
    public const string TerminalesCaja = nameof(TerminalesCaja);
    public const string Personal = nameof(Personal);
    public const string Sucursales = nameof(Sucursales);
    public const string MenuSocios = nameof(MenuSocios);
    public const string MenuPrestamos = nameof(MenuPrestamos);
    public const string MenuAhorros = nameof(MenuAhorros);
    public const string MenuAportes = nameof(MenuAportes);
    public const string MenuDPF = nameof(MenuDPF);
    public const string MenuVentanilla = nameof(MenuVentanilla);
    public const string MenuProductos = nameof(MenuProductos);
    public const string MenuPuntosCaja = nameof(MenuPuntosCaja);
    public const string MenuCatalogos = nameof(MenuCatalogos);
    public const string Caja = nameof(Caja);
    public const string Contabilidad = nameof(Contabilidad);
    public const string Administracion = nameof(Administracion);
    public const string CatalogosCargos = nameof(CatalogosCargos);
    public const string CatalogosMediosPago = nameof(CatalogosMediosPago);
    public const string CatalogosCalendario = nameof(CatalogosCalendario);
    public const string CatalogosRiesgo = nameof(CatalogosRiesgo);
    public const string CatalogosProcesos = nameof(CatalogosProcesos);
    public const string CatalogosFinancieros = nameof(CatalogosFinancieros);
    public const string ServiciosExternos = nameof(ServiciosExternos);
    public const string ConfiguracionGeneral = nameof(ConfiguracionGeneral);

    internal static string PantallaParaGuia(string ruta) => ruta switch
    {
        Clientes or PadronClientes => Socios,
        RegistrarCliente => RegistrarSocio,
        ActualizarCliente or FichaCliente => FichaSocio,
        Prestamos => Creditos,
        NuevoCredito => SolicitudCredito,
        DesembolsoCredito => AprobacionCredito,
        CobranzaRecuperacion => CarteraCredito,
        Seguridad => UsuariosSistema,
        MenuAportes or MenuDPF => MenuAhorros,
        MenuVentanilla => Caja,
        MenuProductos => Productos,
        MenuPuntosCaja or MenuCatalogos => Administracion,
        _ => ruta
    };
}
