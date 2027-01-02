using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Documento adjunto ya registrado en el expediente de crédito.</summary>
public sealed record FilaDocumentoAdjuntoTabla(
    string DocumentoCreditoId,
    string RequisitoId,
    string Tipo,
    string NombreArchivo,
    string Fecha,
    string Tamano);

/// <summary>Requisito documental pendiente de entrega en el expediente.</summary>
public sealed record FilaRequisitoFaltanteTabla(
    string RequisitoDocumentalId,
    string Documento,
    string Obligatorio,
    string AplicaGarante);

/// <summary>Presentación de solicitud, expediente documental, análisis 5C y desistimiento.</summary>
public sealed partial class PantallaSolicitudCreditoViewModel
    : PantallaEscrituraViewModel, IPantalla
{
    private CancellationTokenSource? _busquedaSocio;
    private CancellationTokenSource? _consentimientosSocio;
    private int _revisionSocio;
    private string? _textoSocioConfirmado;

    public PantallaSolicitudCreditoViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocio = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioAsync, BuscarTextoSocioAsync);
        BuscadorSocio.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(BuscadorSocio.Texto))
            {
                return;
            }
            _revisionSocio++;
            _busquedaSocio?.Cancel();
            _consentimientosSocio?.Cancel();
            if (!string.Equals(BuscadorSocio.Texto, _textoSocioConfirmado, StringComparison.Ordinal))
            {
                _textoSocioConfirmado = null;
                SocioEncontrado = null;
                SocioId = string.Empty;
                AvisoBusquedaSocio = string.Empty;
                LimpiarConsentimientosSocio();
            }
        };
    }

    public BuscadorSocioPredictivoViewModel BuscadorSocio { get; }

    private void LimpiarConsentimientosSocio()
    {
        ConsentimientosBuroDisponibles.Clear();
        ConsentimientosBuroDisponibles.Add(new OpcionConsentimientoCatalogo(string.Empty, "Sin consentimiento registrado", string.Empty));
        ConsentimientoBuroSeleccionado = ConsentimientosBuroDisponibles[0];
    }

    private async Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (UsuarioActualId is null || !PuedeEditar || string.IsNullOrWhiteSpace(opcion.SocioId))
        {
            return;
        }

        _revisionSocio++;
        _busquedaSocio?.Cancel();
        _textoSocioConfirmado = opcion.Identificacion;
        BuscadorSocio.Texto = opcion.Identificacion;
        SocioEncontrado = new SocioRapidoEncontrado(opcion.PersonaId, opcion.NombreCompleto, opcion.Identificacion,
            string.Empty, opcion.SocioId, opcion.NumeroSocio, opcion.Estado);
        SocioId = opcion.SocioId;
        Canal.Operativo.UltimoSocioId = opcion.SocioId;
        AvisoBusquedaSocio = string.Empty;
        LimpiarConsentimientosSocio();
        var revision = _revisionSocio;
        _consentimientosSocio?.Cancel();
        using var consulta = new CancellationTokenSource();
        _consentimientosSocio = consulta;
        try
        {
            await CargarConsentimientosBuroAsync(opcion.PersonaId, consulta.Token, revision);
        }
        catch (OperationCanceledException) when (consulta.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_consentimientosSocio, consulta))
            {
                _consentimientosSocio = null;
            }
        }
    }

    private async Task BuscarTextoSocioAsync(string texto)
    {
        if (UsuarioActualId is null || !PuedeEditar || string.IsNullOrWhiteSpace(texto))
        {
            return;
        }
        _busquedaSocio?.Cancel();
        using var consulta = new CancellationTokenSource();
        _busquedaSocio = consulta;
        var revision = ++_revisionSocio;
        try
        {
            var opciones = await BuscadorSocio.SugerirAsync(texto, consulta.Token);
            if (revision != _revisionSocio || consulta.IsCancellationRequested)
            {
                return;
            }
            var exacta = opciones.FirstOrDefault(o => o.Identificacion.Equals(texto, StringComparison.OrdinalIgnoreCase)
                || o.NumeroSocio.Equals(texto, StringComparison.OrdinalIgnoreCase));
            if (exacta is not null)
            {
                await SeleccionarSocioAsync(exacta);
            }
            else
            {
                AvisoBusquedaSocio = opciones.Count > 0 ? "Seleccione un socio de las sugerencias." : "No encontramos socios con esa búsqueda.";
            }
        }
        finally
        {
            if (ReferenceEquals(_busquedaSocio, consulta))
            {
                _busquedaSocio = null;
            }
        }
    }
    private const long LimiteDocumentoBytes = 10 * 1024 * 1024;
    private readonly List<FilaDocumentoAdjuntoTabla> _adjuntos = [];
    private readonly List<FilaRequisitoFaltanteTabla> _faltantes = [];
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarArchivo;
    private ArchivoDigitalCargado? _archivoAdjunto;
    private string _solicitudExpedienteConsultada = string.Empty;
    private bool _expedienteConsultado;

    /// <inheritdoc />
    public string Titulo => "Solicitud y expediente";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.RecibirSolicitudDeCredito,
        CatalogoPermisos.CompletarExpedienteDeCredito,
        CatalogoPermisos.AnalizarCapacidadDePago,
    ];


    public IReadOnlyList<OpcionTipoDocumentoCredito> TiposDocumento { get; } =
    [
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoSolicitud, "Solicitud"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoContrato, "Contrato"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoPagare, "Pagaré"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoTabla, "Tabla de amortización"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoAvaluo, "Avalúo"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoBuro, "Buró"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoActa, "Acta"),
    ];

    public IReadOnlyList<OpcionClasificacionDocumentoCredito> ClasificacionesDocumento { get; } =
    [
        new(ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoInterna, "Interna"),
        new(ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoConfidencial, "Confidencial"),
        new(ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoPublica, "Pública"),
    ];

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;
    public ObservableCollection<OpcionConsentimientoCatalogo> ConsentimientosBuroDisponibles { get; } =
        [new OpcionConsentimientoCatalogo(string.Empty, "Sin consentimiento registrado", string.Empty)];

    public PaginadorLista<FilaDocumentoAdjuntoTabla> PaginadorAdjuntos { get; } = new(8);
    public PaginadorLista<FilaRequisitoFaltanteTabla> PaginadorFaltantes { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeRecibirSolicitud { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCompletarExpediente { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeAnalizarCapacidad { get; private set; } = true;

    // --- Tab 0: Solicitud ---
    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;
    [ObservableProperty] public partial string TipoIdentificacionBusqueda { get; set; } = "Cédula";
    [ObservableProperty] public partial string IdentificacionBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioSeleccionado))]
    public partial SocioRapidoEncontrado? SocioEncontrado { get; private set; }
    [ObservableProperty] public partial string AvisoBusquedaSocio { get; private set; } = string.Empty;

    [ObservableProperty] public partial IReadOnlyList<OpcionProductoCreditoCatalogo> ProductosDisponibles { get; private set; } = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenProductoSeleccionado))]
    public partial OpcionProductoCreditoCatalogo? ProductoSeleccionadoCatalogo { get; set; }
    [ObservableProperty] public partial string AvisoCatalogoProductos { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioSeleccionado))]
    public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenProductoSeleccionado))]
    public partial string ProductoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlazoMesesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string Destino { get; set; } = string.Empty;
    [ObservableProperty] public partial string CapacidadPagoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string UbicacionFisica { get; set; } = string.Empty;
    [ObservableProperty] public partial string CantidadGarantesTexto { get; set; } = "0";
    [ObservableProperty] public partial string AntiguedadMinimaMesesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MaxCreditosSimultaneosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSolicitudRecibida { get; private set; } = string.Empty;

    /// <summary>Resumen referencial de la cuota estimada y límites del producto seleccionado (solo orientación visual).</summary>
    public string CuotaEstimadaReferencialTexto => CalcularCuotaReferencialTexto();

    /// <summary>Detalle de límites y condiciones del producto elegido desde el catálogo.</summary>
    public string CondicionesProductoTexto => ProductoSeleccionadoCatalogo is { } p
        ? $"Tasa nominal {FormatosOperativos.FormatearPorcentaje(p.TasaNominalAnualMillonesimas)} · Rango {FormatosOperativos.FormatearDolares(p.MontoMinimoCentavos)} - {FormatosOperativos.FormatearDolares(p.MontoMaximoCentavos)} · Plazo máx. {p.PlazoMaxMeses} meses · Garantes mín. {p.GarantesRequeridos}"
        : string.Empty;

    // --- Tab 1: Expediente ---
    [ObservableProperty] public partial string SolicitudExpedienteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenExpediente { get; private set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRequisitoSeleccionado))]
    public partial FilaRequisitoFaltanteTabla? RequisitoSeleccionado { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRequisitoSeleccionado))]
    public partial string RequisitoDocumentalId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionTipoDocumentoCredito? TipoDocumento { get; set; }
    [ObservableProperty] public partial OpcionClasificacionDocumentoCredito? ClasificacionDocumento { get; set; }
    [ObservableProperty] public partial OpcionPoliticaRetencion? PoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
    [ObservableProperty] public partial string ConservarHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreArchivoAdjunto { get; private set; } = string.Empty;

    // --- Tab 2: Análisis 5C y desistimiento ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudAnalisis))]
    public partial string SolicitudAnalisisId { get; set; } = string.Empty;
    [ObservableProperty] public partial string IngresosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string GastosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DeudasMensualesTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string PuntajeCaracterTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PuntajeCapacidadTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PuntajeCapitalTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PuntajeColateralTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PuntajeCondicionesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IncluirConsultaBuro { get; set; }
    [ObservableProperty] public partial string BuroNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string BuroFechaUtc { get; set; } = string.Empty;
    [ObservableProperty] public partial string BuroPuntajeTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string BuroDeudaSistemaTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string BuroMaxDiasMoraTexto { get; set; } = "0";
    [ObservableProperty] public partial OpcionConsentimientoCatalogo? ConsentimientoBuroSeleccionado { get; set; }
    [ObservableProperty] public partial string BuroConsentimientoId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoBuro))]
    public partial string BuroArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAnalisis { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MotivoDesistimiento { get; set; } = string.Empty;

    public string ResumenSocioSeleccionado => SocioEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(SocioId)
            ? "Socio vinculado desde la sesión."
            : "Busque un socio por identificación o presione Precargar desde sesión.";

    public string ResumenProductoSeleccionado => ProductoSeleccionadoCatalogo is { } p
        ? p.Etiqueta
        : !string.IsNullOrWhiteSpace(ProductoId)
            ? "Línea de crédito seleccionada."
            : "Seleccione un producto vigente del catálogo superior.";

    public string ResumenRequisitoSeleccionado => RequisitoSeleccionado is { } req
        ? $"{req.Documento} ({req.Obligatorio})"
        : !string.IsNullOrWhiteSpace(RequisitoDocumentalId)
            ? "Requisito documental vinculado."
            : "Seleccione un requisito faltante en la tabla superior.";

    public string ResumenSolicitudAnalisis => !string.IsNullOrWhiteSpace(SolicitudAnalisisId)
        ? "Solicitud de crédito lista para análisis."
        : "Presente una solicitud o precargue desde sesión.";

    public string ResumenArchivoBuro => !string.IsNullOrWhiteSpace(BuroArchivoId)
        ? "Archivo de respaldo vinculado al consentimiento."
        : "Sin archivo de respaldo vinculado.";

    partial void OnPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            PoliticaRetencionId = value.PoliticaId;
        }
    }

    partial void OnConsentimientoBuroSeleccionadoChanged(OpcionConsentimientoCatalogo? value)
    {
        BuroConsentimientoId = value?.ConsentimientoId ?? string.Empty;
        BuroArchivoId = value?.ArchivoId ?? string.Empty;
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        CargarProductosCatalogoAsync(ct);

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.RecibirSolicitudDeCredito),
            sesion.TieneCapacidad(CatalogoPermisos.CompletarExpedienteDeCredito),
            sesion.TieneCapacidad(CatalogoPermisos.AnalizarCapacidadDePago));
    }

    internal void EstablecerAutorizacion(bool puedeRecibir, bool puedeExpediente, bool puedeAnalizar)
    {
        PuedeRecibirSolicitud = puedeRecibir;
        PuedeCompletarExpediente = puedeExpediente;
        PuedeAnalizarCapacidad = puedeAnalizar;
        IndicePestana = puedeRecibir ? 0 : puedeExpediente ? 1 : 2;
    }

    internal void DesconectarSelectorArchivo()
    {
        _seleccionarArchivo = null;
        CancelarCargaArchivoActiva();
    }

    public void AplicarSolicitud(string solicitudId, bool expediente = false)
    {
        if (!FormatosOperativos.TryParseUuid(solicitudId, out var id))
        {
            return;
        }
        _ = LimpiarExpedienteAsync(default);
        SolicitudExpedienteId = SolicitudAnalisisId = id.ToString("D");
        if (expediente && PuedeCompletarExpediente)
        {
            IndicePestana = 1;
        }
    }

    internal void ConectarSelectorArchivo(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar) =>
        _seleccionarArchivo = seleccionar;

    partial void OnProductoSeleccionadoCatalogoChanged(OpcionProductoCreditoCatalogo? value)
    {
        if (value is not null)
        {
            ProductoId = value.ProductoId;
        }

        OnPropertyChanged(nameof(CondicionesProductoTexto));
        OnPropertyChanged(nameof(CuotaEstimadaReferencialTexto));
    }

    partial void OnMontoTextoChanged(string value) => OnPropertyChanged(nameof(CuotaEstimadaReferencialTexto));
    partial void OnPlazoMesesTextoChanged(string value) => OnPropertyChanged(nameof(CuotaEstimadaReferencialTexto));

    private async Task CargarConsentimientosBuroAsync(string personaId, CancellationToken ct, int? revision = null)
    {
        var (consentimientos, _) = await ConsultasRapidasCanal.ListarConsentimientosPersonaAsync(Canal, personaId, Plazo(), ct);
        if (revision is not null && revision != _revisionSocio)
        {
            return;
        }
        ConsentimientosBuroDisponibles.Clear();
        ConsentimientosBuroDisponibles.Add(new OpcionConsentimientoCatalogo(string.Empty, "Sin consentimiento registrado", string.Empty));
        foreach (var item in consentimientos)
        {
            ConsentimientosBuroDisponibles.Add(item);
        }

        var preferido = consentimientos.FirstOrDefault(static c =>
            c.Etiqueta.Contains("BURO", StringComparison.OrdinalIgnoreCase)
            || c.Etiqueta.Contains("CREDITO", StringComparison.OrdinalIgnoreCase));
        ConsentimientoBuroSeleccionado = preferido ?? (ConsentimientosBuroDisponibles.Count > 1 ? ConsentimientosBuroDisponibles[1] : ConsentimientosBuroDisponibles[0]);
    }

    [RelayCommand]
    private async Task CargarProductosCatalogoAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var (productos, aviso) = await ConsultasRapidasCanal.ListarProductosCreditoActivosAsync(Canal, Plazo(), ct);
        ProductosDisponibles = productos;
        AvisoCatalogoProductos = aviso ?? string.Empty;
        if (productos.Count > 0 && string.IsNullOrWhiteSpace(ProductoId))
        {
            ProductoSeleccionadoCatalogo = productos[0];
        }
    }

    private string CalcularCuotaReferencialTexto()
    {
        if (ProductoSeleccionadoCatalogo is not { } producto
            || !FormatosOperativos.TryParseCentavos(MontoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseEntero(PlazoMesesTexto, 1, 360, out var plazo))
        {
            return string.Empty;
        }

        return $"Resumen solicitado ({producto.Metodo}): {FormatosOperativos.FormatearDolares(montoCentavos)} a {plazo} meses, " +
               $"tasa nominal {FormatosOperativos.FormatearPorcentaje(producto.TasaNominalAnualMillonesimas)}. " +
               "La tabla oficial de amortización se calcula en el servidor al conceder el crédito.";
    }

    partial void OnRequisitoSeleccionadoChanged(FilaRequisitoFaltanteTabla? value)
    {
        if (value is not null)
        {
            RequisitoDocumentalId = value.RequisitoDocumentalId;
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimoSocioId))
        {
            SocioId = Canal.Operativo.UltimoSocioId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudCreditoId))
        {
            SolicitudExpedienteId = Canal.Operativo.UltimaSolicitudCreditoId;
            SolicitudAnalisisId = Canal.Operativo.UltimaSolicitudCreditoId;
        }
    }

    internal Task CargarDocumentoExpedienteAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteDocumentoBytes,
            archivo =>
            {
                _archivoAdjunto = archivo;
                NombreArchivoAdjunto = archivo.Nombre;
            },
            "No se pudo leer el documento seleccionado.",
            ct);

    [RelayCommand]
    private Task ElegirDocumentoExpedienteAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarArchivo,
            LimiteDocumentoBytes,
            archivo =>
            {
                _archivoAdjunto = archivo;
                NombreArchivoAdjunto = archivo.Nombre;
            },
            "No se pudo leer el documento seleccionado.",
            ct);

    [RelayCommand]
    private Task PresentarSolicitudAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeRecibirSolicitud)
        {
            return Task.CompletedTask;
        }

        var socioTexto = SocioId;
        if (!FormatosOperativos.TryParseUuid(socioTexto, out var socioId)
            || !FormatosOperativos.TryParseUuid(ProductoId, out var productoId)
            || !FormatosOperativos.TryParseCentavos(MontoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseEntero(PlazoMesesTexto, 1, 360, out var plazoMeses)
            || string.IsNullOrWhiteSpace(Destino)
            || !FormatosOperativos.TryParseCentavos(CapacidadPagoTexto, out var capacidadCentavos, permitirCero: true)
            || !FormatosOperativos.TryParseEntero(CantidadGarantesTexto, 0, 50, out var cantidadGarantes))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique identificador de socio y producto, monto, plazo, destino, capacidad de pago y cantidad de garantes.");
            return Task.CompletedTask;
        }

        var solicitud = new PresentarSolicitudCreditoSolicitud
        {
            SocioId = socioId.ToString("D"),
            ProductoId = productoId.ToString("D"),
            MontoCentavos = montoCentavos,
            PlazoMeses = plazoMeses,
            Destino = Destino.Trim(),
            CapacidadPagoCentavos = capacidadCentavos,
            UbicacionFisicaExpediente = UbicacionFisica.Trim(),
            CantidadGarantes = cantidadGarantes,
        };

        if (!string.IsNullOrWhiteSpace(AntiguedadMinimaMesesTexto))
        {
            if (!FormatosOperativos.TryParseEntero(AntiguedadMinimaMesesTexto, 0, 600, out var antiguedad))
            {
                PublicarAviso(TipoNotificacion.Error, "La antigüedad mínima en meses debe ser un entero no negativo.");
                return Task.CompletedTask;
            }

            solicitud.AntiguedadMinimaMeses = antiguedad;
        }

        if (!string.IsNullOrWhiteSpace(MaxCreditosSimultaneosTexto))
        {
            if (!FormatosOperativos.TryParseEntero(MaxCreditosSimultaneosTexto, 1, 50, out var maxCreditos))
            {
                PublicarAviso(TipoNotificacion.Error, "El máximo de créditos simultáneos debe ser un entero positivo.");
                return Task.CompletedTask;
            }

            solicitud.MaxCreditosSimultaneos = maxCreditos;
        }

        return EjecutarEscrituraAsync(
            "D5.PresentarSolicitudCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .PresentarSolicitudCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Solicitud is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo presentar la solicitud de crédito." },
            r =>
            {
                var s = r.Solicitud!;
                Canal.Operativo.UltimoSocioId = s.SocioId;
                Canal.Operativo.UltimaSolicitudCreditoId = s.SolicitudId;
                SolicitudExpedienteId = s.SolicitudId;
                SolicitudAnalisisId = s.SolicitudId;
                var concentracion = s.AlertaConcentracionNoventaPorCiento && !string.IsNullOrWhiteSpace(s.MensajeAlertaConcentracion)
                    ? $" · {s.MensajeAlertaConcentracion}"
                    : string.Empty;
                ResumenSolicitudRecibida = $"Solicitud {FormatosOperativos.ReferenciaCortaUuid(s.SolicitudId)} ({EstadoListadoCredito.DesdeCodigo(s.EstadoSolicitud).Etiqueta}) · Expediente {EstadoListadoCredito.EtiquetaExpediente(s.EstadoExpediente)} · "
                    + $"Requisitos pendientes: {s.DocumentosPorEntregar.Count}{concentracion}";
                PublicarAviso(TipoNotificacion.Exito, $"Solicitud de crédito ingresada: {FormatosOperativos.ReferenciaCortaUuid(s.SolicitudId)}.");
            },
            ct);
    }

    protected override void AlCambiarUsuario()
    {
        _revisionSocio++;
        _busquedaSocio?.Cancel();
        _consentimientosSocio?.Cancel();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarExpedienteCommand, PresentarSolicitudCommand, AdjuntarDocumentoCommand, AnalizarCapacidadCommand, DesistirSolicitudCommand);
        _expedienteConsultado = false;
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarExpedienteCommand, CargarProductosCatalogoCommand);
        _seleccionarArchivo = null;
        _revisionSocio++;
        _busquedaSocio?.Cancel();
        _consentimientosSocio?.Cancel();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        _revisionSocio++;
        _busquedaSocio?.Cancel();
        _textoSocioConfirmado = null;
        BuscadorSocio.Texto = string.Empty;
        SocioEncontrado = null;
        AvisoBusquedaSocio = AvisoCatalogoProductos = IdentificacionBusqueda = string.Empty;
        TipoIdentificacionBusqueda = "Cédula";
        ProductosDisponibles = [];
        ProductoSeleccionadoCatalogo = null;
        SocioId = ProductoId = MontoTexto = PlazoMesesTexto = Destino = CapacidadPagoTexto =
            UbicacionFisica = AntiguedadMinimaMesesTexto = MaxCreditosSimultaneosTexto = ResumenSolicitudRecibida = string.Empty;
        CantidadGarantesTexto = "0";

        SolicitudExpedienteId = ResumenExpediente = RequisitoDocumentalId =
            ConservarHasta = NombreArchivoAdjunto = string.Empty;
        PoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        PoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        ConsentimientosBuroDisponibles.Clear();
        ConsentimientosBuroDisponibles.Add(new OpcionConsentimientoCatalogo(string.Empty, "Sin consentimiento registrado", string.Empty));
        ConsentimientoBuroSeleccionado = ConsentimientosBuroDisponibles[0];
        TipoDocumento = null;
        ClasificacionDocumento = null;
        _archivoAdjunto = null;
        RequisitoSeleccionado = null;
        _expedienteConsultado = false;
        _solicitudExpedienteConsultada = string.Empty;
        _adjuntos.Clear();
        _faltantes.Clear();
        PaginadorAdjuntos.RefrescarFuente(_adjuntos);
        PaginadorFaltantes.RefrescarFuente(_faltantes);

        SolicitudAnalisisId = IngresosTexto = GastosTexto = PuntajeCaracterTexto = PuntajeCapacidadTexto =
            PuntajeCapitalTexto = PuntajeColateralTexto = PuntajeCondicionesTexto = BuroNombre = BuroFechaUtc =
            BuroPuntajeTexto = BuroConsentimientoId = BuroArchivoId = ResumenAnalisis = MotivoDesistimiento = string.Empty;
        DeudasMensualesTexto = "0.00";
        BuroDeudaSistemaTexto = "0.00";
        BuroMaxDiasMoraTexto = "0";
        IncluirConsultaBuro = false;
    }

    public sealed record OpcionTipoDocumentoCredito(TipoDocumentoCreditoContrato Valor, string Etiqueta);
    public sealed record OpcionClasificacionDocumentoCredito(ClasificacionDocumentoCreditoContrato Valor, string Etiqueta);
}
