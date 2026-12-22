using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para versionar el manual de crédito.</summary>
public sealed record FormularioVersionarManualCredito(PantallaManualCreditoViewModel Pantalla);

/// <summary>Opción seleccionable de órgano o producto dentro del editor de manual de crédito.</summary>
public sealed record OpcionCatalogoManual(string Id, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Fila editable de nivel de aprobación del manual de crédito.</summary>
public sealed record FilaNivelManualEntrada(
    long MontoDesdeCentavos,
    long? MontoHastaCentavos,
    string RiesgoMax,
    string OrganoId,
    string OrganoNombre,
    int FirmasRequeridas,
    string Resumen);

/// <summary>Fila editable de requisito documental del manual de crédito.</summary>
public sealed record FilaRequisitoManualEntrada(
    string ProductoId,
    string ProductoNombre,
    string Documento,
    bool Obligatorio,
    bool AplicaGarante,
    string Resumen);

/// <summary>Consulta y versionamiento del manual de crédito institucional.</summary>
public sealed partial class PantallaManualCreditoViewModel(CanalServicio canal)
    : PantallaOperativaViewModel(canal), IPantalla
{
    private ArchivoDigitalCargado? _archivo;
    private VersionManualCreditoDatos? _versionVigente;
    private readonly Dictionary<string, string> _nombresOrganos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _nombresProductos = new(StringComparer.OrdinalIgnoreCase);
    private bool _suprimirAvisoConsulta;

    /// <inheritdoc />
    public string Titulo => "Manual de crédito";

    /// <inheritdoc />
    public string Modulo => "Productos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerManualDeCredito];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public IReadOnlyList<string> ClasificacionesArchivo { get; } = ["Pública", "Interna", "Confidencial"];
    public IReadOnlyList<string> RiesgosDisponibles { get; } = ["A1", "A2", "A3", "B1", "B2", "C1", "C2", "D", "E"];

    public sealed record OpcionArchivoManual(string Id, string Etiqueta) : IOpcionEtiqueta;

    public ObservableCollection<OpcionArchivoManual> ArchivosDisponibles { get; } = [new(string.Empty, "No reutilizar archivo")];
    public ObservableCollection<OpcionCatalogoManual> OrganosDisponibles { get; } = [];
    public ObservableCollection<OpcionCatalogoManual> ProductosDisponibles { get; } = [];
    public ObservableCollection<FilaNivelManualEntrada> NivelesEntrada { get; } = [];
    public ObservableCollection<FilaRequisitoManualEntrada> RequisitosEntrada { get; } = [];

    [ObservableProperty] public partial string NivelMontoDesdeTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NivelMontoHastaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NivelRiesgoMax { get; set; } = "B1";
    [ObservableProperty] public partial OpcionCatalogoManual? NivelOrganoSeleccionado { get; set; }
    [ObservableProperty] public partial string NivelFirmasTexto { get; set; } = "1";

    [ObservableProperty] public partial OpcionCatalogoManual? ReqProductoSeleccionado { get; set; }
    [ObservableProperty] public partial string ReqDocumentoNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial bool ReqObligatorio { get; set; } = true;
    [ObservableProperty] public partial bool ReqAplicaGarante { get; set; }

    [ObservableProperty] public partial OpcionArchivoManual? ArchivoSeleccionado { get; set; }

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

    [ObservableProperty] public partial string ClasificacionArchivo { get; set; } = "Interna";
    [ObservableProperty] public partial string? NombreArchivoCargado { get; private set; }
    [ObservableProperty] public partial string NivelesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string RequisitosTexto { get; set; } = string.Empty;

    public string ResumenArchivo => string.IsNullOrWhiteSpace(ArchivoId)
        ? "Sin archivo existente referenciado. Adjunta un archivo nuevo abajo si corresponde."
        : "Archivo existente vinculado.";

    public int CantidadNiveles => TablaNiveles.Paginador.TotalRegistros;
    public int CantidadRequisitos => TablaRequisitos.Paginador.TotalRegistros;
    public int CantidadVersiones => TablaHistorial.Paginador.TotalRegistros;

    private void NotificarIndicadores()
    {
        OnPropertyChanged(nameof(CantidadNiveles));
        OnPropertyChanged(nameof(CantidadRequisitos));
        OnPropertyChanged(nameof(CantidadVersiones));
    }

    partial void OnArchivoSeleccionadoChanged(OpcionArchivoManual? value)
    {
        if (value is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(value.Id))
        {
            QuitarArchivoManual();
        }

        ArchivoId = value.Id;
    }

    private void ActualizarArchivos(ManualCreditoDatos? manual)
    {
        ArchivoSeleccionado = null;
        ArchivoId = string.Empty;
        ArchivosDisponibles.Clear();
        ArchivosDisponibles.Add(new(string.Empty, "No reutilizar archivo"));
        if (manual is null)
        {
            return;
        }

        IEnumerable<VersionManualCreditoDatos> versiones = manual.HistorialVersiones;
        if (manual.VersionVigente is { } vigente)
        {
            versiones = versiones.Prepend(vigente);
        }

        foreach (var version in versiones.Where(v => !string.IsNullOrWhiteSpace(v.ArchivoId)).DistinctBy(v => v.ArchivoId))
        {
            ArchivosDisponibles.Add(new(version.ArchivoId, $"Archivo de la versión {version.Version} · {FechaVisible.Formatear(version.VigenteDesde)}"));
        }
    }

    partial void OnResolucionAprobacionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        ResolucionAprobacionId = value?.ResolucionId ?? string.Empty;
    }

    [RelayCommand]
    private void AbrirVersionarManual()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        RefrescarCatalogosEditor();
        PrecargarFilasDesdeVersionVigente();
        AbrirDrawerFlotante(new FormularioVersionarManualCredito(this));
    }

    [RelayCommand]
    private void AgregarNivelEntrada()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseCentavos(NivelMontoDesdeTexto, out var desde, permitirCero: true)
            || NivelOrganoSeleccionado is not { Id.Length: > 0 } organo
            || !FormatosOperativos.TryParseEntero(NivelFirmasTexto, 1, 20, out var firmas))
        {
            AvisarError("Verifique monto desde, órgano de aprobación y cantidad de firmas (1-20).");
            return;
        }

        long? hasta = null;
        if (!string.IsNullOrWhiteSpace(NivelMontoHastaTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(NivelMontoHastaTexto, out var hastaVal))
            {
                AvisarError("El monto hasta debe ser un valor válido en dólares.");
                return;
            }

            hasta = hastaVal;
        }

        var riesgo = string.IsNullOrWhiteSpace(NivelRiesgoMax) ? "B1" : NivelRiesgoMax.ToUpperInvariant();
        var hastaEtiqueta = hasta.HasValue ? FormatosOperativos.FormatearDolares(hasta.Value) : "Sin límite";
        NivelesEntrada.Add(new FilaNivelManualEntrada(
            desde,
            hasta,
            riesgo,
            organo.Id,
            organo.Etiqueta,
            firmas,
            $"{FormatosOperativos.FormatearDolares(desde)} – {hastaEtiqueta} · {riesgo} · {organo.Etiqueta} · {firmas} firma(s)"));
        NivelMontoDesdeTexto = NivelMontoHastaTexto = string.Empty;
        NivelFirmasTexto = "1";
    }

    [RelayCommand]
    private void QuitarNivelEntrada(FilaNivelManualEntrada? fila)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (fila is not null)
        {
            NivelesEntrada.Remove(fila);
        }
    }

    [RelayCommand]
    private void AgregarRequisitoEntrada()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (ReqProductoSeleccionado is not { Id.Length: > 0 } producto
            || string.IsNullOrWhiteSpace(ReqDocumentoNombre))
        {
            AvisarError("Seleccione el producto e ingrese el nombre del documento.");
            return;
        }

        var documento = ReqDocumentoNombre.Trim();
        var flags = $"{(ReqObligatorio ? "Obligatorio" : "Opcional")}{(ReqAplicaGarante ? " · Aplica garante" : string.Empty)}";
        RequisitosEntrada.Add(new FilaRequisitoManualEntrada(
            producto.Id,
            producto.Etiqueta,
            documento,
            ReqObligatorio,
            ReqAplicaGarante,
            $"{producto.Etiqueta} · {documento} · {flags}"));
        ReqDocumentoNombre = string.Empty;
        ReqObligatorio = true;
        ReqAplicaGarante = false;
    }

    [RelayCommand]
    private void QuitarRequisitoEntrada(FilaRequisitoManualEntrada? fila)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (fila is not null)
        {
            RequisitosEntrada.Remove(fila);
        }
    }

    private void RefrescarCatalogosEditor()
    {
        OrganosDisponibles.Clear();
        foreach (var par in _nombresOrganos.OrderBy(static p => p.Value, StringComparer.OrdinalIgnoreCase))
        {
            OrganosDisponibles.Add(new OpcionCatalogoManual(par.Key, par.Value));
        }

        ProductosDisponibles.Clear();
        foreach (var par in _nombresProductos.OrderBy(static p => p.Value, StringComparer.OrdinalIgnoreCase))
        {
            ProductosDisponibles.Add(new OpcionCatalogoManual(par.Key, par.Value));
        }
    }

    private void PrecargarFilasDesdeVersionVigente()
    {
        if (_versionVigente is null || NivelesEntrada.Count > 0 || RequisitosEntrada.Count > 0)
        {
            return;
        }

        foreach (var n in _versionVigente.NivelesAprobacion)
        {
            var nombre = NombreOrgano(n.OrganoId);
            long? hasta = n.HasMontoHastaCentavos ? n.MontoHastaCentavos : null;
            var hastaEtiqueta = hasta.HasValue ? FormatosOperativos.FormatearDolares(hasta.Value) : "Sin límite";
            NivelesEntrada.Add(new FilaNivelManualEntrada(
                n.MontoDesdeCentavos,
                hasta,
                n.RiesgoMax,
                n.OrganoId,
                nombre,
                n.FirmasRequeridas,
                $"{FormatosOperativos.FormatearDolares(n.MontoDesdeCentavos)} – {hastaEtiqueta} · {EtiquetasRegulacion.Visible(n.RiesgoMax)} · {nombre} · {n.FirmasRequeridas} firma(s)"));
        }

        foreach (var req in _versionVigente.RequisitosDocumentales)
        {
            var nombreProd = NombreProducto(req.ProductoId);
            var flags = $"{(req.Obligatorio ? "Obligatorio" : "Opcional")}{(req.AplicaGarante ? " · Aplica garante" : string.Empty)}";
            RequisitosEntrada.Add(new FilaRequisitoManualEntrada(
                req.ProductoId,
                nombreProd,
                req.Documento,
                req.Obligatorio,
                req.AplicaGarante,
                $"{nombreProd} · {req.Documento} · {flags}"));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var id = Canal.Operativo.UltimaResolucionOrganoId;
        ResolucionAprobacionSeleccionada = ResolucionesDisponibles.FirstOrDefault(
            r => string.Equals(r.ResolucionId, id, StringComparison.OrdinalIgnoreCase));
    }

    [RelayCommand]
    private Task ElegirArchivoManualAsync(CancellationToken ct)
    {
        var sesion = VersionSesion;
        return ElegirArchivoAsync(archivo =>
        {
            if (!MostrarFormularioFlotante || !EsSesionVigente(sesion))
            {
                return;
            }

            _archivo = archivo;
            ArchivoSeleccionado = null;
            ArchivoId = string.Empty;
            NombreArchivoCargado = archivo.Nombre;
        }, ct);
    }

    [RelayCommand]
    private void QuitarArchivoManual()
    {
        CancelarCargaArchivoActiva();
        _archivo = null;
        NombreArchivoCargado = null;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(MostrarFormularioFlotante) && !MostrarFormularioFlotante)
        {
            QuitarArchivoManual();
        }
    }

    [RelayCommand]
    private void LimpiarFechaReferencia()
    {
        FechaReferencia = string.Empty;
        if (ConsultarManualCommand.CanExecute(null))
        {
            ConsultarManualCommand.Execute(null);
        }
    }

    private async Task ConsultarManualSilenciosoAsync(CancellationToken ct)
    {
        _suprimirAvisoConsulta = true;
        try
        {
            await ConsultarManualAsync(ct);
        }
        finally
        {
            _suprimirAvisoConsulta = false;
        }
    }

    [RelayCommand]
    private Task ConsultarManualAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaReferencia, out var fecha))
        {
            AvisarError("La fecha de referencia debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        var anunciar = !_suprimirAvisoConsulta;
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
                ActualizarArchivos(m);
                var v = m.VersionVigente;
                _versionVigente = v;
                RefrescarCatalogosEditor();
                if (v is not null)
                {
                    TablaNiveles.Cargar(v.NivelesAprobacion.Select(n => new FilaTexto(
                        FormatosOperativos.FormatearDolares(n.MontoDesdeCentavos),
                        n.HasMontoHastaCentavos ? FormatosOperativos.FormatearDolares(n.MontoHastaCentavos) : "Sin límite",
                        EtiquetasRegulacion.Visible(n.RiesgoMax),
                        NombreOrgano(n.OrganoId),
                        n.FirmasRequeridas.ToString(CultureInfo.InvariantCulture))));
                    TablaRequisitos.Cargar(v.RequisitosDocumentales.Select(req => new FilaTexto(
                        NombreProducto(req.ProductoId),
                        req.Documento,
                        req.Obligatorio ? "Sí" : "No",
                        req.AplicaGarante ? "Sí" : "No")));
                    ResumenManual = $"Manual de crédito · Versión vigente v{v.Version} desde {FechaVisible.Formatear(v.VigenteDesde)} · Última revisión {FechaVisible.Formatear(v.FechaUltimaRevision)}.";
                }
                else
                {
                    TablaNiveles.Limpiar();
                    TablaRequisitos.Limpiar();
                    ResumenManual = "Manual de crédito sin versión vigente.";
                }

                TablaHistorial.Cargar(m.HistorialVersiones.Select(h => new FilaTexto(
                    $"v{h.Version}",
                    FechaVisible.Formatear(h.VigenteDesde),
                    NombreResolucion(h.ResolucionAprobacionId),
                    string.IsNullOrWhiteSpace(h.ArchivoId) ? "Sin archivo" : "Archivo adjunto",
                    FechaVisible.Formatear(h.FechaEnvioSeps),
                    h.VersionManualId)));
                NotificarIndicadores();
                if (anunciar)
                {
                    AvisarExito("Manual de crédito consultado.");
                }
            },
            "No se pudo consultar el manual de crédito.",
            ct,
            LimpiarConsulta);
    }

    [RelayCommand]
    private async Task VersionarManualAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!MostrarFormularioFlotante || ResolucionAprobacionSeleccionada is null
            || !ResolucionesDisponibles.Contains(ResolucionAprobacionSeleccionada))
        {
            AvisarError("Seleccione una resolución aprobatoria vigente.");
            return;
        }

        List<NivelAprobacionDatos> niveles;
        if (NivelesEntrada.Count > 0)
        {
            niveles = [.. NivelesEntrada.Select(static n =>
            {
                var dato = new NivelAprobacionDatos
                {
                    MontoDesdeCentavos = n.MontoDesdeCentavos,
                    RiesgoMax = n.RiesgoMax.ToUpperInvariant(),
                    OrganoId = n.OrganoId,
                    FirmasRequeridas = n.FirmasRequeridas,
                };
                if (n.MontoHastaCentavos.HasValue)
                {
                    dato.MontoHastaCentavos = n.MontoHastaCentavos.Value;
                }

                return dato;
            })];
        }
        else if (!TryParsearNiveles(NivelesTexto, out niveles))
        {
            AvisarError("Verifique resolución, fecha vigente (DD/MM/AAAA), archivo o niveles/requisitos.");
            return;
        }

        List<RequisitoDocumentalManualDatos> requisitos;
        if (RequisitosEntrada.Count > 0)
        {
            requisitos = [.. RequisitosEntrada.Select(static r => new RequisitoDocumentalManualDatos
            {
                ProductoId = r.ProductoId,
                Documento = r.Documento,
                Obligatorio = r.Obligatorio,
                AplicaGarante = r.AplicaGarante,
            })];
        }
        else if (!TryParsearRequisitos(RequisitosTexto, out requisitos))
        {
            AvisarError("Verifique resolución, fecha vigente (DD/MM/AAAA), archivo o niveles/requisitos.");
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ResolucionAprobacionId, out var resolucion)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaUltimaRevision, out var rev)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaEnvioSeps, out var envioSeps)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoId, out var archivoId))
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
                Clasificacion = ClasificacionArchivo switch
                {
                    "Pública" => "PUBLICA",
                    "Confidencial" => "CONFIDENCIAL",
                    _ => "INTERNA",
                },
                Contenido = adjunto.Contenido,
                HuellaSha256Esperada = adjunto.HuellaSha256,
            };
        }

        var versionado = false;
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
                versionado = true;
                QuitarArchivoManual();
                ResumenManual = $"Nueva versión v{r.VersionManual.Version} vigente desde {FechaVisible.Formatear(r.VersionManual.VigenteDesde)}.";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Nueva versión del manual de crédito registrada.");
            },
            ct);
        if (versionado && !ct.IsCancellationRequested)
        {
            await ConsultarManualSilenciosoAsync(ct);
        }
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
        _versionVigente = null;
        ActualizarArchivos(null);
        TablaNiveles.Limpiar();
        TablaRequisitos.Limpiar();
        TablaHistorial.Limpiar();
        ResumenManual = string.Empty;
        NotificarIndicadores();
    }

    private string NombreOrgano(string? id) => string.IsNullOrWhiteSpace(id)
        ? "Sin órgano"
        : _nombresOrganos.TryGetValue(id, out var nombre) ? nombre : "Órgano registrado";

    private string NombreProducto(string? id) => string.IsNullOrWhiteSpace(id)
        ? "Sin producto"
        : _nombresProductos.TryGetValue(id, out var nombre) ? nombre : "Producto registrado";

    private string NombreResolucion(string? id) => string.IsNullOrWhiteSpace(id)
        ? "Sin resolución"
        : ResolucionesDisponibles.FirstOrDefault(r => string.Equals(r.ResolucionId, id, StringComparison.OrdinalIgnoreCase))?.Etiqueta
            ?? "Resolución registrada";

    partial void OnFechaReferenciaChanged(string value) => InvalidarManual();

    private void InvalidarManual()
    {
        CancelarConsultaActiva(ConsultarManualCommand);
        LimpiarConsulta();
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
        NivelMontoDesdeTexto = NivelMontoHastaTexto = ReqDocumentoNombre = string.Empty;
        NivelRiesgoMax = "B1";
        NivelFirmasTexto = "1";
        NivelOrganoSeleccionado = null;
        ReqProductoSeleccionado = null;
        ReqObligatorio = true;
        ReqAplicaGarante = false;
        NivelesEntrada.Clear();
        RequisitosEntrada.Clear();
        ClasificacionArchivo = "Interna";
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
        var nombresOrganosTask = ConsultasRapidasCanal.ListarOrganosAsync(Canal, Plazo(), ct);
        var productosTask = ConsultasRapidasCanal.ListarProductosCreditoActivosAsync(Canal, Plazo(), ct);
        await Task.WhenAll(organosTask, nombresOrganosTask, productosTask);

        var (_, resoluciones, aviso) = await organosTask;
        ResolucionesDisponibles.Clear();
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        _nombresOrganos.Clear();
        var (organos, _) = await nombresOrganosTask;
        foreach (var organo in organos)
        {
            _nombresOrganos[organo.OrganoId] = organo.Etiqueta;
        }

        _nombresProductos.Clear();
        var (productos, _) = await productosTask;
        foreach (var producto in productos)
        {
            _nombresProductos[producto.ProductoId] = producto.Nombre;
        }

        ResolucionAprobacionSeleccionada = !string.IsNullOrWhiteSpace(ResolucionAprobacionId)
            ? ResolucionesDisponibles.FirstOrDefault(x => string.Equals(x.ResolucionId, ResolucionAprobacionId, StringComparison.OrdinalIgnoreCase))
            : ResolucionesDisponibles.FirstOrDefault();

        if (ConsultarManualCommand.CanExecute(null))
        {
            await ConsultarManualSilenciosoAsync(ct);
        }

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }
}
