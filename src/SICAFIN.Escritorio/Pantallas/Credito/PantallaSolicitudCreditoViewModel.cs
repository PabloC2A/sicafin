using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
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
public sealed partial class PantallaSolicitudCreditoViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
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
        "d5.recibir_solicitud_de_credito",
        "d5.completar_expediente_de_credito",
        "d5.analizar_capacidad_de_pago",
    ];

    internal override string RolRequerido => "OFICIAL_CREDITO";

    public IReadOnlyList<OpcionTipoDocumentoD5> TiposDocumento { get; } =
    [
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoSolicitud, "Solicitud"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoContrato, "Contrato"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoPagare, "Pagaré"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoTabla, "Tabla de amortización"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoAvaluo, "Avalúo"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoBuro, "Buró"),
        new(TipoDocumentoCreditoContrato.TipoDocumentoCreditoActa, "Acta"),
    ];

    public IReadOnlyList<OpcionClasificacionD5> ClasificacionesDocumento { get; } =
    [
        new(ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoInterna, "Interna"),
        new(ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoConfidencial, "Confidencial"),
        new(ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoPublica, "Pública"),
    ];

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
    [ObservableProperty] public partial SocioRapidoEncontrado? SocioEncontrado { get; private set; }
    [ObservableProperty] public partial string AvisoBusquedaSocio { get; private set; } = string.Empty;

    [ObservableProperty] public partial IReadOnlyList<OpcionProductoCreditoCatalogo> ProductosDisponibles { get; private set; } = [];
    [ObservableProperty] public partial OpcionProductoCreditoCatalogo? ProductoSeleccionadoCatalogo { get; set; }
    [ObservableProperty] public partial string AvisoCatalogoProductos { get; private set; } = string.Empty;

    [ObservableProperty] public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProductoId { get; set; } = string.Empty;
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
    [ObservableProperty] public partial FilaRequisitoFaltanteTabla? RequisitoSeleccionado { get; set; }
    [ObservableProperty] public partial string RequisitoDocumentalId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionTipoDocumentoD5? TipoDocumento { get; set; }
    [ObservableProperty] public partial OpcionClasificacionD5? ClasificacionDocumento { get; set; }
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConservarHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreArchivoAdjunto { get; private set; } = string.Empty;

    // --- Tab 2: Análisis 5C y desistimiento ---
    [ObservableProperty] public partial string SolicitudAnalisisId { get; set; } = string.Empty;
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
    [ObservableProperty] public partial string BuroConsentimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string BuroArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAnalisis { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MotivoDesistimiento { get; set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.PuedeOperar(sesion.EsOficialCredito, "d5.recibir_solicitud_de_credito"),
            sesion.PuedeOperar(sesion.EsOficialCredito, "d5.completar_expediente_de_credito"),
            sesion.PuedeOperar(sesion.EsOficialCredito, "d5.analizar_capacidad_de_pago"));
    }

    internal void EstablecerAutorizacion(bool puedeRecibir, bool puedeExpediente, bool puedeAnalizar)
    {
        PuedeRecibirSolicitud = puedeRecibir;
        PuedeCompletarExpediente = puedeExpediente;
        PuedeAnalizarCapacidad = puedeAnalizar;
        IndicePestana = puedeRecibir ? 0 : puedeExpediente ? 1 : 2;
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

    [RelayCommand]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            TipoIdentificacionBusqueda,
            IdentificacionBusqueda,
            Plazo(),
            ct);
        SocioEncontrado = socio;
        AvisoBusquedaSocio = aviso ?? string.Empty;
        if (socio is not null)
        {
            if (socio.EsSocio)
            {
                SocioId = socio.SocioId!;
                Canal.Operativo.UltimoSocioId = socio.SocioId!;
            }
            else
            {
                AvisoBusquedaSocio = "La persona encontrada aún no está admitida como socio. Registre primero su admisión.";
            }
        }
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

        var socioTexto = string.IsNullOrWhiteSpace(SocioId) ? Canal.Operativo.UltimoSocioId : SocioId;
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
                ResumenSolicitudRecibida = $"Solicitud {s.SolicitudId} ({s.EstadoSolicitud}) · Expediente {s.EstadoExpediente} · "
                    + $"Requisitos pendientes: {s.DocumentosPorEntregar.Count}{concentracion}";
                PublicarAviso(TipoNotificacion.Exito, $"Solicitud de crédito ingresada: {s.SolicitudId}.");
            },
            ct);
    }

    [RelayCommand]
    private Task ConsultarExpedienteAsync(CancellationToken ct)
    {
        var texto = string.IsNullOrWhiteSpace(SolicitudExpedienteId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudExpedienteId;
        if (!FormatosOperativos.TryParseUuid(texto, out var solId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido de solicitud de crédito para consultar el expediente.");
            return Task.CompletedTask;
        }

        var idTexto = solId.ToString("D");
        SolicitudExpedienteId = idTexto;
        return ConsultarExpedienteInternoAsync(idTexto, null, ct);
    }

    [RelayCommand]
    private Task LimpiarExpedienteAsync(CancellationToken ct)
    {
        CancelarConsultaActiva(ConsultarExpedienteCommand);
        SolicitudExpedienteId = ResumenExpediente = string.Empty;
        RequisitoSeleccionado = null;
        _expedienteConsultado = false;
        _solicitudExpedienteConsultada = string.Empty;
        _adjuntos.Clear();
        _faltantes.Clear();
        PaginadorAdjuntos.RefrescarFuente(_adjuntos);
        PaginadorFaltantes.RefrescarFuente(_faltantes);
        return Task.CompletedTask;
    }

    private Task ConsultarExpedienteInternoAsync(string solicitudId, string? mensajeConfirmacionPrevio, CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeCompletarExpediente,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .ConsultarExpedienteAsync(
                        new ConsultarExpedienteSolicitud { SolicitudId = solicitudId },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _expedienteConsultado = true;
                _solicitudExpedienteConsultada = r.SolicitudId;
                Canal.Operativo.UltimaSolicitudCreditoId = r.SolicitudId;
                ResumenExpediente = $"Expediente {r.ExpedienteCreditoId} ({r.Estado}) · Faltantes: {r.DocumentosFaltantes.Count}"
                    + (string.IsNullOrWhiteSpace(r.FechaCierre) ? string.Empty : $" · Cierre {FechaVisible.Formatear(r.FechaCierre)}");

                _adjuntos.Clear();
                _adjuntos.AddRange(r.DocumentosAdjuntos.Select(static d => new FilaDocumentoAdjuntoTabla(
                    d.DocumentoCreditoId,
                    d.RequisitoDocumentalId,
                    d.TipoDocumento.ToString(),
                    d.NombreArchivo,
                    d.Fecha,
                    $"{d.TamanoBytes} B")));
                PaginadorAdjuntos.RefrescarFuente(_adjuntos);

                RequisitoSeleccionado = null;
                _faltantes.Clear();
                _faltantes.AddRange(r.DocumentosFaltantes.Select(static f => new FilaRequisitoFaltanteTabla(
                    f.RequisitoDocumentalId,
                    f.Documento,
                    f.Obligatorio ? "Sí" : "No",
                    f.AplicaGarante ? "Sí" : "No")));
                PaginadorFaltantes.RefrescarFuente(_faltantes);
            },
            () =>
            {
                _expedienteConsultado = false;
                RequisitoSeleccionado = null;
                ResumenExpediente = string.Empty;
                _adjuntos.Clear();
                _faltantes.Clear();
                PaginadorAdjuntos.RefrescarFuente(_adjuntos);
                PaginadorFaltantes.RefrescarFuente(_faltantes);
            },
            () => _adjuntos.Count > 0 || _faltantes.Count > 0,
            "No se pudo consultar el expediente documental.",
            ct,
            mensajeConfirmacionPrevio);

    [RelayCommand]
    private async Task AdjuntarDocumentoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCompletarExpediente)
        {
            return;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudExpedienteId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudExpedienteId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || !FormatosOperativos.TryParseUuid(RequisitoDocumentalId, out var requisitoId)
            || TipoDocumento is not { } tipo
            || ClasificacionDocumento is not { } clasificacion
            || !FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politicaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique identificador de solicitud, requisito, tipo, clasificación y política de retención.");
            return;
        }

        var conservar = string.Empty;
        if (!string.IsNullOrWhiteSpace(ConservarHasta))
        {
            if (!DateOnly.TryParseExact(ConservarHasta.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
            {
                PublicarAviso(TipoNotificacion.Error, "La fecha de conservación debe usar formato DD/MM/AAAA.");
                return;
            }

            conservar = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (_archivoAdjunto is not { } archivo)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el archivo del documento antes de enviar.");
            return;
        }

        var solicitud = new AdjuntarDocumentoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            RequisitoDocumentalId = requisitoId.ToString("D"),
            TipoDocumento = tipo.Valor,
            Archivo = FormatosOperativos.CrearArchivoDocumentoCredito(archivo, clasificacion.Valor, politicaId.ToString("D"), conservar),
        };

        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraAsync(
            "D5.AdjuntarDocumentoExpediente",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .AdjuntarDocumentoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Documento is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo adjuntar el documento al expediente." },
            r => PublicarAviso(TipoNotificacion.Exito, $"Documento adjuntado · Expediente {r.Documento!.EstadoExpediente}."),
            ct);

        if (_expedienteConsultado && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarExpedienteInternoAsync(_solicitudExpedienteConsultada, Mensaje, ct);
        }
    }

    [RelayCommand]
    private Task AnalizarCapacidadAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAnalizarCapacidad)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudAnalisisId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudAnalisisId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || !FormatosOperativos.TryParseCentavos(IngresosTexto, out var ingresos)
            || !FormatosOperativos.TryParseCentavos(GastosTexto, out var gastos, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(DeudasMensualesTexto, out var deudas, permitirCero: true)
            || !FormatosOperativos.TryParseEntero(PuntajeCaracterTexto, 0, 100, out var pCaracter)
            || !FormatosOperativos.TryParseEntero(PuntajeCapacidadTexto, 0, 100, out var pCapacidad)
            || !FormatosOperativos.TryParseEntero(PuntajeCapitalTexto, 0, 100, out var pCapital)
            || !FormatosOperativos.TryParseEntero(PuntajeColateralTexto, 0, 100, out var pColateral)
            || !FormatosOperativos.TryParseEntero(PuntajeCondicionesTexto, 0, 100, out var pCondiciones))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique identificador de solicitud, ingresos/gastos/deudas en USD y puntajes 5C de 0 a 100.");
            return Task.CompletedTask;
        }

        var solicitud = new AnalizarCapacidadPagoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            IngresosCentavos = ingresos,
            GastosCentavos = gastos,
            DeudasMensualesCentavos = deudas,
            PuntajeCaracter = pCaracter,
            PuntajeCapacidad = pCapacidad,
            PuntajeCapital = pCapital,
            PuntajeColateral = pColateral,
            PuntajeCondiciones = pCondiciones,
        };

        if (IncluirConsultaBuro)
        {
            if (string.IsNullOrWhiteSpace(BuroNombre)
                || !BuroFechaUtc.Trim().EndsWith('Z')
                || !DateTimeOffset.TryParse(BuroFechaUtc.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)
                || !FormatosOperativos.TryParseEntero(BuroPuntajeTexto, 0, 1000, out var puntajeBuro)
                || !FormatosOperativos.TryParseCentavos(BuroDeudaSistemaTexto, out var deudaSistema, permitirCero: true)
                || !FormatosOperativos.TryParseEntero(BuroMaxDiasMoraTexto, 0, 10_000, out var maxMora)
                || !FormatosOperativos.TryParseUuidOpcional(BuroConsentimientoId, out var consentimientoId)
                || !FormatosOperativos.TryParseUuidOpcional(BuroArchivoId, out var archivoBuroId))
            {
                PublicarAviso(TipoNotificacion.Error, "Complete los datos del buró con fecha y hora UTC (DD/MM/AAAA HH:mm:ssZ) y identificadores opcionales válidos.");
                return Task.CompletedTask;
            }

            solicitud.ConsultaBuro = new ConsultaBuroEntradaContrato
            {
                Buro = BuroNombre.Trim(),
                FechaUtc = BuroFechaUtc.Trim(),
                Puntaje = puntajeBuro,
                DeudaSistemaCentavos = deudaSistema,
                MaxDiasMora = maxMora,
                ConsentimientoId = consentimientoId,
                ArchivoId = archivoBuroId,
            };
        }

        return EjecutarEscrituraAsync(
            OperacionesIdempotentes.AnalizarCapacidadPago,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .AnalizarCapacidadPagoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Analisis is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo analizar la capacidad de pago." },
            r =>
            {
                var a = r.Analisis!;
                Canal.Operativo.UltimaSolicitudCreditoId = a.SolicitudId;
                ResumenAnalisis = $"Recomendación {a.Recomendacion} · Capacidad {FormatosOperativos.FormatearDolares(a.CapacidadPagoCentavos)} · "
                    + $"Cuota propuesta {FormatosOperativos.FormatearDolares(a.CuotaPropuestaCentavos)} · "
                    + $"Ratio {FormatosOperativos.FormatearPorcentaje(a.RatioEndeudamientoMillonesimas)} · "
                    + $"Sobreendeudado: {(a.Sobreendeudado ? "Sí" : "No")} · Vinculado: {(a.SocioVinculado ? "Sí" : "No")}";
                PublicarAviso(TipoNotificacion.Exito, $"Análisis completado: {a.Recomendacion} ({a.EstadoSolicitud}).");
            },
            ct);
    }

    [RelayCommand]
    private Task DesistirSolicitudAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAnalizarCapacidad)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudAnalisisId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudAnalisisId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId) || string.IsNullOrWhiteSpace(MotivoDesistimiento))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la solicitud y el motivo del desistimiento.");
            return Task.CompletedTask;
        }

        var solicitud = new DesistirSolicitudCreditoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            Motivo = MotivoDesistimiento.Trim(),
        };

        return EjecutarEscrituraAsync(
            "D5.DesistirSolicitudCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .DesistirSolicitudCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Solicitud is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo desistir la solicitud." },
            r => PublicarAviso(TipoNotificacion.Exito, $"Solicitud desistida ({r.Solicitud!.EstadoSolicitud})."),
            ct);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarExpedienteCommand, PresentarSolicitudCommand, AdjuntarDocumentoCommand, AnalizarCapacidadCommand, DesistirSolicitudCommand);
        _expedienteConsultado = false;
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarExpedienteCommand, BuscarSocioCommand, CargarProductosCatalogoCommand);
        _seleccionarArchivo = null;
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        SocioEncontrado = null;
        AvisoBusquedaSocio = AvisoCatalogoProductos = IdentificacionBusqueda = string.Empty;
        TipoIdentificacionBusqueda = "Cédula";
        ProductosDisponibles = [];
        ProductoSeleccionadoCatalogo = null;
        SocioId = ProductoId = MontoTexto = PlazoMesesTexto = Destino = CapacidadPagoTexto =
            UbicacionFisica = AntiguedadMinimaMesesTexto = MaxCreditosSimultaneosTexto = ResumenSolicitudRecibida = string.Empty;
        CantidadGarantesTexto = "0";

        SolicitudExpedienteId = ResumenExpediente = RequisitoDocumentalId = PoliticaRetencionId =
            ConservarHasta = NombreArchivoAdjunto = string.Empty;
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

    public sealed record OpcionTipoDocumentoD5(TipoDocumentoCreditoContrato Valor, string Etiqueta);
    public sealed record OpcionClasificacionD5(ClasificacionDocumentoCreditoContrato Valor, string Etiqueta);
}
