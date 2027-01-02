using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    /// <summary>Pantallas autorizadas visibles para navegación según estado de autenticación y permisos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos))]
    [NotifyPropertyChangedFor(nameof(PantallasBarraLateral), nameof(TienePantallasBarraLateral))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(TieneAccesosRapidosBarraLateral), nameof(ElementosMenuLateral), nameof(TieneElementosMenuLateral))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuInstitucion), nameof(TieneMenuInstitucion))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuContabilidad), nameof(TieneMenuContabilidad))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuReportes), nameof(AccesoCreditosAtrasadosReportes), nameof(TieneMenuReportes))]
    [NotifyPropertyChangedFor(nameof(PantallasAdminSeguridad), nameof(PantallasAdminOrganizacion), nameof(PantallasAdminSistema), nameof(PantallasAdminProductos), nameof(TieneMenuAdministracion))]
    public partial IReadOnlyList<IPantalla> Pantallas { get; set; } = [];

    /// <summary>Contador incremental que notifica cambios de menú al actualizar pantallas autorizadas.</summary>
    [ObservableProperty]
    public partial int VersionMenu { get; private set; }

    partial void OnPantallasChanged(IReadOnlyList<IPantalla> value)
    {
        SeccionAbierta = null;
        VersionMenu++;
        ActualizarAyudaAlCambiarPantallas();
    }

    /// <summary>Pantallas operativas mostradas en el menú principal de la barra lateral.</summary>
    public IReadOnlyList<IPantalla> PantallasBarraLateral =>
        EstaAutenticado
            ? [.. Pantallas.Where(EsPantallaOperativaLateral)]
            : Pantallas;

    /// <summary>Indica si existen pantallas operativas para mostrar el encabezado del menú lateral.</summary>
    public bool TienePantallasBarraLateral => PantallasBarraLateral.Count > 0;

    /// <summary>Pantallas operativas accesibles bajo el menú desplegable Institución.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuInstitucion =>
        RegistroDescriptoresPantallas.FiltrarPorModulo(Pantallas, ModuloMenuSuperior.Institucion);

    /// <summary>Indica si el menú Institución de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuInstitucion => PantallasMenuInstitucion.Count > 0;

    /// <summary>Indica si la pantalla o sección activa pertenece al módulo Institución.</summary>
    public bool EsModuloInstitucion => SeccionAbierta is { } seccion
        ? EsSeccionInstitucion(seccion.Titulo)
        : PantallaActiva is { } activa && PantallasMenuInstitucion.Contains(activa);

    /// <summary>Pantallas del módulo Contabilidad accesibles desde la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuContabilidad =>
        RegistroDescriptoresPantallas.FiltrarPorModulo(Pantallas, ModuloMenuSuperior.Contabilidad);

    /// <summary>Indica si el menú Contabilidad de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuContabilidad => PantallasMenuContabilidad.Count > 0;

    /// <summary>Indica si la pantalla o sección activa pertenece al módulo Contabilidad.</summary>
    public bool EsModuloContabilidad => SeccionAbierta is { } seccion
        ? EsSeccionContabilidad(seccion.Titulo)
        : PantallaActiva is { } activa && PantallasMenuContabilidad.Contains(activa);

    /// <summary>Pantallas del módulo Reportes accesibles desde la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuReportes =>
        RegistroDescriptoresPantallas.FiltrarPorModulo(Pantallas, ModuloMenuSuperior.Reportes);

    /// <summary>Consulta autorizada de cartera en mora reutilizada en el menú Reportes.</summary>
    public IPantalla? AccesoCreditosAtrasadosReportes =>
        Pantallas.OfType<PantallaCobranzaYPrecancelacionViewModel>().FirstOrDefault();

    /// <summary>Indica si el menú Reportes de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuReportes =>
        PantallasMenuReportes.Count > 0 || AccesoCreditosAtrasadosReportes is not null;

    /// <summary>Indica si la pantalla o sección activa pertenece al módulo Reportes.</summary>
    public bool EsModuloReportes => SeccionAbierta is { } seccion
        ? string.Equals(seccion.Titulo, "Reportes", StringComparison.Ordinal)
        : PantallaActiva is { } activa && PantallasMenuReportes.Contains(activa);

    /// <summary>Pantallas de seguridad agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminSeguridad =>
        RegistroDescriptoresPantallas.FiltrarPorGrupoAdmin(Pantallas, GrupoAdministracion.Seguridad);

    /// <summary>Pantallas de organización agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminOrganizacion =>
        RegistroDescriptoresPantallas.FiltrarPorGrupoAdmin(Pantallas, GrupoAdministracion.Organizacion);

    /// <summary>Opciones de Sistema dentro de Administración, en orden de presentación.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminSistema =>
        RegistroDescriptoresPantallas.FiltrarPorGrupoAdmin(Pantallas, GrupoAdministracion.Sistema);

    /// <summary>Pantallas de normas y productos agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminProductos =>
        RegistroDescriptoresPantallas.FiltrarPorGrupoAdmin(Pantallas, GrupoAdministracion.Productos);

    /// <summary>Indica si el menú Administración de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuAdministracion =>
        PantallasAdminSeguridad.Count > 0
        || PantallasAdminOrganizacion.Count > 0
        || PantallasAdminSistema.Count > 0
        || PantallasAdminProductos.Count > 0;

    /// <summary>Indica si la pantalla o sección activa pertenece al módulo Administración.</summary>
    public bool EsModuloAdministracion => SeccionAbierta is { } seccion
        ? EsSeccionAdministracion(seccion.Titulo)
        : PantallaActiva is { } activa
            && RegistroDescriptoresPantallas.Obtener(activa.GetType())?.ModuloMenu == ModuloMenuSuperior.Administracion;

    /// <summary>Accesos frecuentes en iconos en la parte superior de la barra lateral.</summary>
    public IReadOnlyList<ElementoMenuLateral> AccesosRapidosBarraLateral =>
        EstaAutenticado ? ConstruirAccesosRapidosBarraLateral() : [];

    /// <summary>Indica si hay accesos frecuentes disponibles en la barra lateral.</summary>
    public bool TieneAccesosRapidosBarraLateral => AccesosRapidosBarraLateral.Count > 0;

    /// <summary>Entradas principales de navegación en la barra lateral.</summary>
    public IReadOnlyList<ElementoMenuLateral> ElementosMenuLateral =>
        EstaAutenticado && Pantallas.Count > 0 ? ConstruirElementosMenuLateral() : [];

    /// <summary>Indica si hay entradas de navegación principal en la barra lateral.</summary>
    public bool TieneElementosMenuLateral => ElementosMenuLateral.Count > 0;

    /// <summary>Margen derecho del icono de cada entrada del menú lateral según su estado.</summary>
    public Thickness MargenIconoMenuLateral =>
        BarraLateralColapsada ? new Thickness(0) : new Thickness(0, 0, 12, 0);

    private List<ElementoMenuLateral> ConstruirAccesosRapidosBarraLateral()
    {
        var resultado = new List<ElementoMenuLateral>(4);
        foreach (var descriptor in RegistroDescriptoresPantallas.AccesosRapidos)
        {
            var pantalla = Pantallas.FirstOrDefault(p => p.GetType() == descriptor.TipoPantalla);
            if (pantalla is null)
            {
                continue;
            }

            var seleccionado = SeccionAbierta is null && ReferenceEquals(PantallaActiva, pantalla);
            var titulo = descriptor.TituloAccesoRapido ?? pantalla.Titulo;
            resultado.Add(new ElementoMenuLateral($"rapido:{descriptor.TipoPantalla.Name}", titulo, descriptor.Icono, null, pantalla, seleccionado));
            if (resultado.Count == 4)
            {
                break;
            }
        }

        return resultado;
    }

    private List<ElementoMenuLateral> ConstruirElementosMenuLateral()
    {
        var elementos = new List<ElementoMenuLateral>
        {
            CrearElementoSeccion("Inicio", MaterialIconKind.HomeOutline, "Inicio"),
        };

        AgregarAccesoPreferido<PantallaSociosViewModel>(elementos, "Socios", MaterialIconKind.AccountMultipleOutline);
        AgregarAccesoPreferido<PantallaListadoCreditoViewModel>(elementos, "Créditos", MaterialIconKind.CreditCardOutline);
        AgregarSiTieneAccesos(elementos, "Ahorros", MaterialIconKind.PiggyBankOutline);
        AgregarSiTieneAccesos(elementos, "Caja y ventanilla", MaterialIconKind.CashRegister);

        if (TieneMenuContabilidad)
        {
            elementos.Add(CrearElementoSeccion("Contabilidad", MaterialIconKind.Calculator, "Contabilidad"));
        }

        AgregarSiTieneAccesos(elementos, "Tesorería", MaterialIconKind.BankOutline);

        if (TieneMenuReportes)
        {
            elementos.Add(CrearElementoSeccion("Reportes", MaterialIconKind.FileChartOutline, "Reportes"));
        }

        AgregarSiTieneAccesos(elementos, "Cumplimiento", MaterialIconKind.ShieldCheckOutline);
        AgregarSiTieneAccesos(elementos, "Historial de auditoría", MaterialIconKind.History);

        if (TieneMenuAdministracion)
        {
            elementos.Add(CrearElementoSeccion("Administración", MaterialIconKind.CogOutline, "Administración"));
        }

        return elementos;
    }

    private void AgregarAccesoPreferido<T>(List<ElementoMenuLateral> destino, string titulo, MaterialIconKind icono)
        where T : class, IPantalla
    {
        if (Pantallas.OfType<T>().FirstOrDefault() is { } pantalla)
        {
            destino.Add(new ElementoMenuLateral($"pantalla:{titulo}", titulo, icono, null, pantalla,
                SeccionAbierta is null && ReferenceEquals(PantallaActiva, pantalla)));
        }
        else
        {
            AgregarSiTieneAccesos(destino, titulo, icono);
        }
    }

    private void AgregarSiTieneAccesos(List<ElementoMenuLateral> destino, string titulo, MaterialIconKind icono)
    {
        if (ObtenerAccesosSeccion(titulo).Count > 0)
        {
            destino.Add(CrearElementoSeccion(titulo, icono, titulo));
        }
    }

    private ElementoMenuLateral CrearElementoSeccion(string titulo, MaterialIconKind icono, string seccion)
    {
        bool seleccionado;
        if (SeccionAbierta is { } abierta)
        {
            seleccionado = string.Equals(abierta.Titulo, seccion, StringComparison.Ordinal);
        }
        else if (PantallaActiva is { } activa)
        {
            seleccionado = seccion switch
            {
                "Inicio" => false,
                "Contabilidad" => PantallasMenuContabilidad.Contains(activa),
                "Reportes" => PantallasMenuReportes.Contains(activa),
                "Administración" => RegistroDescriptoresPantallas.Obtener(activa.GetType())?.ModuloMenu == ModuloMenuSuperior.Administracion,
                _ => ObtenerAccesosSeccion(seccion).Any(a => ReferenceEquals(a.Pantalla, activa)),
            };
        }
        else
        {
            seleccionado = false;
        }

        return new ElementoMenuLateral($"seccion:{seccion}", titulo, icono, seccion, null, seleccionado);
    }

    private static bool EsSeccionInstitucion(string titulo) =>
        titulo is "Institución" or "Socios" or "Ahorros" or "Caja y ventanilla"
            or "Créditos" or "Gobierno" or "Cumplimiento" or "Privacidad y seguridad"
            or "Historial de auditoría" or "Auditoría interna";

    private static bool EsSeccionContabilidad(string titulo) =>
        titulo is "Contabilidad" or "Registro y cierre" or "Tesorería" or "Riesgo de cartera";

    private static bool EsSeccionAdministracion(string titulo) =>
        titulo is "Administración" or "Usuarios" or "Organización" or "Sistema" or "Catálogos" or "Productos";

    private static bool EsPantallaOperativaLateral(IPantalla pantalla) =>
        !RegistroDescriptoresPantallas.EstaRegistrada(pantalla.GetType());

    /// <summary>Indica si la barra lateral está contraída a modo compacto.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarraLateralExpandida), nameof(AnchoBarraLateral), nameof(TextoAlternarBarraLateral), nameof(IconoAlternarBarraLateral), nameof(MargenIconoMenuLateral))]
    public partial bool BarraLateralColapsada { get; set; }

    /// <summary>Indica si la barra lateral muestra los rótulos completos.</summary>
    public bool BarraLateralExpandida => !BarraLateralColapsada;

    /// <summary>Ancho visual actual de la barra lateral según su estado.</summary>
    public double AnchoBarraLateral => BarraLateralColapsada ? 64 : 240;

    /// <summary>Etiqueta accesible del botón para alternar el panel lateral.</summary>
    public string TextoAlternarBarraLateral => BarraLateralColapsada ? "Expandir menú lateral" : "Contraer menú lateral";

    /// <summary>Icono contextual para alternar la barra lateral.</summary>
    public IconoSicafin IconoAlternarBarraLateral => BarraLateralColapsada ? IconoSicafin.PanelExpandir : IconoSicafin.Menu;

    /// <summary>Título visible de la pantalla activa en la barra superior.</summary>
    public string TituloPantallaActiva => PantallaActiva?.Titulo ?? "SICAFIN";

    /// <summary>Nombre del módulo al que pertenece la pantalla activa.</summary>
    public string ModuloPantallaActiva => PantallaActiva?.Modulo ?? "Sistema financiero";

    private bool _preferenciaManualBarraLateral;

    /// <summary>Alterna entre barra lateral expandida y compacta.</summary>
    [RelayCommand]
    private void AlternarBarraLateral()
    {
        if (SesionBloqueada)
        {
            return;
        }

        _preferenciaManualBarraLateral = true;
        BarraLateralColapsada = !BarraLateralColapsada;
    }

    /// <summary>
    /// Ajusta automáticamente el colapso de la barra lateral según el ancho visible de la ventana
    /// mientras el usuario no haya fijado una preferencia manual en la sesión actual.
    /// </summary>
    internal void AjustarBarraLateralPorAncho(double anchoVentanaDip)
    {
        if (_preferenciaManualBarraLateral || !double.IsFinite(anchoVentanaDip) || anchoVentanaDip <= 0)
        {
            return;
        }

        if (anchoVentanaDip < AdaptadorPantallaVentana.UmbralColapsoBarraLateralDip)
        {
            BarraLateralColapsada = true;
        }
        else if (anchoVentanaDip >= AdaptadorPantallaVentana.UmbralExpansionBarraLateralDip)
        {
            BarraLateralColapsada = false;
        }
    }

    /// <summary>Activa la pantalla seleccionada en la región de contenido si está autorizada.</summary>
    [RelayCommand]
    private void AbrirPantalla(IPantalla? pantalla)
    {
        if (SesionBloqueada)
        {
            return;
        }

        if (pantalla is not null and not PantallaBajaSocioViewModel && Pantallas.Contains(pantalla))
        {
            SeccionAbierta = null;
            PantallaActiva = pantalla;
            if (pantalla is PantallaEscrituraViewModel escritura)
            {
                escritura.NotificarApertura();
            }
        }
    }

    /// <summary>Abre una portada o pantalla desde el menú principal o accesos frecuentes de la barra lateral.</summary>
    [RelayCommand]
    private void AbrirElementoLateral(ElementoMenuLateral? elemento)
    {
        if (elemento is null || !EstaAutenticado || SesionBloqueada)
        {
            return;
        }

        if (elemento.Pantalla is { } pantalla)
        {
            AbrirPantalla(pantalla);
        }
        else if (elemento.Seccion is { } seccion)
        {
            AbrirSeccion(seccion);
        }
    }
    private void NavegarCuentaAhorro(DestinoCuentaAhorro destino, FilaCuentaAhorroPadron cuenta)
    {
        if (!EstaAutenticado || SesionBloqueada || string.IsNullOrWhiteSpace(cuenta.CuentaAhorroId))
        {
            return;
        }

        switch (destino)
        {
            case DestinoCuentaAhorro.Operaciones when Pantallas.OfType<PantallaOperacionesAhorroViewModel>().FirstOrDefault() is { } operaciones:
                operaciones.AplicarCuentaDesdePadron(cuenta.CuentaAhorroId, cuenta.NumeroCuenta);
                AbrirPantalla(operaciones);
                break;
            case DestinoCuentaAhorro.Bloqueos when Pantallas.OfType<PantallaBloqueosCuentaViewModel>().FirstOrDefault() is { } bloqueos:
                bloqueos.AplicarCuentaDesdePadron(cuenta.CuentaAhorroId, cuenta.NumeroCuenta);
                AbrirPantalla(bloqueos);
                break;
        }
    }
}
