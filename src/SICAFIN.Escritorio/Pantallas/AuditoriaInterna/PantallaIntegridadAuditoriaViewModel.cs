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
    public PantallaIntegridadAuditoriaViewModel(CanalServicio canal) : base(canal)
    {
        TablaDocumentos.FilaSeleccionada += fila =>
        {
            if (!string.IsNullOrWhiteSpace(fila.Id))
            {
                ArchivoIdsTexto = fila.Id;
                ResumenArchivoSeleccionado = fila.C2;
            }
        };
    }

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

    [RelayCommand]
    private Task VerificarIntegridadAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidLista(ArchivoIdsTexto, opcional: true, out var archivos))
        {
            AvisarError("Uno o más identificador de archivo no son válidos.");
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

        return LeerAsync(
            token => Cliente.VerificarBitacoraYDocumentosAsync(solicitud, deadline: Plazo(30), cancellationToken: token),
            static r => r.Exito && r.Dictamen is not null,
            static r => r.Error,
            r =>
            {
                var d = r.Dictamen;
                TablaSellos.Cargar(d.Sellos.Select(s => new FilaTexto(
                    s.SelloId,
                    FechaVisible.Formatear(s.Fecha),
                    s.CantidadEventos.ToString(CultureInfo.InvariantCulture),
                    s.Integro ? "Sí" : "No",
                    s.Motivo,
                    s.SelloId)));
                TablaDocumentos.Cargar(d.Documentos.Select(doc => new FilaTexto(
                    doc.ArchivoId,
                    doc.Nombre,
                    doc.ExisteEnDisco ? "Existe" : "Falta",
                    doc.Integro ? "Sí" : "No",
                    doc.Motivo,
                    doc.ArchivoId)));
                TablaInconsistencias.Cargar(d.InconsistenciasCadena.Select(inc => new FilaTexto(
                    inc.EventoId.ToString(CultureInfo.InvariantCulture),
                    inc.Motivo)));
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
        TablaSellos.Limpiar();
        TablaDocumentos.Limpiar();
        TablaInconsistencias.Limpiar();
        ResumenDictamen = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(VerificarIntegridadCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(VerificarIntegridadCommand);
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
        if (value != TablaDocumentos.Seleccionada?.Id)
        {
            ResumenArchivoSeleccionado = string.Empty;
        }
    }

}
