using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

/// <summary>Acceso a una sección o a una pantalla autorizada.</summary>
public sealed record AccesoSeccion(
    string Titulo,
    IPantalla? Pantalla = null,
    MaterialIconKind? IconoExplicito = null,
    Action? AccionAlAbrir = null)
{
    /// <summary>Icono institucional compartido por las portadas y los menús.</summary>
    public MaterialIconKind Icono => IconoExplicito ?? (Titulo == "Créditos atrasados"
        ? MaterialIconKind.Finance
        : Pantalla is { } pantalla
            ? RegistroDescriptoresPantallas.ObtenerIcono(pantalla.GetType())
            : Titulo switch
            {
                "Institución" or "Organización" or "Gobierno" => MaterialIconKind.OfficeBuildingOutline,
                "Caja y ventanilla" => MaterialIconKind.CashRegister,
                "Créditos" => MaterialIconKind.CreditCardOutline,
                "Contabilidad" or "Registro y cierre" => MaterialIconKind.BookSearchOutline,
                "Tesorería" => MaterialIconKind.BankOutline,
                "Riesgo de cartera" or "Cumplimiento" or "Privacidad y seguridad" => MaterialIconKind.ShieldCheckOutline,
                "Historial de auditoría" => MaterialIconKind.History,
                "Auditoría interna" => MaterialIconKind.ScaleBalance,
                "Reportes" => MaterialIconKind.FileChartOutline,
                "Usuarios" or "Socios" => MaterialIconKind.AccountGroupOutline,
                "Productos" or "Ahorros" => MaterialIconKind.PiggyBankOutline,
                _ => MaterialIconKind.CogOutline,
            });
}

/// <summary>Portada de un nivel de navegación; no posee formularios de captura.</summary>
public sealed record PortadaSeccion(string Titulo, string Ruta, IReadOnlyList<AccesoSeccion> Accesos);

/// <summary>Entrada de navegación o acceso frecuente mostrado en la barra lateral.</summary>
public sealed record ElementoMenuLateral(
    string Clave,
    string Titulo,
    MaterialIconKind Icono,
    string? Seccion = null,
    IPantalla? Pantalla = null,
    bool Seleccionado = false);

public sealed partial class MainWindowViewModel
{
    /// <summary>Portada de navegación abierta en la región de contenido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarPantallaActiva), nameof(MostrarDashboardInicio), nameof(MostrarPortadaSeccion), nameof(ComandoGuiaPagina))]
    [NotifyPropertyChangedFor(nameof(EsModuloInstitucion), nameof(EsModuloContabilidad), nameof(EsModuloReportes), nameof(EsModuloAdministracion))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(ElementosMenuLateral))]
    public partial PortadaSeccion? SeccionAbierta { get; private set; }

    /// <summary>Indica si se muestra la vista funcional en lugar de la portada.</summary>
    public bool MostrarPantallaActiva => SeccionAbierta is null;

    /// <summary>Inicio usa el tablero dinámico; las demás secciones mantienen su portada de navegación.</summary>
    public bool MostrarDashboardInicio => SeccionAbierta?.Titulo == "Inicio" && PantallaInicio is not null;

    /// <summary>Indica que debe mostrarse la portada de navegación, no el tablero.</summary>
    public bool MostrarPortadaSeccion => !MostrarPantallaActiva && !MostrarDashboardInicio;

    private static readonly Dictionary<string, string> PadresSeccion = new(StringComparer.Ordinal)
    {
        ["Institución"] = "Inicio",
        ["Socios"] = "Institución",
        ["Créditos"] = "Institución",
        ["Ahorros"] = "Institución",
        ["Caja y ventanilla"] = "Institución",
        ["Gobierno"] = "Institución",
        ["Cumplimiento"] = "Institución",
        ["Privacidad y seguridad"] = "Institución",
        ["Historial de auditoría"] = "Institución",
        ["Auditoría interna"] = "Institución",
        ["Contabilidad"] = "Inicio",
        ["Registro y cierre"] = "Contabilidad",
        ["Tesorería"] = "Contabilidad",
        ["Riesgo de cartera"] = "Contabilidad",
        ["Reportes"] = "Inicio",
        ["Administración"] = "Inicio",
        ["Usuarios"] = "Administración",
        ["Organización"] = "Administración",
        ["Sistema"] = "Administración",
        ["Parámetros y feriados"] = "Sistema",
        ["Catálogos"] = "Sistema",
        ["Operación técnica"] = "Sistema",
        ["Productos"] = "Administración",
    };

    [RelayCommand]
    private void AbrirSeccion(string? seccion)
    {
        if (!EstaAutenticado || SesionBloqueada || seccion is null || (seccion != "Inicio" && !PadresSeccion.ContainsKey(seccion)))
        {
            return;
        }

        var accesos = ObtenerAccesosSeccion(seccion);
        if (seccion != "Inicio" && accesos.Count == 0)
        {
            return;
        }

        var ruta = seccion;
        for (var nivel = seccion; PadresSeccion.TryGetValue(nivel, out var padre); nivel = padre)
        {
            ruta = $"{padre} › {ruta}";
        }

        SeccionAbierta = new(seccion, ruta, accesos);
    }

    [RelayCommand]
    private void AbrirAccesoSeccion(AccesoSeccion? acceso)
    {
        if (!EstaAutenticado || SesionBloqueada || acceso is null)
        {
            return;
        }

        if (acceso.Pantalla is { } pantalla)
        {
            AbrirPantalla(pantalla);
            acceso.AccionAlAbrir?.Invoke();
        }
        else
        {
            AbrirSeccion(acceso.Titulo);
        }
    }

    internal IReadOnlyList<AccesoSeccion> ObtenerAccesosSeccion(string seccion)
    {
        var hojas = RegistroDescriptoresPantallas.FiltrarPorSeccion(Pantallas, seccion);
        if (string.Equals(seccion, "Socios", StringComparison.Ordinal))
        {
            return ObtenerAccesosSocios(hojas);
        }

        if (string.Equals(seccion, "Reportes", StringComparison.Ordinal))
        {
            var reportes = hojas.Select(p => new AccesoSeccion(p.Titulo, p)).ToList();
            if (AccesoCreditosAtrasadosReportes is { } creditosAtrasados)
            {
                reportes.Add(new AccesoSeccion("Créditos atrasados", creditosAtrasados));
            }

            return reportes;
        }

        return [.. hojas.Select(p => new AccesoSeccion(p.Titulo, p)),
            .. PadresSeccion.Where(par => par.Value == seccion && ObtenerAccesosSeccion(par.Key).Count > 0)
                .Select(par => new AccesoSeccion(par.Key))];
    }

    private static List<AccesoSeccion> ObtenerAccesosSocios(IReadOnlyList<IPantalla> hojas) =>
    [
        .. hojas.Select(pantalla => pantalla switch
        {
            PantallaSociosViewModel => new AccesoSeccion("Lista de socios", pantalla, MaterialIconKind.AccountMultipleOutline),
            PantallaFichaSocioViewModel => new AccesoSeccion("Ficha de socio", pantalla, MaterialIconKind.CardAccountDetailsOutline),
            PantallaAdmisionSocioViewModel => new AccesoSeccion("Admisión de socio", pantalla, MaterialIconKind.AccountCheckOutline),
            PantallaLiquidacionHaberesViewModel => new AccesoSeccion("Liquidación de haberes", pantalla, MaterialIconKind.CashMultiple),
            _ => new AccesoSeccion(pantalla.Titulo, pantalla),
        }),
    ];

    private async Task NavegarSocios(DestinoSocios destino, OpcionBusquedaSocio? socio)
    {
        if (!EstaAutenticado || SesionBloqueada || _canal is null || _canal.ComandoPendienteId is not null)
        {
            return;
        }

        var pantalla = destino == DestinoSocios.Padron
            ? Pantallas.OfType<PantallaSociosViewModel>().FirstOrDefault()
            : Pantallas.FirstOrDefault(p => p is IPantallaConIntencionSocios participante && participante.DestinoSocios == destino);
        if (pantalla is null)
        {
            return;
        }

        if (socio is not null && pantalla is PantallaEscrituraViewModel { PuedeEditar: false }
            or PantallaFichaSocioViewModel { MostrarEditorContacto: true })
        {
            MostrarNotificacion(TipoNotificacion.Advertencia,
                "Termine la operación abierta en la pantalla de destino y vuelva a seleccionar al socio.");
            return;
        }

        if (pantalla is PantallaBajaSocioViewModel baja)
        {
            if (socio is { Estado: "ACTIVO", SocioId.Length: > 0 } && baja.PuedeDarDeBajaSocio
                && FormularioFlotanteActivo is not { MostrarFormularioFlotante: true })
            {
                DesvincularBajaContextual();
                _bajaContextual = baja;
                baja.AvisoEmitido += AlEmitirAvisoPantalla;
                baja.ErrorDeVistaEmitido += AlEmitirErrorDeVista;
                baja.PropertyChanged += AlCambiarBajaContextual;

                var abierta = false;
                try
                {
                    await baja.AbrirBajaContextualAsync(socio);
                    abierta = ReferenceEquals(_bajaContextual, baja) && baja.MostrarFormularioFlotante;
                    if (abierta)
                    {
                        OnPropertyChanged(nameof(FormularioFlotanteActivo));
                    }
                }
                finally
                {
                    if (!abierta && ReferenceEquals(_bajaContextual, baja))
                    {
                        DesvincularBajaContextual();
                    }
                }
            }

            return;
        }

        _canal.Operativo.PrepararIntencionSocios(socio is null ? null : new IntencionSocios(destino, socio));
        AbrirPantalla(pantalla);
        if (_canal.Operativo.TomarIntencionSocios(destino) is { } intencion && pantalla is IPantallaConIntencionSocios receptor)
        {
            await receptor.AplicarIntencionSociosAsync(intencion);
        }
    }

    private PantallaBajaSocioViewModel? _bajaContextual;

    private void AlCambiarBajaContextual(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PantallaBajaSocioViewModel.MostrarFormularioFlotante)
            && _bajaContextual is { MostrarFormularioFlotante: false } baja && ReferenceEquals(sender, baja))
        {
            DesvincularBajaContextual();
            OnPropertyChanged(nameof(FormularioFlotanteActivo));
        }
    }

    private void DesvincularBajaContextual()
    {
        if (_bajaContextual is { } baja)
        {
            baja.PropertyChanged -= AlCambiarBajaContextual;
            baja.AvisoEmitido -= AlEmitirAvisoPantalla;
            baja.ErrorDeVistaEmitido -= AlEmitirErrorDeVista;
            _bajaContextual = null;
        }
    }
}
