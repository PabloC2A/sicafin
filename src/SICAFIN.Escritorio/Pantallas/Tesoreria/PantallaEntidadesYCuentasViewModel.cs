using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FormularioEntidadSfn(PantallaEntidadesYCuentasViewModel Pantalla);

public sealed record FormularioCuentaInstitucional(PantallaEntidadesYCuentasViewModel Pantalla);

/// <summary>Entidad financiera registrada o actualizada durante la sesión.</summary>
public sealed record FilaEntidadSfnTabla(
    string EntidadSfnId,
    string PersonaId,
    string Tipo,
    string CodigoEntidad,
    string Operacion);

/// <summary>Cuenta bancaria institucional registrada durante la sesión.</summary>
public sealed record FilaCuentaInstitucionalTabla(
    string CuentaInstId,
    string EntidadSfnId,
    string Numero,
    string Tipo,
    string CuentaContableId,
    string FirmasAutorizadas);

/// <summary>Registro de entidades del SFN y cuentas bancarias institucionales.</summary>
public sealed partial class PantallaEntidadesYCuentasViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaEntidadSfnTabla> _entidades = [];
    private readonly List<FilaCuentaInstitucionalTabla> _cuentas = [];

    /// <inheritdoc />
    public string Titulo => "Entidades financieras y cuentas institucionales";

    /// <inheritdoc />
    public string Modulo => "Tesorería";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConciliarCuentaBancaria];


    public IReadOnlyList<string> TiposEntidadSfn { get; } = ["BANCO", "COOPERATIVA", "MUTUALISTA"];
    public IReadOnlyList<string> TiposCuentaBancaria { get; } = ["AHORROS"];

    public PaginadorLista<FilaEntidadSfnTabla> PaginadorEntidades { get; } = new(8);
    public PaginadorLista<FilaCuentaInstitucionalTabla> PaginadorCuentas { get; } = new(8);
    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial FilaEntidadSfnTabla? EntidadSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaContableSeleccionada { get; set; }

    // --- Tab 0: Entidad SFN ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaEntidad))]
    public partial string PersonaEntidadId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionPersonaEntidad { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombrePersonaEntidad { get; private set; } = string.Empty;
    [ObservableProperty] public partial string TipoEntidad { get; set; } = "BANCO";
    [ObservableProperty] public partial string CodigoEntidad { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEntidadExistente))]
    public partial string EntidadExistenteId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenEntidad { get; private set; } = string.Empty;

    // --- Tab 1: Cuenta institucional ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEntidadCuenta))]
    public partial string EntidadCuentaId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaNuevaEntidad))]
    public partial string PersonaNuevaEntidadId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionPersonaNuevaEntidad { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombrePersonaNuevaEntidad { get; private set; } = string.Empty;
    [ObservableProperty] public partial string TipoNuevaEntidad { get; set; } = "BANCO";
    [ObservableProperty] public partial string CodigoNuevaEntidad { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroCuenta { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoCuenta { get; set; } = "AHORROS";
    [ObservableProperty] public partial string FirmasAutorizadas { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaContableId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuenta { get; private set; } = string.Empty;

    public string ResumenPersonaEntidad => FormatearResumenPersona(
        PersonaEntidadId,
        NombrePersonaEntidad,
        "Sin persona jurídica vinculada. Busca por RUC o cédula.");

    public string ResumenEntidadExistente => string.IsNullOrWhiteSpace(EntidadExistenteId)
        ? "Modo registro nuevo. Selecciona una entidad de la tabla o usa Precargar desde sesión para actualizar."
        : $"Actualizando entidad SFN ({EntidadExistenteId.Trim()}).";

    public string ResumenEntidadCuenta => string.IsNullOrWhiteSpace(EntidadCuentaId)
        ? "Sin entidad SFN vinculada. Selecciona una entidad registrada, usa Precargar desde sesión o registra una nueva abajo."
        : $"Entidad SFN vinculada ({EntidadCuentaId.Trim()}).";

    public string ResumenPersonaNuevaEntidad => FormatearResumenPersona(
        PersonaNuevaEntidadId,
        NombrePersonaNuevaEntidad,
        "Opcional: busca la persona jurídica por RUC o cédula solo si deseas crear la entidad en línea.");

    private static string FormatearResumenPersona(string personaId, string nombre, string mensajeVacio)
    {
        if (string.IsNullOrWhiteSpace(personaId))
        {
            return mensajeVacio;
        }

        return string.IsNullOrWhiteSpace(nombre)
            ? $"Persona vinculada ({personaId.Trim()})."
            : $"{nombre} ({personaId.Trim()}).";
    }

    partial void OnEntidadSeleccionadaChanged(FilaEntidadSfnTabla? value)
    {
        if (value is not null)
        {
            EntidadExistenteId = value.EntidadSfnId;
            EntidadCuentaId = value.EntidadSfnId;
        }
    }

    partial void OnCuentaContableSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaContableId)))
        {
            CuentaContableId = value.CuentaContableId;
        }
    }

    partial void OnNombrePersonaEntidadChanged(string value) => OnPropertyChanged(nameof(ResumenPersonaEntidad));
    partial void OnNombrePersonaNuevaEntidadChanged(string value) => OnPropertyChanged(nameof(ResumenPersonaNuevaEntidad));

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var (cuentas, aviso) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        CuentasContablesDisponibles.Clear();
        foreach (var cuenta in cuentas)
        {
            CuentasContablesDisponibles.Add(cuenta);
        }

        if (!string.IsNullOrWhiteSpace(CuentaContableId))
        {
            CuentaContableSeleccionada = CuentasContablesDisponibles.FirstOrDefault(
                x => string.Equals(x.CuentaContableId, CuentaContableId, StringComparison.OrdinalIgnoreCase));
        }
        else if (CuentasContablesDisponibles.Count > 0)
        {
            CuentaContableSeleccionada = CuentasContablesDisponibles[0];
        }

        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    [RelayCommand]
    private Task BuscarPersonaEntidadAsync(CancellationToken ct) =>
        BuscarPersonaPorDocumentoAsync(
            IdentificacionPersonaEntidad,
            (id, nombre) =>
            {
                PersonaEntidadId = id;
                NombrePersonaEntidad = nombre;
            },
            ct);

    [RelayCommand]
    private Task BuscarPersonaNuevaEntidadAsync(CancellationToken ct) =>
        BuscarPersonaPorDocumentoAsync(
            IdentificacionPersonaNuevaEntidad,
            (id, nombre) =>
            {
                PersonaNuevaEntidadId = id;
                NombrePersonaNuevaEntidad = nombre;
            },
            ct);

    private async Task BuscarPersonaPorDocumentoAsync(
        string identificacion,
        Action<string, string> asignarResultado,
        CancellationToken ct)
    {
        var documento = identificacion.Trim();
        if (documento.Length < 5)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un número de RUC o cédula válido para buscar la persona.");
            return;
        }

        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            tipoDocumento,
            documento,
            Plazo(),
            ct);
        if (socio is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró ninguna persona registrada con esa identificación.");
            return;
        }

        asignarResultado(socio.PersonaId, socio.NombreCompleto);
        PublicarAviso(TipoNotificacion.Exito, $"Persona seleccionada: {socio.NombreCompleto}.");
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimaEntidadSfnId is { Length: > 0 } entidadId)
        {
            EntidadExistenteId = entidadId;
            EntidadCuentaId = entidadId;
        }
    }

    [RelayCommand]
    private void AbrirFormularioEntidadSfn()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirModalFlotante(new FormularioEntidadSfn(this), 680);
        }
    }

    [RelayCommand]
    private void AbrirFormularioCuentaInstitucional()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirModalFlotante(new FormularioCuentaInstitucional(this), 720);
        }
    }

    [RelayCommand]
    private async Task RegistrarOActualizarEntidadSfnAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(PersonaEntidadId, out var personaId)
            || !FormatosOperativos.TryParseUuidOpcional(EntidadExistenteId, out var entidadId)
            || string.IsNullOrWhiteSpace(CodigoEntidad))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador de persona de la entidad, código y identificador existente opcional válido.");
            return;
        }

        var solicitud = new RegistrarOActualizarEntidadSfnSolicitud
        {
            PersonaId = personaId.ToString("D"),
            Tipo = string.IsNullOrWhiteSpace(TipoEntidad) ? "BANCO" : TipoEntidad,
            CodigoEntidad = CodigoEntidad.Trim(),
            EntidadSfnId = entidadId,
        };

        await EjecutarEscrituraAsync(
            "D9.RegistrarOActualizarEntidadSfn",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .RegistrarOActualizarEntidadSfnAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Entidad is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo guardar la entidad del SFN." },
            r =>
            {
                var e = r.Entidad!;
                Canal.Operativo.UltimaEntidadSfnId = e.EntidadSfnId;
                EntidadExistenteId = e.EntidadSfnId;
                EntidadCuentaId = e.EntidadSfnId;
                _entidades.RemoveAll(x => string.Equals(x.EntidadSfnId, e.EntidadSfnId, StringComparison.OrdinalIgnoreCase));
                _entidades.Insert(0, new FilaEntidadSfnTabla(
                    e.EntidadSfnId,
                    e.PersonaId,
                    e.Tipo,
                    e.CodigoEntidad,
                    e.FueActualizada ? "Actualizada" : "Registrada"));
                PaginadorEntidades.RefrescarFuente(_entidades);
                ResumenEntidad = $"Entidad {e.CodigoEntidad} ({e.Tipo}) · ID {e.EntidadSfnId} · {(e.FueActualizada ? "Actualizada" : "Registrada")}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Entidad SFN {(e.FueActualizada ? "actualizada" : "registrada")} ({e.CodigoEntidad}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarCuentaInstitucionalAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var entTexto = string.IsNullOrWhiteSpace(EntidadCuentaId) ? Canal.Operativo.UltimaEntidadSfnId : EntidadCuentaId;
        if (!FormatosOperativos.TryParseUuidOpcional(entTexto, out var entidadId)
            || !FormatosOperativos.TryParseUuidOpcional(PersonaNuevaEntidadId, out var personaEntidadId)
            || !FormatosOperativos.TryParseUuid(CuentaContableId, out var cuentaContableId)
            || string.IsNullOrWhiteSpace(NumeroCuenta)
            || string.IsNullOrWhiteSpace(FirmasAutorizadas))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete número de cuenta, firmas autorizadas, identificador de cuenta contable y entidad SFN.");
            return;
        }

        if (entidadId.Length == 0 && (personaEntidadId.Length == 0 || string.IsNullOrWhiteSpace(CodigoNuevaEntidad)))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el identificador de la entidad SFN o los datos completos para registrarla en línea.");
            return;
        }

        var solicitud = new RegistrarCuentaInstitucionalSolicitud
        {
            EntidadSfnId = entidadId,
            PersonaEntidadId = personaEntidadId,
            TipoEntidad = string.IsNullOrWhiteSpace(TipoNuevaEntidad) ? "BANCO" : TipoNuevaEntidad,
            CodigoEntidad = CodigoNuevaEntidad.Trim(),
            Numero = NumeroCuenta.Trim(),
            TipoCuenta = string.IsNullOrWhiteSpace(TipoCuenta) ? "AHORROS" : TipoCuenta,
            FirmasAutorizadas = FirmasAutorizadas.Trim(),
            CuentaContableId = cuentaContableId.ToString("D"),
        };

        await EjecutarEscrituraAsync(
            "D9.RegistrarCuentaInstitucional",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .RegistrarCuentaInstitucionalAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Cuenta is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar la cuenta institucional." },
            r =>
            {
                var c = r.Cuenta!;
                Canal.Operativo.UltimaEntidadSfnId = c.EntidadSfnId;
                Canal.Operativo.UltimaCuentaInstitucionalId = c.CuentaInstId;
                _cuentas.Insert(0, new FilaCuentaInstitucionalTabla(
                    c.CuentaInstId,
                    c.EntidadSfnId,
                    c.Numero,
                    c.Tipo,
                    c.CuentaContableId,
                    c.FirmasAutorizadas));
                PaginadorCuentas.RefrescarFuente(_cuentas);
                ResumenCuenta = $"Cuenta {c.Numero} ({c.Tipo}) · ID {c.CuentaInstId} · Entidad {c.EntidadSfnId}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Cuenta institucional registrada ({c.Numero}).");
            },
            ct);
    }

    protected override void LimpiarFormulario()
    {
        PersonaEntidadId = IdentificacionPersonaEntidad = NombrePersonaEntidad = CodigoEntidad =
            EntidadExistenteId = ResumenEntidad = EntidadCuentaId = PersonaNuevaEntidadId =
            IdentificacionPersonaNuevaEntidad = NombrePersonaNuevaEntidad = CodigoNuevaEntidad =
            NumeroCuenta = FirmasAutorizadas = CuentaContableId = ResumenCuenta = string.Empty;
        TipoEntidad = "BANCO";
        TipoNuevaEntidad = "BANCO";
        TipoCuenta = "AHORROS";
        EntidadSeleccionada = null;
        CuentaContableSeleccionada = null;
        _entidades.Clear();
        _cuentas.Clear();
        PaginadorEntidades.RefrescarFuente(_entidades);
        PaginadorCuentas.RefrescarFuente(_cuentas);
    }
}
