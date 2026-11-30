using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registro y cierre de la suplencia del oficial de cumplimiento.</summary>
public sealed partial class PantallaSuplenciaViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    // Identificadores estables de los roles institucionales que exige RegistrarSuplencia.
    private const string RepresentanteLegalId = "4c87f77b-deed-55a2-ac01-f70f80e03581";
    private const string OficialCumplimientoId = "3907235b-8e5f-5c1a-9303-cf24aa7c4dbd";

    /// <inheritdoc />
    public string Titulo => "Suplencia de cumplimiento";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos => [];

    /// <summary>El representante legal puede registrar su propia suplencia.</summary>
    [ObservableProperty]
    public partial bool PuedeRegistrar { get; private set; }

    /// <summary>El representante legal o administrador puede solicitar el cierre.</summary>
    [ObservableProperty]
    public partial bool PuedeCerrar { get; private set; }

    internal void EstablecerAutorizacion(bool esRepresentante, bool esAdministrador)
    {
        PuedeRegistrar = esRepresentante;
        PuedeCerrar = esRepresentante || esAdministrador;
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        PuedeRegistrar = false;
        PuedeCerrar = false;
    }

    /// <summary>Inicio solicitado para la suplencia.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? Desde { get; set; }

    /// <summary>Fin obligatorio de la suplencia.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? Hasta { get; set; }

    /// <summary>Motivo del registro.</summary>
    [ObservableProperty]
    public partial string Motivo { get; set; } = string.Empty;

    /// <summary>Resolución opcional de respaldo.</summary>
    [ObservableProperty]
    public partial string ResolucionId { get; set; } = string.Empty;

    /// <summary>Identificador de la suplencia por cerrar.</summary>
    [ObservableProperty]
    public partial string SuplenciaId { get; set; } = string.Empty;

    /// <summary>Fecha efectiva de cierre.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? FechaCierre { get; set; }

    /// <summary>Indica que el cierre corresponde a un retiro anticipado.</summary>
    [ObservableProperty]
    public partial bool Revocar { get; set; }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeRegistrar || UsuarioActualId is not { } usuario)
        {
            Mensaje = "Inicie sesión como representante legal para registrar su suplencia.";
            return Task.CompletedTask;
        }

        if (Desde is not { } desde || Hasta is not { } hasta || hasta.Date < desde.Date || string.IsNullOrWhiteSpace(Motivo))
        {
            Mensaje = "Ingrese el motivo y un período con fecha de fin igual o posterior al inicio.";
            return Task.CompletedTask;
        }

        var resolucion = ResolucionId.Trim();
        if (resolucion.Length > 0)
        {
            if (!Guid.TryParseExact(resolucion, "D", out var id) || id == Guid.Empty)
            {
                Mensaje = "Ingrese el UUID de la resolución o deje el campo vacío.";
                return Task.CompletedTask;
            }

            resolucion = id.ToString("D");
        }

        var solicitud = new RegistrarSuplenciaSolicitud
        {
            UsuarioSuplenteId = usuario.ToString("D"),
            RolTitularId = RepresentanteLegalId,
            RolSuplidoId = OficialCumplimientoId,
            ResolucionOrganoControlId = resolucion,
            Desde = FechaIso(desde),
            Hasta = FechaIso(hasta),
            Motivo = Motivo.Trim(),
        };

        return EjecutarEscrituraAsync(
            "D13.RegistrarSuplencia",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .RegistrarSuplenciaAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo registrar la suplencia." },
            respuesta =>
            {
                LimpiarFormulario();
                SuplenciaId = respuesta.SuplenciaRolId;
                Mensaje = $"Suplencia registrada por {respuesta.DiasHabiles} días hábiles. Identificador: {respuesta.SuplenciaRolId}";
            },
            ct);
    }

    [RelayCommand]
    private Task CerrarAsync(CancellationToken ct)
    {
        if (!PuedeCerrar || UsuarioActualId is null)
        {
            Mensaje = "No tiene autorización para solicitar el cierre de suplencias.";
            return Task.CompletedTask;
        }

        if (!Guid.TryParseExact(SuplenciaId.Trim(), "D", out var suplenciaId) || suplenciaId == Guid.Empty
            || FechaCierre is not { } fecha)
        {
            Mensaje = "Ingrese el UUID de la suplencia y seleccione la fecha de cierre.";
            return Task.CompletedTask;
        }

        var revocar = Revocar;
        var solicitud = new CerrarSuplenciaSolicitud
        {
            SuplenciaRolId = suplenciaId.ToString("D"),
            NuevoEstado = revocar ? EstadoSuplenciaRol.Revocada : EstadoSuplenciaRol.Finalizada,
            FechaCierre = FechaIso(fecha),
        };

        return EjecutarEscrituraAsync(
            "D13.CerrarSuplencia",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CerrarSuplenciaAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo cerrar la suplencia." },
            respuesta =>
            {
                SuplenciaId = string.Empty;
                FechaCierre = null;
                Revocar = false;
                var estado = respuesta.Estado == EstadoSuplenciaRol.Revocada ? "revocada" : "finalizada";
                Mensaje = $"Suplencia {estado}. Fecha de cierre: {respuesta.FechaCierre}";
            },
            ct);
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        Desde = Hasta = FechaCierre = null;
        Motivo = ResolucionId = SuplenciaId = string.Empty;
        Revocar = false;
    }

    private static string FechaIso(DateTimeOffset fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
