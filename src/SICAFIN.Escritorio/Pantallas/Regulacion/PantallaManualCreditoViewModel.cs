using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para versionar el manual de crédito.</summary>
public sealed record FormularioVersionarManualCredito(PantallaManualCreditoViewModel Pantalla);

/// <summary>Consulta y versionamiento del manual de crédito institucional.</summary>
public sealed partial class PantallaManualCreditoViewModel(CanalServicio canal)
    : PantallaOperativaViewModel(canal), IPantalla
{
    private ArchivoDigitalCargado? _archivo;

    /// <inheritdoc />
    public string Titulo => "Manual de crédito";

    /// <inheritdoc />
    public string Modulo => "Productos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerManualDeCredito];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public IReadOnlyList<string> ClasificacionesArchivo { get; } = ["PUBLICA", "INTERNA", "CONFIDENCIAL"];

    public TablaTextoViewModel TablaNiveles { get; } = new("DESDE", "HASTA", "RIESGO MÁX.", "ÓRGANO", "FIRMAS");
    public TablaTextoViewModel TablaRequisitos { get; } = new("PRODUCTO", "DOCUMENTO", "OBLIGATORIO", "GARANTE", string.Empty);
    public TablaTextoViewModel TablaHistorial { get; } = new("VERSIÓN", "VIGENTE DESDE", "RESOLUCIÓN", "ARCHIVO", "ENVÍO SEPS");
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];

    [ObservableProperty] public partial string FechaReferencia { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenManual { get; private set; } = string.Empty;

    [ObservableProperty] public partial string ResolucionAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionAprobacionSeleccionada { get; set; }
    [ObservableProperty] public partial string VigenteDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaUltimaRevision { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaEnvioSeps { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivo))]
    public partial string ArchivoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ClasificacionArchivo { get; set; } = "INTERNA";
    [ObservableProperty] public partial string? NombreArchivoCargado { get; private set; }
    [ObservableProperty] public partial string NivelesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string RequisitosTexto { get; set; } = string.Empty;

    public string ResumenArchivo => string.IsNullOrWhiteSpace(ArchivoId)
        ? "Sin archivo existente referenciado. Adjunta un archivo nuevo abajo si corresponde."
        : $"Archivo existente vinculado ({ArchivoId.Trim()}).";

    partial void OnResolucionAprobacionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionAprobacionId)))
        {
            ResolucionAprobacionId = value.ResolucionId;
        }
    }

    [RelayCommand]
    private void AbrirVersionarManual()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioVersionarManualCredito(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion() =>
        ResolucionAprobacionId = Canal.Operativo.UltimaResolucionOrganoId ?? string.Empty;

    [RelayCommand]
    private Task ElegirArchivoManualAsync(CancellationToken ct) =>
        ElegirArchivoAsync(archivo =>
        {
            _archivo = archivo;
            NombreArchivoCargado = archivo.Nombre;
        }, ct);

    [RelayCommand]
    private void QuitarArchivoManual()
    {
        _archivo = null;
        NombreArchivoCargado = null;
    }

    [RelayCommand]
    private Task ConsultarManualAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaReferencia, out var fecha))
        {
            AvisarError("La fecha de referencia debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarManualCreditoAsync(
                new ConsultarManualCreditoSolicitud { FechaReferencia = fecha },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito && r.Manual is not null,
            static r => r.Error,
            r =>
            {
                var m = r.Manual;
                var v = m.VersionVigente;
                if (v is not null)
                {
                    TablaNiveles.Cargar(v.NivelesAprobacion.Select(n => new FilaTexto(
                        FormatosOperativos.FormatearDolares(n.MontoDesdeCentavos),
                        n.HasMontoHastaCentavos ? FormatosOperativos.FormatearDolares(n.MontoHastaCentavos) : "Sin límite",
                        n.RiesgoMax,
                        n.OrganoId,
                        n.FirmasRequeridas.ToString(CultureInfo.InvariantCulture))));
                    TablaRequisitos.Cargar(v.RequisitosDocumentales.Select(req => new FilaTexto(
                        req.ProductoId,
                        req.Documento,
                        req.Obligatorio ? "Sí" : "No",
                        req.AplicaGarante ? "Sí" : "No")));
                    ResumenManual = $"Manual {m.Tipo} · Versión vigente v{v.Version} desde {FechaVisible.Formatear(v.VigenteDesde)} · Última revisión {FechaVisible.Formatear(v.FechaUltimaRevision)}.";
                }
                else
                {
                    TablaNiveles.Limpiar();
                    TablaRequisitos.Limpiar();
                    ResumenManual = $"Manual {m.Tipo} sin versión vigente.";
                }

                TablaHistorial.Cargar(m.HistorialVersiones.Select(h => new FilaTexto(
                    $"v{h.Version}",
                    FechaVisible.Formatear(h.VigenteDesde),
                    h.ResolucionAprobacionId,
                    h.ArchivoId,
                    FechaVisible.Formatear(h.FechaEnvioSeps),
                    h.VersionManualId)));
                AvisarExito("Manual de crédito consultado.");
            },
            "No se pudo consultar el manual de crédito.",
            ct,
            LimpiarConsulta);
    }

    [RelayCommand]
    private async Task VersionarManualAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ResolucionAprobacionId, out var resolucion)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaUltimaRevision, out var rev)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaEnvioSeps, out var envioSeps)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoId, out var archivoId)
            || !TryParsearNiveles(NivelesTexto, out var niveles)
            || !TryParsearRequisitos(RequisitosTexto, out var requisitos))
        {
            AvisarError("Verifique resolución, fecha vigente (DD/MM/AAAA), archivo o niveles/requisitos.");
            return;
        }

        if (string.IsNullOrEmpty(archivoId) && _archivo is null)
        {
            AvisarError("Indique el identificador del archivo existente o adjunte el archivo del manual.");
            return;
        }

        var solicitud = new VersionarManualCreditoSolicitud
        {
            ResolucionAprobacionId = resolucion.ToString("D"),
            VigenteDesde = desde,
            FechaUltimaRevision = rev,
            FechaEnvioSeps = envioSeps,
            ArchivoId = archivoId,
        };
        solicitud.NivelesAprobacion.AddRange(niveles);
        solicitud.RequisitosDocumentales.AddRange(requisitos);
        if (_archivo is { } adjunto)
        {
            solicitud.NuevoArchivo = new ArchivoManualDatos
            {
                Nombre = adjunto.Nombre,
                Clasificacion = ClasificacionArchivo,
                Contenido = adjunto.Contenido,
                HuellaSha256Esperada = adjunto.HuellaSha256,
            };
        }

        await EscribirAsync(
            "D12.VersionarManualCredito",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.VersionarManualCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.VersionManual is not null ? null : ErrorPorDefecto(r.Error, "No se pudo versionar el manual de crédito."),
            r =>
            {
                QuitarArchivoManual();
                ResumenManual = $"Nueva versión v{r.VersionManual.Version} ({r.VersionManual.VersionManualId}) vigente desde {FechaVisible.Formatear(r.VersionManual.VigenteDesde)}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Nueva versión del manual de crédito registrada.");
            },
            ct);
    }

    private static bool TryParsearNiveles(string texto, out List<NivelAprobacionDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 5
                || !FormatosOperativos.TryParseCentavos(partes[0], out var desde, permitirCero: true)
                || !FormatosOperativos.TryParseUuid(partes[3], out var organo)
                || !FormatosOperativos.TryParseEntero(partes[4], 1, 20, out var firmas))
            {
                return false;
            }

            var nivel = new NivelAprobacionDatos
            {
                MontoDesdeCentavos = desde,
                RiesgoMax = partes[2].ToUpperInvariant(),
                OrganoId = organo.ToString("D"),
                FirmasRequeridas = firmas,
            };
            if (!string.IsNullOrWhiteSpace(partes[1]))
            {
                if (!FormatosOperativos.TryParseCentavos(partes[1], out var hasta))
                {
                    return false;
                }

                nivel.MontoHastaCentavos = hasta;
            }

            lista.Add(nivel);
        }

        return true;
    }

    private static bool TryParsearRequisitos(string texto, out List<RequisitoDocumentalManualDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length < 2
                || !FormatosOperativos.TryParseUuid(partes[0], out var producto)
                || string.IsNullOrWhiteSpace(partes[1]))
            {
                return false;
            }

            lista.Add(new RequisitoDocumentalManualDatos
            {
                ProductoId = producto.ToString("D"),
                Documento = partes[1],
                Obligatorio = partes.Length < 3 || !partes[2].Equals("NO", StringComparison.OrdinalIgnoreCase),
                AplicaGarante = partes.Length >= 4 && partes[3].Equals("SI", StringComparison.OrdinalIgnoreCase),
            });
        }

        return true;
    }

    private void LimpiarConsulta()
    {
        TablaNiveles.Limpiar();
        TablaRequisitos.Limpiar();
        TablaHistorial.Limpiar();
        ResumenManual = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarManualCommand);
        ElegirArchivoManualCommand.Cancel();
        QuitarArchivoManual();
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarManualCommand);
        ElegirArchivoManualCommand.Cancel();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FechaReferencia = ResolucionAprobacionId = VigenteDesde = FechaUltimaRevision =
            FechaEnvioSeps = ArchivoId = NivelesTexto = RequisitosTexto = string.Empty;
        ClasificacionArchivo = "INTERNA";
        ResolucionAprobacionSeleccionada = null;
        QuitarArchivoManual();
        LimpiarConsulta();
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var consultaTask = ConsultarManualCommand.CanExecute(null) ? ConsultarManualCommand.ExecuteAsync(null) : Task.CompletedTask;
        await Task.WhenAll(organosTask, consultaTask);

        var (_, resoluciones, aviso) = await organosTask.ConfigureAwait(false);
        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        ResolucionAprobacionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionAprobacionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionAprobacionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }
}
