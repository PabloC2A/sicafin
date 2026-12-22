using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record SocioMultaSeleccionado(string Id, string Etiqueta);

/// <summary>Imposición de multas estatutarias a socios desde una sesión aprobada.</summary>
public sealed partial class PantallaMultasSociosViewModel : PantallaOperativaViewModel, IPantalla
{
    private static readonly char[] SeparadoresSocios = [',', ';', '\r', '\n', ' '];
    private bool _asignandoSocio;

    /// <summary>Inicializa la pantalla de multas con buscador predictivo de socios.</summary>
    public PantallaMultasSociosViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocio = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioMultaAsync, TextoSocioEditadoAsync);
        BuscadorSocio.PropertyChanged += AlEditarBuscadorSocio;
    }

    /// <summary>Buscador predictivo de socios para agregar a la multa.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorSocio { get; }

    private Task SeleccionarSocioMultaAsync(OpcionBusquedaSocio socio)
    {
        if (string.IsNullOrWhiteSpace(socio.SocioId))
        {
            return Task.CompletedTask;
        }

        _asignandoSocio = true;
        try
        {
            _sociosMulta[socio.SocioId] = socio.NombreCompleto;
            var ids = ParsearSocios(SociosIdsTexto) ?? [];
            SociosIdsTexto = string.Join(", ", ids.Append(socio.SocioId).Distinct(StringComparer.OrdinalIgnoreCase));
            OnPropertyChanged(nameof(ResumenSociosMulta));
            BuscadorSocio.Texto = string.Empty;
        }
        finally
        {
            _asignandoSocio = false;
        }

        return Task.CompletedTask;
    }

    private Task TextoSocioEditadoAsync(string texto)
    {
        if (!_asignandoSocio)
        {
            AgregarSocioCommand.Cancel();
        }

        return Task.CompletedTask;
    }

    private void AlEditarBuscadorSocio(object? sender, PropertyChangedEventArgs e)
    {
        if (!_asignandoSocio && e.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            AgregarSocioCommand.Cancel();
        }
    }

    /// <inheritdoc />
    public string Titulo => "Multas a socios";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MultarSocio];


    private ServicioGobierno.ServicioGobiernoClient Cliente => Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>();

    public IReadOnlyList<OpcionContrato> Causales { get; } =
    [
        OpcionContrato.De(CausalMultaSocioContrato.CausalMultaInasistencia, "Inasistencia a sesión"),
        OpcionContrato.De(CausalMultaSocioContrato.CausalMultaOtraFaltaEstatuto, "Otra falta estatutaria"),
    ];

    public TablaTextoViewModel TablaCargos { get; } = new("CARGO", "SOCIO", "FECHA", "VALOR", "ESTADO");

    /// <summary>Destinatarios incorporados.</summary>
    public ObservableCollection<SocioMultaSeleccionado> SociosSeleccionados { get; } = [];
    /// <summary>Indica si faltan destinatarios.</summary>
    public bool SinSociosSeleccionados => SociosSeleccionados.Count == 0;

    [ObservableProperty] public partial string SesionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenSociosMulta))]
    [ObservableProperty] public partial string SociosIdsTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Causal { get; set; }
    [ObservableProperty] public partial string MontoBaseTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string Observacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenMulta { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var operativo = Canal.Operativo;
        SesionId = operativo.UltimaSesionOrganoId ?? string.Empty;
        if (operativo.UltimoSocioId is { Length: > 0 } socio && string.IsNullOrWhiteSpace(SociosIdsTexto))
        {
            SociosIdsTexto = socio;
        }
    }

    [RelayCommand]
    private void SolicitarMulta()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Causal is not { } causal
            || !FormatosOperativos.TryParseUuid(SesionId, out var sesion)
            || !FormatosOperativos.TryParseUuid(ConceptoId, out var concepto))
        {
            AvisarError("Verifique el identificador de la sesión, el identificador del concepto de cargo y la causal de multa.");
            return;
        }

        var socios = ParsearSocios(SociosIdsTexto);
        if (socios is null || socios.Count == 0)
        {
            AvisarError("Ingrese al menos un identificador válido de socio (separados por coma o salto de línea).");
            return;
        }

        var solicitud = new MultarSocioSolicitud
        {
            SesionId = sesion.ToString("D"),
            ConceptoId = concepto.ToString("D"),
            Causal = causal.Como<CausalMultaSocioContrato>(),
            Observacion = Observacion.Trim(),
        };
        solicitud.SociosIds.AddRange(socios);

        if (!string.IsNullOrWhiteSpace(MontoBaseTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(MontoBaseTexto, out var montoBase))
            {
                AvisarError("El monto base debe ser un importe positivo en dólares.");
                return;
            }

            solicitud.MontoBaseCentavos = montoBase;
        }

        if (solicitud.HasMontoBaseCentavos && solicitud.MontoBaseCentavos > long.MaxValue / socios.Count)
        {
            AvisarError("El total base supera el importe admitido.");
            return;
        }

        var nombres = new Dictionary<string, string>(_sociosMulta, StringComparer.OrdinalIgnoreCase);
        var contexto = CapturarContexto();
        var detalleMonto = solicitud.HasMontoBaseCentavos
            ? $" Base por socio: {FormatosOperativos.FormatearDolares(solicitud.MontoBaseCentavos)}. Total base: {FormatosOperativos.FormatearDolares(checked(solicitud.MontoBaseCentavos * socios.Count))}."
            : " El importe definitivo se calculará en el servidor.";
        Confirmar(
            "Aplicar multas a socios",
            $"Se generarán cargos pendientes para {socios.Count} socio(s) bajo la causal {causal.Etiqueta}.{detalleMonto}",
            "Imponer multas",
            ct => contexto != CapturarContexto() ? CancelarMultaModificada() : EscribirAsync(
                "D4.MultarSocio",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.MultarSocioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Multa is not null ? null : ErrorPorDefecto(r.Error, "No se pudieron imponer las multas."),
                r =>
                {
                    var m = r.Multa;
                    TablaCargos.Cargar(m.Cargos.Select(c => new FilaTexto(
                        $"Referencia {c.CargoSocioId[..Math.Min(8, c.CargoSocioId.Length)]}",
                        nombres.GetValueOrDefault(c.SocioId) ?? "Socio de la sesión",
                        FechaVisible.Formatear(c.Fecha),
                        FormatosOperativos.FormatearDolares(c.ValorCentavos),
                        EtiquetaEstado(c.Estado),
                        c.CargoSocioId)));
                    ResumenMulta = $"Concepto {m.CodigoConcepto} · Fecha {FechaVisible.Formatear(m.Fecha)} · Total {FormatosOperativos.FormatearDolares(m.TotalCargosCentavos)} ({m.Cargos.Count} cargo(s)).";
                    AvisarExito("Multas aplicadas y registradas como cargos pendientes.");
                },
                ct));
    }

    private Task CancelarMultaModificada()
    {
        AvisarError("Los datos de la multa cambiaron. Revise y confirme nuevamente.");
        return Task.CompletedTask;
    }

    private (string, string, OpcionContrato?, string, string, string) CapturarContexto() =>
        (SesionId, ConceptoId, Causal, MontoBaseTexto, Observacion, SociosIdsTexto);

    private static List<string>? ParsearSocios(string texto)
    {
        var partes = texto.Split(SeparadoresSocios, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var resultado = new List<string>(partes.Length);
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parte in partes)
        {
            if (!FormatosOperativos.TryParseUuid(parte, out var socio))
            {
                return null;
            }

            var normalizado = socio.ToString("D");
            if (vistos.Add(normalizado))
            {
                resultado.Add(normalizado);
            }
        }

        return resultado;
    }

    private static string EtiquetaEstado(EstadoCargoSocioContrato estado) => estado switch
    {
        EstadoCargoSocioContrato.EstadoCargoSocioPendiente => "Pendiente",
        EstadoCargoSocioContrato.EstadoCargoSocioPagado => "Pagado",
        EstadoCargoSocioContrato.EstadoCargoSocioCondonado => "Condonado",
        _ => "No especificado",
    };

    protected override void LimpiarFormulario()
    {
        SesionSeleccionada = null;
        LimpiarSociosSeleccionados();
        SesionId = ConceptoId = SociosIdsTexto = MontoBaseTexto = Observacion = ResumenMulta = string.Empty;
        Causal = null;
        TablaCargos.Limpiar();
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionSesionOrganoCatalogo> SesionesDisponibles { get; private set; } = [];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionSesionOrganoCatalogo? SesionSeleccionada { get; set; }

    partial void OnSesionSeleccionadaChanged(OpcionSesionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.SesionId) || string.IsNullOrWhiteSpace(SesionId)))
        {
            SesionId = value.SesionId;
        }
    }


    partial void OnSesionIdChanged(string value) =>
        SesionSeleccionada = SesionesDisponibles.FirstOrDefault(opcion => opcion.SesionId == value);


    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (sesiones, _, aviso) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        SesionesDisponibles = sesiones;
        SesionSeleccionada = SesionesDisponibles.FirstOrDefault(opcion => opcion.SesionId == SesionId);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }


    private readonly Dictionary<string, string> _sociosMulta = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    public partial string IdentificacionSocioBusqueda { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MostrarCapturaSocios { get; private set; }

    /// <summary>Personas incorporadas al formulario de multa.</summary>
    public string ResumenSociosMulta
    {
        get
        {
            var socios = ParsearSocios(SociosIdsTexto);
            if (socios is not { Count: > 0 })
            {
                return "Agregue al menos un socio.";
            }

            return string.Join(Environment.NewLine, socios.Select((id, indice) =>
                _sociosMulta.TryGetValue(id, out var nombre) ? nombre : $"Socio incorporado ({indice + 1})"));
        }
    }

    partial void OnIdentificacionSocioBusquedaChanged(string value) => AgregarSocioCommand.Cancel();

    [RelayCommand]
    private async Task AgregarSocioAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var documento = IdentificacionSocioBusqueda.Trim();
        if (documento.Length is not (10 or 13) || !documento.All(char.IsAsciiDigit))
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Ingrese una cédula o RUC válido.");
            return;
        }

        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, documento.Length == 13 ? "R" : "C", documento, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        if (socio is not { EsSocio: true, SocioId: { Length: > 0 } id })
        {
            MostrarCapturaSocios = aviso is not null;
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró un socio con esa identificación.");
            return;
        }

        _sociosMulta[id] = socio.NombreCompleto;
        var ids = ParsearSocios(SociosIdsTexto) ?? [];
        SociosIdsTexto = string.Join(", ", ids.Append(id).Distinct(StringComparer.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(ResumenSociosMulta));
        IdentificacionSocioBusqueda = string.Empty;
    }

    partial void OnSociosIdsTextoChanged(string value)
    {
        SociosSeleccionados.Clear();
        OnPropertyChanged(nameof(SinSociosSeleccionados));
        if (ParsearSocios(value) is not { } ids)
        {
            return;
        }

        foreach (var id in ids)
        {
            SociosSeleccionados.Add(new(id, _sociosMulta.GetValueOrDefault(id) ?? $"Socio · referencia {id[..8]}"));
        }
        OnPropertyChanged(nameof(SinSociosSeleccionados));
    }

    [RelayCommand]
    private void QuitarSocio(SocioMultaSeleccionado? socio)
    {
        var socios = ParsearSocios(SociosIdsTexto);
        if (socios is not null && socio is not null)
        {
            socios.RemoveAll(id => string.Equals(id, socio.Id, StringComparison.OrdinalIgnoreCase));
            _sociosMulta.Remove(socio.Id);
            SociosIdsTexto = string.Join(", ", socios);
        }
    }

    private void LimpiarSociosSeleccionados()
    {
        AgregarSocioCommand.Cancel();
        _asignandoSocio = true;
        try
        {
            BuscadorSocio.Texto = string.Empty;
        }
        finally
        {
            _asignandoSocio = false;
        }
        _sociosMulta.Clear();
        IdentificacionSocioBusqueda = string.Empty;
        MostrarCapturaSocios = false;
    }

    protected override void AlCambiarUsuario()
    {
        SesionesDisponibles = [];
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        BuscadorSocio.PropertyChanged -= AlEditarBuscadorSocio;
        AgregarSocioCommand.Cancel();
        base.AlLiberar();
    }

}
