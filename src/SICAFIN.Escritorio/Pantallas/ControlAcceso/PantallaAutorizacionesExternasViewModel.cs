using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar una autorización externa.</summary>
public sealed record FormularioAutorizacionExterna(PantallaAutorizacionesExternasViewModel Pantalla);

/// <summary>Registro y consulta de referencias de autorizaciones institucionales externas (actas, oficios, resoluciones).</summary>
public sealed partial class PantallaAutorizacionesExternasViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaAutorizacionesExternasViewModel(CanalServicio canal) : base(canal)
    {
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        UsuarioActualId is null ? Task.CompletedTask : ListarAutorizacionesAsync(ct);

    [RelayCommand]
    private void AbrirModalRegistro()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioAutorizacionExterna(this));
        }
    }

    public string Titulo => "Autorizaciones externas";
    public string Modulo => "Administración";
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.InstitucionVer,
        CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
        CatalogoPermisos.AdmitirSocio,
        CatalogoPermisos.RecibirSolicitudDeCredito,
    ];

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public TablaTextoViewModel TablaAutorizaciones { get; } = new("REFERENCIA", "FECHA", "EMITIDA POR", "OBSERVACIÓN", "REGISTRADO UTC");

    [ObservableProperty] public partial string FiltroReferencia { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReferenciaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAutorizacionTexto { get; set; } = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string EmitidaPorTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ObservacionTexto { get; set; } = string.Empty;

    [RelayCommand]
    private Task ListarAutorizacionesAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ListarAutorizacionesExternasAsync(
                new ListarAutorizacionesExternasSolicitud
                {
                    FiltroReferencia = FiltroReferencia.Trim(),
                    Limite = 100,
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaAutorizaciones.Cargar(r.Autorizaciones.Select(a => new FilaTexto(
                    a.Referencia,
                    a.FechaAutorizacion,
                    a.EmitidaPor,
                    a.Observacion,
                    a.RegistradoEnUtc,
                    a.AutorizacionId)));
                AvisarExito($"Se listaron {r.Autorizaciones.Count} referencias de autorización externa.");
            },
            "No se pudo consultar las referencias de autorización externa.",
            ct);

    [RelayCommand]
    private Task RegistrarAutorizacionAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ReferenciaTexto))
        {
            AvisarError("Ingrese la referencia de la autorización (por ejemplo: Acta N.º 015-2026, punto 4).");
            return Task.CompletedTask;
        }

        if (!string.IsNullOrWhiteSpace(FechaAutorizacionTexto)
            && !DateOnly.TryParseExact(FechaAutorizacionTexto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de autorización debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "autorizaciones.registrar_externa",
            (cmdId, token) => Cliente.RegistrarAutorizacionExternaAsync(
                new RegistrarAutorizacionExternaSolicitud
                {
                    ComandoId = cmdId,
                    Referencia = ReferenciaTexto.Trim(),
                    FechaAutorizacion = FechaAutorizacionTexto.Trim(),
                    EmitidaPor = EmitidaPorTexto.Trim(),
                    Observacion = ObservacionTexto.Trim(),
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                AvisarExito($"Referencia registrada: {r.Autorizacion?.Referencia ?? ReferenciaTexto}.");
                ReferenciaTexto = string.Empty;
                ObservacionTexto = string.Empty;
                CerrarFormularioFlotanteAlExito();
                _ = ListarAutorizacionesAsync(CancellationToken.None);
            },
            ct);
    }
}
