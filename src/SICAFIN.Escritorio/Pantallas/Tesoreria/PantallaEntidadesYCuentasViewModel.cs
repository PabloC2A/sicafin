using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Controles;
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
    string Operacion) : IOpcionEtiqueta
{
    public string TipoVisible => Tipo switch
    {
        "BANCO" => "Banco",
        "COOPERATIVA" => "Cooperativa",
        "MUTUALISTA" => "Mutualista",
        _ => "Otro tipo"
    };
    public string Etiqueta => $"{CodigoEntidad} · {TipoVisible}";
}

/// <summary>Cuenta bancaria institucional registrada durante la sesión.</summary>
public sealed record FilaCuentaInstitucionalTabla(
    string CuentaInstId,
    string EntidadSfnId,
    string Numero,
    string Tipo,
    string CuentaContableId,
    string FirmasAutorizadas)
{
    public string TipoVisible => Tipo == "AHORROS" ? "Ahorros" : "Otro tipo";
}

/// <summary>Registro de entidades del SFN y cuentas bancarias institucionales.</summary>
public sealed partial class PantallaEntidadesYCuentasViewModel
    : PantallaEscrituraViewModel, IPantalla
{
    private readonly List<FilaEntidadSfnTabla> _entidades = [];
    private readonly List<FilaCuentaInstitucionalTabla> _cuentas = [];
    private int _versionBusquedaEntidad;
    private int _versionBusquedaCuenta;
    private bool _desconectada;
    private string? _textoPersonaEntidadConfirmado;
    private string? _textoPersonaNuevaEntidadConfirmado;

    /// <summary>Inicializa la pantalla con sus buscadores predictivos de personas.</summary>
    public PantallaEntidadesYCuentasViewModel(CanalServicio canal) : base(canal)
    {
        ListadoEntidades = new(canal, ListadoTesoreria.Entidades, NotificarErrorSesion);
        ListadoCuentas = new(canal, ListadoTesoreria.Cuentas, NotificarErrorSesion);
        BuscadorPersonaEntidad = new BuscadorSocioPredictivoViewModel(canal, SeleccionarPersonaEntidadAsync, BuscarTextoPersonaEntidadAsync);
        BuscadorPersonaEntidad.PropertyChanged += AlCambiarTextoPersonaEntidad;
        BuscadorPersonaNuevaEntidad = new BuscadorSocioPredictivoViewModel(canal, SeleccionarPersonaNuevaEntidadAsync, BuscarTextoPersonaNuevaEntidadAsync);
        BuscadorPersonaNuevaEntidad.PropertyChanged += AlCambiarTextoPersonaNuevaEntidad;
    }

    public ListadoTesoreriaViewModel ListadoEntidades { get; }
    public ListadoTesoreriaViewModel ListadoCuentas { get; }

    [ObservableProperty] public partial FilaTesoreriaLista? EntidadFiltro { get; set; }
    [ObservableProperty] public partial FilaTesoreriaLista? EntidadVinculada { get; set; }

    partial void OnEntidadFiltroChanged(FilaTesoreriaLista? value) => ListadoCuentas.FiltrarPorEntidad(value?.Id);
    partial void OnEntidadVinculadaChanged(FilaTesoreriaLista? value)
    {
        EntidadCuentaId = value?.Id ?? string.Empty;
        OnPropertyChanged(nameof(ResumenEntidadSeleccionada));
    }

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        bool permitido = sesion.TieneCapacidad(CatalogoPermisos.ConciliarCuentaBancaria);
        ListadoEntidades.Autorizar(permitido);
        ListadoCuentas.Autorizar(permitido);
    }

    [RelayCommand]
    private Task RecargarListadosAsync(CancellationToken cancellationToken) => IndicePestana == 0
        ? ListadoEntidades.CargarAsync(cancellationToken: cancellationToken)
        : ListadoCuentas.CargarAsync(cancellationToken: cancellationToken);

    [RelayCommand]
    private void EditarEntidadListada(FilaTesoreriaLista? fila)
    {
        if (fila is not null && PuedeEditar && !Ocupado)
        {
            ActualizarEntidad(new FilaEntidadSfnTabla(fila.Id, fila.Datos.PersonaId, fila.Datos.Tipo, fila.Referencia, "Registrada"));
            NombrePersonaEntidad = fila.Nombre;
            _textoPersonaEntidadConfirmado = fila.Nombre;
            BuscadorPersonaEntidad.Texto = fila.Nombre;
        }
    }

    /// <summary>Buscador predictivo de la persona jurídica de la entidad SFN.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorPersonaEntidad { get; }

    /// <summary>Buscador predictivo de la persona jurídica de una nueva entidad.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorPersonaNuevaEntidad { get; }

    /// <inheritdoc />
    public string Titulo => "Entidades financieras y cuentas institucionales";

    /// <inheritdoc />
    public string Modulo => "Tesorería";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConciliarCuentaBancaria];


    public IReadOnlyList<string> TiposEntidadSfn { get; } = ["BANCO", "COOPERATIVA", "MUTUALISTA"];
    public IReadOnlyList<string> TiposCuentaBancaria { get; } = ["AHORROS"];
    public IReadOnlyList<string> TiposEntidadVisibles { get; } = ["Banco", "Cooperativa", "Mutualista"];
    public IReadOnlyList<string> TiposCuentaVisibles { get; } = ["Ahorros"];
    public string TipoEntidadVisible
    {
        get => TipoEntidad switch { "COOPERATIVA" => "Cooperativa", "MUTUALISTA" => "Mutualista", _ => "Banco" };
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                TipoEntidad = value.ToUpperInvariant();
            }
        }
    }
    public string TipoNuevaEntidadVisible
    {
        get => TipoNuevaEntidad switch { "COOPERATIVA" => "Cooperativa", "MUTUALISTA" => "Mutualista", _ => "Banco" };
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                TipoNuevaEntidad = value.ToUpperInvariant();
            }
        }
    }
    public string TipoCuentaVisible
    {
        get => "Ahorros";
        set => TipoCuenta = "AHORROS";
    }

    partial void OnTipoEntidadChanged(string value) => OnPropertyChanged(nameof(TipoEntidadVisible));
    partial void OnTipoNuevaEntidadChanged(string value) => OnPropertyChanged(nameof(TipoNuevaEntidadVisible));

    public PaginadorLista<FilaEntidadSfnTabla> PaginadorEntidades { get; } = new(8);
    public PaginadorLista<FilaCuentaInstitucionalTabla> PaginadorCuentas { get; } = new(8);
    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial string FiltroEntidades { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroCuentas { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaEntidadSfnTabla? EntidadSeleccionada { get; set; }

    partial void OnFiltroEntidadesChanged(string value) => ActualizarFuenteEntidades();
    partial void OnFiltroCuentasChanged(string value) => ActualizarFuenteCuentas();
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

    public bool HayEntidades => _entidades.Count > 0;
    public bool HayCuentas => _cuentas.Count > 0;
    public IReadOnlyList<FilaEntidadSfnTabla> EntidadesSesion => _entidades.ToArray();
    public string ResumenEntidadSeleccionada => EntidadVinculada?.Etiqueta ?? _entidades.FirstOrDefault(x => x.EntidadSfnId == EntidadCuentaId)?.CodigoEntidad ?? "Sin entidad seleccionada";

    public string ResumenPersonaEntidad => FormatearResumenPersona(
        PersonaEntidadId,
        NombrePersonaEntidad,
        string.Empty);

    public string ResumenEntidadExistente => string.IsNullOrWhiteSpace(EntidadExistenteId)
        ? "Modo registro nuevo. Selecciona una entidad de la tabla o usa Precargar desde sesión para actualizar."
        : $"Entidad seleccionada: {_entidades.FirstOrDefault(x => x.EntidadSfnId == EntidadExistenteId)?.CodigoEntidad ?? "última entidad de la sesión"}.";

    public string ResumenEntidadCuenta => string.IsNullOrWhiteSpace(EntidadCuentaId)
        ? "Sin entidad SFN vinculada. Selecciona una entidad registrada, usa Precargar desde sesión o registra una nueva abajo."
        : $"Entidad vinculada: {ResumenEntidadSeleccionada}.";

    public string ResumenPersonaNuevaEntidad => FormatearResumenPersona(
        PersonaNuevaEntidadId,
        NombrePersonaNuevaEntidad,
        string.Empty);

    private static string FormatearResumenPersona(string personaId, string nombre, string mensajeVacio)
    {
        if (string.IsNullOrWhiteSpace(personaId))
        {
            return mensajeVacio;
        }

        return string.IsNullOrWhiteSpace(nombre) ? "Persona vinculada." : nombre;
    }

    partial void OnIdentificacionPersonaEntidadChanged(string value)
    {
        _versionBusquedaEntidad++;
        PersonaEntidadId = NombrePersonaEntidad = string.Empty;
    }

    partial void OnIdentificacionPersonaNuevaEntidadChanged(string value)
    {
        _versionBusquedaCuenta++;
        PersonaNuevaEntidadId = NombrePersonaNuevaEntidad = string.Empty;
    }

    partial void OnEntidadCuentaIdChanged(string value) => OnPropertyChanged(nameof(ResumenEntidadSeleccionada));

    public void ConectarBusquedas() => _desconectada = false;

    public void DesconectarBusquedas()
    {
        _desconectada = true;
        InvalidarBusquedas();
    }

    public void InvalidarBusquedas()
    {
        _versionBusquedaEntidad++;
        _versionBusquedaCuenta++;
    }

    [ObservableProperty] public partial string? ErrorFormulario { get; private set; }

    partial void OnEntidadSeleccionadaChanged(FilaEntidadSfnTabla? value)
    {
        if (value?.EntidadSfnId != EntidadExistenteId)
        {
            IdentificacionPersonaEntidad = string.Empty;
            PersonaEntidadId = NombrePersonaEntidad = string.Empty;
        }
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

        Task listados = Task.WhenAll(ListadoEntidades.CargarAsync(cancellationToken: ct), ListadoCuentas.CargarAsync(cancellationToken: ct));
        var version = VersionSesion;
        var (cuentas, aviso) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        await listados;
        if (!EsSesionVigente(version))
        {
            return;
        }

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

    private void AlCambiarTextoPersonaEntidad(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorPersonaEntidad.Texto, _textoPersonaEntidadConfirmado, StringComparison.Ordinal))
        {
            _textoPersonaEntidadConfirmado = null;
            IdentificacionPersonaEntidad = BuscadorPersonaEntidad.Texto;
        }
    }

    private void AlCambiarTextoPersonaNuevaEntidad(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorPersonaNuevaEntidad.Texto, _textoPersonaNuevaEntidadConfirmado, StringComparison.Ordinal))
        {
            _textoPersonaNuevaEntidadConfirmado = null;
            IdentificacionPersonaNuevaEntidad = BuscadorPersonaNuevaEntidad.Texto;
        }
    }

    private Task SeleccionarPersonaEntidadAsync(OpcionBusquedaSocio opcion)
    {
        if (_desconectada || !PuedeEditar || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        _versionBusquedaEntidad++;
        _textoPersonaEntidadConfirmado = opcion.Identificacion;
        BuscadorPersonaEntidad.Texto = opcion.Identificacion;
        IdentificacionPersonaEntidad = opcion.Identificacion;
        PersonaEntidadId = opcion.PersonaId;
        NombrePersonaEntidad = opcion.NombreCompleto;
        ErrorFormulario = null;
        return Task.CompletedTask;
    }

    private Task BuscarTextoPersonaEntidadAsync(string texto)
    {
        IdentificacionPersonaEntidad = texto;
        return string.IsNullOrWhiteSpace(texto) || _desconectada
            ? Task.CompletedTask
            : BuscarPersonaEntidadCommand.ExecuteAsync(null);
    }

    private Task SeleccionarPersonaNuevaEntidadAsync(OpcionBusquedaSocio opcion)
    {
        if (_desconectada || !PuedeEditar || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        _versionBusquedaCuenta++;
        _textoPersonaNuevaEntidadConfirmado = opcion.Identificacion;
        BuscadorPersonaNuevaEntidad.Texto = opcion.Identificacion;
        IdentificacionPersonaNuevaEntidad = opcion.Identificacion;
        PersonaNuevaEntidadId = opcion.PersonaId;
        NombrePersonaNuevaEntidad = opcion.NombreCompleto;
        ErrorFormulario = null;
        return Task.CompletedTask;
    }

    private Task BuscarTextoPersonaNuevaEntidadAsync(string texto)
    {
        IdentificacionPersonaNuevaEntidad = texto;
        return string.IsNullOrWhiteSpace(texto) || _desconectada
            ? Task.CompletedTask
            : BuscarPersonaNuevaEntidadCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private Task BuscarPersonaEntidadAsync(CancellationToken ct)
    {
        var version = ++_versionBusquedaEntidad;
        return BuscarPersonaPorDocumentoAsync(
            IdentificacionPersonaEntidad,
            (id, nombre) =>
            {
                PersonaEntidadId = id;
                NombrePersonaEntidad = nombre;
            },
            () => !_desconectada && version == _versionBusquedaEntidad, ct);
    }

    [RelayCommand]
    private Task BuscarPersonaNuevaEntidadAsync(CancellationToken ct)
    {
        var version = ++_versionBusquedaCuenta;
        return BuscarPersonaPorDocumentoAsync(
            IdentificacionPersonaNuevaEntidad,
            (id, nombre) =>
            {
                PersonaNuevaEntidadId = id;
                NombrePersonaNuevaEntidad = nombre;
            },
            () => !_desconectada && version == _versionBusquedaCuenta, ct);
    }

    private async Task BuscarPersonaPorDocumentoAsync(
        string identificacion,
        Action<string, string> asignarResultado,
        Func<bool> vigente,
        CancellationToken ct)
    {
        var documento = identificacion.Trim();
        if (documento.Length < 5)
        {
            ErrorFormulario = "Ingrese un número de RUC o cédula válido para buscar la persona.";
            return;
        }

        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            tipoDocumento,
            documento,
            Plazo(),
            ct);
        if (!vigente() || ct.IsCancellationRequested)
        {
            return;
        }

        if (socio is null)
        {
            ErrorFormulario = aviso ?? "No se encontró ninguna persona registrada con esa identificación.";
            return;
        }

        asignarResultado(socio.PersonaId, socio.NombreCompleto);
        ErrorFormulario = null;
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
            LimpiarBuscadoresPersonas();
            ErrorFormulario = null;
            EntidadExistenteId = CodigoEntidad = string.Empty;
            TipoEntidad = "BANCO";
            AbrirModalFlotante(new FormularioEntidadSfn(this), 680);
        }
    }

    [RelayCommand]
    private void ActualizarEntidadSeleccionada() => ActualizarEntidad(EntidadSeleccionada);

    [RelayCommand]
    private void ActualizarEntidad(FilaEntidadSfnTabla? fila)
    {
        if (fila is not null && PuedeEditar && !Ocupado)
        {
            LimpiarBuscadoresPersonas();
            ErrorFormulario = null;
            EntidadSeleccionada = fila;
            EntidadExistenteId = fila.EntidadSfnId;
            PersonaEntidadId = fila.PersonaId;
            CodigoEntidad = fila.CodigoEntidad;
            TipoEntidad = fila.Tipo;
            NombrePersonaEntidad = "Persona vinculada a la entidad";
            AbrirModalFlotante(new FormularioEntidadSfn(this), 680);
        }
    }

    [RelayCommand]
    private void AbrirFormularioCuentaInstitucional()
    {
        if (PuedeEditar && !Ocupado)
        {
            LimpiarBuscadoresPersonas();
            ErrorFormulario = null;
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
            ErrorFormulario = "Seleccione una persona jurídica e ingrese un código de entidad válido.";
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
                EntidadSeleccionada = _entidades[0];
                ActualizarFuenteEntidades();
                _ = ListadoEntidades.CargarAsync();
                OnPropertyChanged(nameof(HayEntidades));
                OnPropertyChanged(nameof(EntidadesSesion));
                OnPropertyChanged(nameof(ResumenEntidadSeleccionada));
                ResumenEntidad = $"Entidad {e.CodigoEntidad} · {(e.FueActualizada ? "Actualizada" : "Registrada")}";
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
            ErrorFormulario = "Complete el número de cuenta, las firmas autorizadas, la cuenta contable y la entidad SFN.";
            return;
        }

        if (entidadId.Length == 0 && (personaEntidadId.Length == 0 || string.IsNullOrWhiteSpace(CodigoNuevaEntidad)))
        {
            ErrorFormulario = "Seleccione una entidad SFN registrada o complete los datos para registrarla en línea.";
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
                ActualizarFuenteCuentas();
                _ = ListadoCuentas.CargarAsync();
                OnPropertyChanged(nameof(HayCuentas));
                ResumenCuenta = $"Cuenta {c.Numero} registrada.";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Cuenta institucional registrada ({c.Numero}).");
            },
            ct);
    }

    [RelayCommand]
    private void FiltrarEntidades() => ActualizarFuenteEntidades();

    [RelayCommand]
    private void FiltrarCuentas() => ActualizarFuenteCuentas();

    [RelayCommand]
    private void LimpiarFiltroEntidades()
    {
        FiltroEntidades = string.Empty;
        ActualizarFuenteEntidades();
    }

    [RelayCommand]
    private void LimpiarFiltroCuentas()
    {
        FiltroCuentas = string.Empty;
        ActualizarFuenteCuentas();
    }

    private void ActualizarFuenteEntidades()
    {
        var filtro = FiltroEntidades.Trim();
        PaginadorEntidades.RefrescarFuente(_entidades.Where(x => filtro.Length == 0
            || x.CodigoEntidad.Contains(filtro, StringComparison.OrdinalIgnoreCase)
            || x.TipoVisible.Contains(filtro, StringComparison.OrdinalIgnoreCase)
            || x.Operacion.Contains(filtro, StringComparison.OrdinalIgnoreCase)));
    }

    private void ActualizarFuenteCuentas()
    {
        var filtro = FiltroCuentas.Trim();
        PaginadorCuentas.RefrescarFuente(_cuentas.Where(x => filtro.Length == 0
            || x.Numero.Contains(filtro, StringComparison.OrdinalIgnoreCase)
            || x.TipoVisible.Contains(filtro, StringComparison.OrdinalIgnoreCase)
            || x.FirmasAutorizadas.Contains(filtro, StringComparison.OrdinalIgnoreCase)));
    }

    protected override void AlCambiarUsuario()
    {
        ListadoEntidades.Limpiar();
        ListadoCuentas.Limpiar();
        EntidadFiltro = EntidadVinculada = null;
        _textoPersonaEntidadConfirmado = null;
        _textoPersonaNuevaEntidadConfirmado = null;
        BuscadorPersonaEntidad.Texto = string.Empty;
        BuscadorPersonaNuevaEntidad.Texto = string.Empty;
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        ListadoEntidades.Dispose();
        ListadoCuentas.Dispose();
        BuscadorPersonaEntidad.PropertyChanged -= AlCambiarTextoPersonaEntidad;
        BuscadorPersonaNuevaEntidad.PropertyChanged -= AlCambiarTextoPersonaNuevaEntidad;
        base.AlLiberar();
    }

    private void LimpiarBuscadoresPersonas()
    {
        InvalidarBusquedas();
        _textoPersonaEntidadConfirmado = null;
        _textoPersonaNuevaEntidadConfirmado = null;
        BuscadorPersonaEntidad.Texto = string.Empty;
        BuscadorPersonaNuevaEntidad.Texto = string.Empty;
        PersonaEntidadId = IdentificacionPersonaEntidad = NombrePersonaEntidad = string.Empty;
        PersonaNuevaEntidadId = IdentificacionPersonaNuevaEntidad = NombrePersonaNuevaEntidad = string.Empty;
    }

    protected override void LimpiarFormulario()
    {
        LimpiarBuscadoresPersonas();
        ErrorFormulario = null;
        CodigoEntidad = EntidadExistenteId = ResumenEntidad = EntidadCuentaId = CodigoNuevaEntidad =
            NumeroCuenta = FirmasAutorizadas = CuentaContableId = ResumenCuenta = string.Empty;
        TipoEntidad = "BANCO";
        TipoNuevaEntidad = "BANCO";
        TipoCuenta = "AHORROS";
        EntidadSeleccionada = null;
        CuentaContableSeleccionada = null;
        _entidades.Clear();
        _cuentas.Clear();
        FiltroEntidades = FiltroCuentas = string.Empty;
        ActualizarFuenteEntidades();
        ActualizarFuenteCuentas();
        OnPropertyChanged(nameof(HayEntidades));
        OnPropertyChanged(nameof(HayCuentas));
        OnPropertyChanged(nameof(EntidadesSesion));
    }
}
