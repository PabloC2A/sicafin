using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Verificación criptográfica de bitácora, sellos y documentos digitales.</summary>
public sealed partial class PantallaIntegridadAuditoriaViewModel : PantallaOperativaViewModel, IPantalla
{
    private readonly Dictionary<string, string> _evidencia = new(StringComparer.Ordinal);
    private bool _seleccionandoDocumento;

    public PantallaIntegridadAuditoriaViewModel(CanalServicio canal) : base(canal)
    {
        TablaDocumentos.FilaSeleccionada += SeleccionarDocumento;
        TablaSellos.FilaSeleccionada += SeleccionarEvidencia;
        TablaInconsistencias.FilaSeleccionada += SeleccionarEvidencia;
    }

    private void SeleccionarDocumento(FilaTexto fila)
    {
        if (!string.IsNullOrWhiteSpace(fila.Id))
        {
            _seleccionandoDocumento = true;
            try { ArchivoIdsTexto = fila.Id; }
            finally { _seleccionandoDocumento = false; }
            ResumenArchivoSeleccionado = fila.C2;
            SeleccionarEvidencia(fila);
        }
    }

    private void SeleccionarEvidencia(FilaTexto fila) =>
        DetalleEvidencia = fila.Id is not null && _evidencia.TryGetValue(fila.Id, out var detalle) ? detalle : string.Empty;

    private static string Referencia(string id) => string.IsNullOrWhiteSpace(id)
        ? "Sin referencia" : $"Ref. {id[..Math.Min(8, id.Length)]}";

    /// <inheritdoc />
    public string Titulo => "Verificación de bitácora y documentos";

    /// <inheritdoc />
    public string Modulo => "Auditoría interna";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.VerificarBitacoraYDocumentos];


    private ServicioAuditoriaInterna.ServicioAuditoriaInternaClient Cliente =>
        Canal.Cliente<ServicioAuditoriaInterna.ServicioAuditoriaInternaClient>();

    public TablaTextoViewModel TablaSellos { get; } = new("SELLO", "FECHA", "EVENTOS", "ÍNTEGRO", "MOTIVO");
    public TablaTextoViewModel TablaDocumentos { get; } = new("ARCHIVO", "NOMBRE", "DISCO", "ÍNTEGRO", "MOTIVO");
    public TablaTextoViewModel TablaInconsistencias { get; } = new("EVENTO", "MOTIVO", string.Empty, string.Empty, string.Empty);

    [ObservableProperty] public partial string EventoDesdeTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string EventoHastaTexto { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenArchivosEspecificos))]
    [ObservableProperty] public partial string ArchivoIdsTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TamanoMuestraTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial bool VerificarSellos { get; set; } = true;
    [ObservableProperty] public partial string ResumenDictamen { get; private set; } = string.Empty;
    [ObservableProperty] public partial string DetalleEvidencia { get; private set; } = string.Empty;
    public int TotalSellos => TablaSellos.Paginador.TotalRegistros;
    public int TotalDocumentos => TablaDocumentos.Paginador.TotalRegistros;
    public int TotalInconsistencias => TablaInconsistencias.Paginador.TotalRegistros;

    [RelayCommand]
    private Task VerificarIntegridadAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidLista(ArchivoIdsTexto, opcional: true, out var archivos))
        {
            AvisarError("Uno o más identificadores de archivo no son válidos.");
            return Task.CompletedTask;
        }

        var solicitud = new VerificarBitacoraYDocumentosSolicitud
        {
            VerificarSellos = VerificarSellos,
        };
        solicitud.ArchivoIds.AddRange(archivos);

        if (!string.IsNullOrWhiteSpace(EventoDesdeTexto))
        {
            if (!FormatosOperativos.TryParseEnteroLargo(EventoDesdeTexto, 1, long.MaxValue, out var desde))
            {
                AvisarError("El evento inicial debe ser un entero positivo.");
                return Task.CompletedTask;
            }

            solicitud.EventoDesde = desde;
        }

        if (!string.IsNullOrWhiteSpace(EventoHastaTexto))
        {
            if (!FormatosOperativos.TryParseEnteroLargo(EventoHastaTexto, 1, long.MaxValue, out var hasta))
            {
                AvisarError("El evento final debe ser un entero positivo.");
                return Task.CompletedTask;
            }

            solicitud.EventoHasta = hasta;
        }

        if (!string.IsNullOrWhiteSpace(TamanoMuestraTexto))
        {
            if (!FormatosOperativos.TryParseEnteroLargo(TamanoMuestraTexto, 1, 10_000, out var muestra))
            {
                AvisarError("El tamaño de muestra documental debe estar entre 1 y 10 000.");
                return Task.CompletedTask;
            }

            solicitud.TamanoMuestraDocumentos = muestra;
        }

        if (solicitud.HasEventoDesde && solicitud.HasEventoHasta && solicitud.EventoDesde > solicitud.EventoHasta)
        {
            AvisarError("El evento inicial no puede ser posterior al final.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token =>
            {
                LimpiarResultados();
                return Cliente.VerificarBitacoraYDocumentosAsync(solicitud, deadline: Plazo(30), cancellationToken: token);
            },
            static r => r.Exito && r.Dictamen is not null,
            static r => r.Error,
            r =>
            {
                var d = r.Dictamen;
                _evidencia.Clear();
                foreach (var sello in d.Sellos)
                {
                    _evidencia[sello.SelloId] = $"Sello {Referencia(sello.SelloId)} · Eventos {sello.EventoDesde}–{sello.EventoHasta}\n"
                        + $"Raíz esperada: {sello.HashRaizEsperado}\nRaíz calculada: {sello.HashRaizCalculado}\n{sello.Motivo}";
                }
                foreach (var doc in d.Documentos)
                {
                    _evidencia[doc.ArchivoId] = $"{doc.Nombre} · {Referencia(doc.ArchivoId)}\n"
                        + $"Huella esperada: {doc.HuellaEsperada}\nHuella calculada: {doc.HuellaCalculada}\n"
                        + $"Tamaño esperado: {doc.TamanoEsperadoBytes} bytes · Calculado: {(doc.HasTamanoCalculadoBytes ? doc.TamanoCalculadoBytes.ToString(CultureInfo.InvariantCulture) : "No disponible")}\n{doc.Motivo}";
                }
                foreach (var inc in d.InconsistenciasCadena)
                {
                    _evidencia[inc.EventoId.ToString(CultureInfo.InvariantCulture)] = $"Evento {inc.EventoId}: {inc.Motivo}";
                }
                TablaSellos.Cargar(d.Sellos.Select(s => new FilaTexto(
                    Referencia(s.SelloId),
                    FechaVisible.Formatear(s.Fecha),
                    s.CantidadEventos.ToString(CultureInfo.InvariantCulture),
                    s.Integro ? "Sí" : "No",
                    s.Motivo,
                    s.SelloId)));
                TablaDocumentos.Cargar(d.Documentos.Select(doc => new FilaTexto(
                    Referencia(doc.ArchivoId),
                    doc.Nombre,
                    doc.ExisteEnDisco ? "Existe" : "Falta",
                    doc.Integro ? "Sí" : "No",
                    doc.Motivo,
                    doc.ArchivoId)));
                TablaInconsistencias.Cargar(d.InconsistenciasCadena.Select(inc => new FilaTexto(
                    inc.EventoId.ToString(CultureInfo.InvariantCulture),
                    inc.Motivo, Id: inc.EventoId.ToString(CultureInfo.InvariantCulture))));
                NotificarTotales();
                ResumenDictamen =
                    $"Dictamen: {(d.EsIntegro ? "ÍNTEGRO" : "CON NOVEDADES")} · Cadena: {(d.CadenaBitacoraIntegra ? "Íntegra" : "Rota")} · " +
                    $"Sellos: {(d.SellosIntegros ? "Íntegros" : "Con diferencias")} ({d.CantidadSellosVerificados}) · " +
                    $"Documentos: {(d.DocumentosIntegros ? "Íntegros" : "Con diferencias")} ({d.CantidadDocumentosVerificados}) · " +
                    $"Eventos verificados: {d.CantidadEventosVerificados}.";
                AvisarExito("Verificación criptográfica completada.");
            },
            "No se pudo verificar la integridad de bitácora y documentos.",
            ct,
            LimpiarResultados);
    }

    private void LimpiarResultados()
    {
        _evidencia.Clear();
        DetalleEvidencia = string.Empty;
        TablaSellos.Limpiar();
        TablaDocumentos.Limpiar();
        TablaInconsistencias.Limpiar();
        ResumenDictamen = string.Empty;
        NotificarTotales();
    }

    private void NotificarTotales()
    {
        OnPropertyChanged(nameof(TotalSellos));
        OnPropertyChanged(nameof(TotalDocumentos));
        OnPropertyChanged(nameof(TotalInconsistencias));
    }

    private void InvalidarParametros()
    {
        CancelarConsultaActiva(VerificarIntegridadCommand);
        LimpiarResultados();
    }

    partial void OnEventoDesdeTextoChanged(string value) => InvalidarParametros();
    partial void OnEventoHastaTextoChanged(string value) => InvalidarParametros();
    partial void OnTamanoMuestraTextoChanged(string value) => InvalidarParametros();
    partial void OnVerificarSellosChanged(bool value) => InvalidarParametros();

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(VerificarIntegridadCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(VerificarIntegridadCommand);
        TablaDocumentos.FilaSeleccionada -= SeleccionarDocumento;
        TablaSellos.FilaSeleccionada -= SeleccionarEvidencia;
        TablaInconsistencias.FilaSeleccionada -= SeleccionarEvidencia;
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        EventoDesdeTexto = EventoHastaTexto = ArchivoIdsTexto = TamanoMuestraTexto = string.Empty;
        VerificarSellos = true;
        LimpiarResultados();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivosEspecificos))]
    public partial string ResumenArchivoSeleccionado { get; private set; } = string.Empty;

    [RelayCommand]
    private void UsarMuestraCompleta()
    {
        TablaDocumentos.Seleccionada = null;
        ArchivoIdsTexto = ResumenArchivoSeleccionado = string.Empty;
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenArchivosEspecificos => string.IsNullOrWhiteSpace(ArchivoIdsTexto)
        ? "Verifique una muestra y seleccione un archivo para volver a verificarlo."
        : string.IsNullOrWhiteSpace(ResumenArchivoSeleccionado) ? "Archivo seleccionado." : ResumenArchivoSeleccionado;


    partial void OnArchivoIdsTextoChanged(string value)
    {
        if (!_seleccionandoDocumento)
        {
            InvalidarParametros();
        }
        if (value != TablaDocumentos.Seleccionada?.Id)
        {
            ResumenArchivoSeleccionado = string.Empty;
        }
    }

}
