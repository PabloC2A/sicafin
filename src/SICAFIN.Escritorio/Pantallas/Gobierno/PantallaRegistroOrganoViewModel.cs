using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar un órgano institucional.</summary>
public sealed record FormularioRegistrarOrgano(PantallaRegistroOrganoViewModel Pantalla);

/// <summary>Registra un órgano institucional antes de su primera sesión.</summary>
public sealed partial class PantallaRegistroOrganoViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private const string OperacionRegistrarOrgano = "REGISTRAR_ORGANO";

    /// <inheritdoc />
    public string Titulo => "Registrar órgano";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarSesionYResoluciones];


    public IReadOnlyList<OpcionTipoOrgano> Tipos { get; } =
    [
        new(TipoOrganoContrato.TipoOrganoGobierno, "Gobierno"),
        new(TipoOrganoContrato.TipoOrganoDirectivo, "Directivo"),
        new(TipoOrganoContrato.TipoOrganoControl, "Control"),
        new(TipoOrganoContrato.TipoOrganoComiteCredito, "Comité de crédito"),
        new(TipoOrganoContrato.TipoOrganoElectoral, "Electoral"),
        new(TipoOrganoContrato.TipoOrganoCumplimiento, "Cumplimiento"),
    ];

    public IReadOnlyList<OpcionModalidadOrgano> Modalidades { get; } =
    [
        new(ModalidadAsambleaContrato.ModalidadAsambleaSocios, "De socios"),
        new(ModalidadAsambleaContrato.ModalidadAsambleaRepresentantes, "De representantes"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PermiteUnipersonal), nameof(EsTipoGobierno))]
    public partial OpcionTipoOrgano? Tipo { get; set; }

    [ObservableProperty] public partial OpcionModalidadOrgano? Modalidad { get; set; }
    [ObservableProperty] public partial bool EsUnipersonal { get; set; }

    public bool EsTipoGobierno => Tipo?.Codigo == TipoOrganoContrato.TipoOrganoGobierno;

    public bool PermiteUnipersonal => Tipo is not null && !EsTipoGobierno;

    partial void OnTipoChanged(OpcionTipoOrgano? value)
    {
        if (!PermiteUnipersonal)
        {
            EsUnipersonal = false;
        }
    }

    /// <summary>Indica si el modal de registro de órgano está abierto.</summary>
    public bool MostrarFormulario => MostrarFormularioFlotante && ModeloFormularioFlotante is FormularioRegistrarOrgano;

    [RelayCommand]
    private void AbrirFormulario()
    {
        if (!PuedeEditar || Ocupado)
        {
            return;
        }

        LimpiarFormulario();
        AbrirModalFlotante(new FormularioRegistrarOrgano(this), 580);
    }

    [RelayCommand]
    private void CerrarFormulario()
    {
        if (Ocupado)
        {
            return;
        }

        CerrarFormularioFlotante();
        LimpiarFormulario();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(PuedeEditar))
        {
            RegistrarCommand.NotifyCanExecuteChanged();
        }
        else if (e.PropertyName is nameof(MostrarFormularioFlotante) or nameof(ModeloFormularioFlotante))
        {
            OnPropertyChanged(nameof(MostrarFormulario));
        }
    }

    private bool PuedeRegistrar() => PuedeEditar;

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Tipo is not { } tipo || Modalidad is not { } modalidad)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el tipo de órgano y la modalidad de asamblea.");
            return Task.CompletedTask;
        }

        if (EsTipoGobierno && EsUnipersonal)
        {
            PublicarAviso(TipoNotificacion.Error, "El órgano de gobierno es colegiado y no puede registrarse como unipersonal.");
            return Task.CompletedTask;
        }

        var solicitud = new RegistrarOrganoSolicitud
        {
            Tipo = tipo.Codigo,
            ModalidadAsamblea = modalidad.Codigo,
            EsUnipersonal = EsUnipersonal,
        };

        return RegistrarOrganoYReconsultarAsync(solicitud, ct);
    }

    private async Task RegistrarOrganoYReconsultarAsync(RegistrarOrganoSolicitud solicitud, CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        var confirmado = false;
        await EjecutarEscrituraAsync(
            OperacionRegistrarOrgano,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>().RegistrarOrganoAsync(
                    solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Error ?? (EsConfirmacionDelAlta(respuesta, solicitud)
                ? null : new Error { Mensaje = "El servicio no devolvió un comprobante válido para este órgano." }),
            respuesta =>
            {
                confirmado = true;
                LimpiarFormulario();
                CerrarFormularioFlotanteAlExito();
                var id = respuesta.Organo.OrganoId;
                PublicarAviso(TipoNotificacion.Exito, MensajeRegistroConfirmado(id));
            },
            ct);

        if (confirmado && _organosConsultados && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarOrganosAsync(_filtroOrganosAplicado, ct, Mensaje);
        }
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        ReiniciarConsultasOrganos();
    }

    protected override void LimpiarFormulario()
    {
        Tipo = null;
        Modalidad = null;
        EsUnipersonal = false;
    }

    /// <inheritdoc />
    protected override string MensajeRegistroConfirmado(string registroId)
    {
        CerrarFormularioFlotanteAlExito();
        return $"Órgano registrado. Referencia: {registroId[..Math.Min(8, registroId.Length)]}.";
    }

    private static bool EsConfirmacionDelAlta(RegistrarOrganoRespuesta respuesta, RegistrarOrganoSolicitud solicitud) =>
        respuesta.Exito
        && respuesta.Organo is { } organo
        && Guid.TryParseExact(organo.OrganoId, "D", out var id) && id != Guid.Empty
        && organo.Tipo == solicitud.Tipo
        && organo.ModalidadAsamblea == solicitud.ModalidadAsamblea
        && organo.EsUnipersonal == solicitud.EsUnipersonal;
}

/// <summary>Tipo de órgano y su rótulo de presentación.</summary>
public sealed record OpcionTipoOrgano(TipoOrganoContrato Codigo, string Etiqueta);

/// <summary>Modalidad de asamblea y su rótulo de presentación.</summary>
public sealed record OpcionModalidadOrgano(ModalidadAsambleaContrato Codigo, string Etiqueta);
