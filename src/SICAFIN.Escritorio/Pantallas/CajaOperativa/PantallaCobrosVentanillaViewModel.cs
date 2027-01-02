using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila de cuota de crédito consultada para cobro en ventanilla.</summary>
public sealed record FilaCuotaCobroTabla(
    string CuotaId,
    int Numero,
    string Vencimiento,
    string Capital,
    string Interes,
    string MoraPendiente,
    string SaldoPendienteTotal,
    string Estado);

/// <summary>Fila de cargo pendiente de socio consultado para cobro en ventanilla.</summary>
public sealed record FilaCargoSocioTabla(
    string CargoSocioId,
    string CodigoConcepto,
    string Fecha,
    string Valor,
    string Pagado,
    string SaldoPendiente,
    long SaldoPendienteCentavos,
    string Estado);

/// <summary>Cobro de cuotas de crédito y cargos aprobados de socios desde ventanilla.</summary>
public sealed partial class PantallaCobrosVentanillaViewModel : PantallaEscrituraViewModel, IPantalla
{
    public PantallaCobrosVentanillaViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorCredito = new BuscadorCreditoPredictivoViewModel(canal, SeleccionarCreditoAsync, alInvalidarSeleccion: InvalidarCreditoBuscado);
        BuscadorSocioCargos = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioCargoAsync, BuscarSocioTextoAsync);
        BuscadorSocioCargos.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(BuscadorSocioCargos.Texto))
            {
                BusquedaSocioCargos = BuscadorSocioCargos.Texto;
            }
        };
        PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName is nameof(PuedeEditar) or nameof(PuedeCobrarCargo))
            {
                OnPropertyChanged(nameof(PuedeBuscarSocioCargos));
            }
        };
    }

    public BuscadorCreditoPredictivoViewModel BuscadorCredito { get; }

    private Task SeleccionarCreditoAsync(OpcionBusquedaCredito credito)
    {
        if (!PuedeCobrarCuota)
        {
            return Task.CompletedTask;
        }

        InvalidarCreditoBuscado();
        BusquedaCredito = credito.NumeroOperacion;
        return BuscarCreditoCommand.ExecuteAsync(null);
    }

    private void InvalidarCreditoBuscado()
    {
        CancelarConsultaActiva(BuscarCreditoCommand);
        BusquedaCredito = ResumenCredito = _creditoConsultado = string.Empty;
        _creditoCargado = false;
        _cuotas.Clear();
        PaginadorCuotas.RefrescarFuente(_cuotas);
    }
    private readonly List<FilaCuotaCobroTabla> _cuotas = [];
    private readonly List<FilaCargoSocioTabla> _cargos = [];
    private string _creditoConsultado = string.Empty;
    private string _socioConsultado = string.Empty;
    private bool _creditoCargado;
    private bool _cargosCargados;
    private CancellationTokenSource? _consultaCargosCts;
    private long _generacionCargos;
    private bool _liberadoCargos;

    /// <inheritdoc />
    public string Titulo => "Cobros de cuotas y cargos";

    /// <inheritdoc />
    public string Modulo => "Caja y ventanilla";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.CobrarCuotaDeCredito, CatalogoPermisos.CobrarCargoDelSocio];


    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado")];

    public PaginadorLista<FilaCuotaCobroTabla> PaginadorCuotas { get; } = new(8);
    public PaginadorLista<FilaCargoSocioTabla> PaginadorCargos { get; } = new(8);
    public BuscadorSocioPredictivoViewModel BuscadorSocioCargos { get; }
    public bool PuedeBuscarSocioCargos => PuedeCobrarCargo && (PuedeEditar || CapturaHabilitada && _consultaCargosCts is not null);

    private Task SeleccionarSocioCargoAsync(OpcionBusquedaSocio opcion) =>
        BuscarCargosPorSocioAsync(opcion.SocioId.Length > 0 ? opcion.SocioId : opcion.PersonaId);

    private Task BuscarSocioTextoAsync(string texto) =>
        string.IsNullOrWhiteSpace(texto) ? LimpiarCargosSocioAsync(CancellationToken.None) : BuscarCargosPorSocioAsync(texto);

    private Task BuscarCargosPorSocioAsync(string texto)
    {
        BusquedaSocioCargos = texto;
        return BuscarCargosSocioAsync(CancellationToken.None);
    }

    partial void OnBusquedaSocioCargosChanged(string value)
    {
        if (_liberadoCargos)
        {
            return;
        }
        ++_generacionCargos;
        CancelarBusquedaCargos();
        _cargosCargados = false;
        _socioConsultado = string.Empty;
        Canal.Operativo.UltimoSocioId = string.Empty;
        ResumenSocioCargos = string.Empty;
        CargoSeleccionado = null;
        CargoSocioId = MontoCargoTexto = string.Empty;
        ResumenPagoCargo = string.Empty;
        _cargos.Clear();
        PaginadorCargos.RefrescarFuente(_cargos);
    }


    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeCobrarCuota { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCobrarCargo { get; private set; } = true;

    // --- Cuotas ---
    [ObservableProperty] public partial string BusquedaCredito { get; set; } = string.Empty;
    private CancellationTokenSource? _cargaCatalogo;
    public ObservableCollection<string> CanalesDisponibles { get; } = ["VENTANILLA"];

    [ObservableProperty] public partial string? CanalCodigo { get; set; } = "VENTANILLA";
    [ObservableProperty] public partial string ResumenCredito { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoCuotaTexto { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoCuota))]
    public partial string TurnoCuotaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoCuota { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionCuota))]
    public partial string SolicitudAprobacionCuotaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorCuotaSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPorCuota { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPagoCuota { get; private set; } = string.Empty;

    // --- Cargos ---
    [ObservableProperty] public partial string BusquedaSocioCargos { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSocioCargos { get; private set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCargoSeleccionado))]
    public partial FilaCargoSocioTabla? CargoSeleccionado { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCargoSeleccionado))]
    public partial string CargoSocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoCargoTexto { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoCargo))]
    public partial string TurnoCargoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoCargo { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionCargo))]
    public partial string SolicitudAprobacionCargoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorCargoSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPorCargo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPagoCargo { get; private set; } = string.Empty;

    public string ResumenTurnoCuota => !string.IsNullOrWhiteSpace(TurnoCuotaId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario.";

    public string ResumenTurnoCargo => !string.IsNullOrWhiteSpace(TurnoCargoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario.";

    public string ResumenAprobacionCuota => string.IsNullOrWhiteSpace(SolicitudAprobacionCuotaId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    public string ResumenAprobacionCargo => string.IsNullOrWhiteSpace(SolicitudAprobacionCargoId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    public string ResumenCargoSeleccionado => CargoSeleccionado is { } cargo
        ? $"{cargo.CodigoConcepto} · Pendiente {cargo.SaldoPendiente} ({cargo.Estado})"
        : !string.IsNullOrWhiteSpace(CargoSocioId)
            ? "Cargo seleccionado."
            : "Seleccione un cargo pendiente en la tabla superior.";

    partial void OnSupervisorCuotaSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPorCuota = value?.UsuarioId ?? string.Empty;

    partial void OnSupervisorCargoSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPorCargo = value?.UsuarioId ?? string.Empty;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        PrecargarTurno();
        var version = VersionSesion;
        using var carga = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cargaCatalogo = carga;
        try
        {
            try
            {
                using var llamada = Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                    .ConsultarCanalesPagoAsync(new ConsultarCanalesPagoSolicitud { ProductoId = string.Empty },
                        deadline: Plazo(), cancellationToken: carga.Token);
                var respuesta = await llamada.ResponseAsync;
                if (!EsSesionVigente(version) || carga.IsCancellationRequested)
                {
                    return;
                }

                if (respuesta.Exito && respuesta.Canales.Count > 0)
                {
                    CanalesDisponibles.Clear();
                    foreach (var canal in respuesta.Canales.OrderBy(static c => c.Codigo, StringComparer.Ordinal))
                    {
                        CanalesDisponibles.Add(canal.Codigo);
                    }
                    if (CanalCodigo == "VENTANILLA" && !CanalesDisponibles.Contains("VENTANILLA", StringComparer.Ordinal))
                    {
                        CanalesDisponibles.Insert(0, "VENTANILLA");
                    }
                }
            }
            catch (RpcException) when (!carga.IsCancellationRequested)
            {
                // El catálogo de canales puede no estar disponible para este rol.
            }

            if (!EsSesionVigente(version) || carga.IsCancellationRequested)
            {
                return;
            }

            var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), carga.Token);
            if (!EsSesionVigente(version) || carga.IsCancellationRequested)
            {
                return;
            }

            SupervisoresDisponibles.Clear();
            SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
            foreach (var usuario in usuarios)
            {
                SupervisoresDisponibles.Add(usuario);
            }

            SupervisorCuotaSeleccionado = SupervisoresDisponibles[0];
            SupervisorCargoSeleccionado = SupervisoresDisponibles[0];
        }
        catch (RpcException) when (!carga.IsCancellationRequested)
        {
            // El catálogo puede no estar disponible para este rol.
        }
        catch (RpcException) when (carga.IsCancellationRequested)
        {
            return;
        }
        catch (OperationCanceledException) when (carga.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(_cargaCatalogo, carga))
            {
                _cargaCatalogo = null;
            }
        }
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.CobrarCuotaDeCredito),
            sesion.TieneCapacidad(CatalogoPermisos.CobrarCargoDelSocio));
    }

    internal void EstablecerAutorizacion(bool puedeCobrarCuota, bool puedeCobrarCargo)
    {
        PuedeCobrarCuota = puedeCobrarCuota;
        PuedeCobrarCargo = puedeCobrarCargo;
        IndicePestana = puedeCobrarCuota ? 0 : 1;
    }

    partial void OnCargoSeleccionadoChanged(FilaCargoSocioTabla? value)
    {
        if (value is not null)
        {
            CargoSocioId = value.CargoSocioId;
            MontoCargoTexto = (value.SaldoPendienteCentavos / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    [RelayCommand]
    private void PrecargarTurno()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoCuotaId = Canal.Operativo.TurnoActivoId;
            TurnoCargoId = Canal.Operativo.TurnoActivoId;
        }
    }

    [RelayCommand]
    private Task BuscarCreditoAsync(CancellationToken ct)
    {
        var entrada = BusquedaCredito.Trim();
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número de operación o identificador del crédito.");
            return Task.CompletedTask;
        }

        return ConsultarCreditoInternoAsync(entrada, null, ct);
    }

    /// <summary>Abre la pestaña de cuotas y consulta el crédito recibido desde el listado.</summary>
    public void AplicarOperacionCredito(string numeroOperacion)
    {
        if (!PuedeCobrarCuota || string.IsNullOrWhiteSpace(numeroOperacion))
        {
            return;
        }

        IndicePestana = 0;
        InvalidarCreditoBuscado();
        BusquedaCredito = numeroOperacion.Trim();
        BuscadorCredito.EstablecerTexto(BusquedaCredito);
        BuscarCreditoCommand.Execute(null);
    }

    [RelayCommand]
    private Task LimpiarCreditoAsync(CancellationToken ct)
    {
        CancelarConsultaActiva(BuscarCreditoCommand);
        BusquedaCredito = ResumenCredito = string.Empty;
        _creditoCargado = false;
        _cuotas.Clear();
        PaginadorCuotas.RefrescarFuente(_cuotas);
        return Task.CompletedTask;
    }

    private Task ConsultarCreditoInternoAsync(string clave, string? mensajeConfirmacionPrevio, CancellationToken ct)
    {
        var canalCodigo = (CanalCodigo ?? string.Empty).Trim();
        if (canalCodigo.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione un canal de pago válido.");
            return Task.CompletedTask;
        }

        var esUuid = FormatosOperativos.TryParseUuid(clave, out _);
        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeCobrarCuota,
            async token =>
            {
                var sol = esUuid
                    ? new ConsultarCreditoCobroSolicitud { CreditoId = clave, CanalCodigo = canalCodigo }
                    : new ConsultarCreditoCobroSolicitud { NumeroOperacion = clave, CanalCodigo = canalCodigo };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .ConsultarCreditoCobroAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _creditoCargado = true;
                _creditoConsultado = clave;
                ResumenCredito = $"{r.NombreTitular} · Operación {r.NumeroOperacion} ({EstadoListadoCredito.DesdeCodigo(r.EstadoCredito).Etiqueta}) · "
                    + $"Días mora {r.DiasMora} · Total a pagar {FormatosOperativos.FormatearDolares(r.TotalAPagar?.Centavos ?? 0)}";
                _cuotas.Clear();
                _cuotas.AddRange(r.Cuotas.Select(static c => new FilaCuotaCobroTabla(
                    c.CuotaId,
                    c.Numero,
                    c.Vencimiento,
                    FormatosOperativos.FormatearDolares(c.Capital?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(c.Interes?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(c.MoraPendiente?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(c.SaldoPendienteTotal?.Centavos ?? 0),
                    c.Estado)));
                PaginadorCuotas.RefrescarFuente(_cuotas);
            },
            () =>
            {
                _creditoCargado = false;
                ResumenCredito = string.Empty;
                _cuotas.Clear();
                PaginadorCuotas.RefrescarFuente(_cuotas);
            },
            () => _cuotas.Count > 0,
            "No se pudo consultar el crédito para cobro.",
            ct,
            mensajeConfirmacionPrevio);
    }

    [RelayCommand]
    private async Task CobrarCuotaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCobrarCuota)
        {
            return;
        }

        var clave = string.IsNullOrWhiteSpace(BusquedaCredito) ? _creditoConsultado : BusquedaCredito.Trim();
        var canalCodigo = (CanalCodigo ?? string.Empty).Trim();
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoCuotaId) ? Canal.Operativo.TurnoActivoId : TurnoCuotaId;
        if (canalCodigo.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione un canal de pago válido.");
            return;
        }

        if (clave.Length == 0
            || !FormatosOperativos.TryParseCentavos(MontoCuotaTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionCuotaId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorCuota, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el crédito, un monto positivo válido y identificadores válidos opcionales.");
            return;
        }

        var solicitud = new CobrarCuotaCreditoSolicitud
        {
            Monto = new Dinero { Centavos = montoCentavos },
            TurnoId = turnoId,
            CanalCodigo = canalCodigo,
            DocumentoSoporte = DocumentoCuota.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };
        if (FormatosOperativos.TryParseUuid(clave, out var credUuid))
        {
            solicitud.CreditoId = credUuid.ToString("D");
        }
        else
        {
            solicitud.NumeroOperacion = clave;
        }

        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraAsync(
            OperacionesIdempotentes.CobrarCuotaCredito,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .CobrarCuotaCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo cobrar la cuota." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionCuotaId = r.SolicitudAprobacionId;
                    ResumenPagoCuota = "Pendiente de doble firma · Solicitud vinculada.";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Cobro de cuota pendiente de doble firma ({r.SolicitudAprobacionId}).");
                    return;
                }

                ResumenPagoCuota = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · Capital {FormatosOperativos.FormatearDolares(r.CapitalImputado?.Centavos ?? 0)} · "
                    + $"Interés {FormatosOperativos.FormatearDolares(r.InteresImputado?.Centavos ?? 0)} · Mora {FormatosOperativos.FormatearDolares(r.MoraImputada?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Cobro de cuota confirmado · Comprobante {r.Comprobante}.");
            },
            ct);

        if (_creditoCargado && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarCreditoInternoAsync(_creditoConsultado, Mensaje, ct);
        }
    }

    [RelayCommand]
    private Task BuscarCargosSocioAsync(CancellationToken ct)
    {
        var entrada = BusquedaSocioCargos.Trim();
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la identificación, número o identificador del socio.");
            return Task.CompletedTask;
        }

        return EjecutarBusquedaCargosAsync(entrada, null, ct);
    }

    private async Task EjecutarBusquedaCargosAsync(string clave, string? mensaje, CancellationToken ct)
    {
        CancelarBusquedaCargos();
        if (!PuedeEditar || !PuedeCobrarCargo)
        {
            return;
        }

        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaCargosCts = consulta;
        var generacion = ++_generacionCargos;
        try
        {
            await ConsultarCargosInternoAsync(clave, mensaje, consulta.Token, generacion);
        }
        finally
        {
            if (ReferenceEquals(_consultaCargosCts, consulta))
            {
                _consultaCargosCts = null;
                OnPropertyChanged(nameof(PuedeBuscarSocioCargos));
            }
        }
    }

    private void CancelarBusquedaCargos()
    {
        if (_consultaCargosCts is not { } consulta)
        {
            return;
        }

        _consultaCargosCts = null;
        consulta.Cancel();
        CancelarConsultaActiva();
    }

    [RelayCommand]
    private Task LimpiarCargosSocioAsync(CancellationToken ct)
    {
        CancelarConsultaActiva(BuscarCargosSocioCommand);
        BusquedaSocioCargos = ResumenSocioCargos = string.Empty;
        CargoSeleccionado = null;
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        SupervisorCuotaSeleccionado = SupervisoresDisponibles[0];
        SupervisorCargoSeleccionado = SupervisoresDisponibles[0];
        _cargosCargados = false;
        _cargos.Clear();
        PaginadorCargos.RefrescarFuente(_cargos);
        return Task.CompletedTask;
    }

    private Task ConsultarCargosInternoAsync(string clave, string? mensajeConfirmacionPrevio, CancellationToken ct, long generacion = -1) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeCobrarCargo,
            async token =>
            {
                var sol = new ConsultarCargosSocioSolicitud();
                if (FormatosOperativos.TryParseUuid(clave, out _))
                {
                    sol.SocioId = clave;
                }
                else if (clave.StartsWith("SOC-", StringComparison.OrdinalIgnoreCase))
                {
                    sol.NumeroSocio = clave;
                }
                else
                {
                    sol.Identificacion = clave;
                }

                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .ConsultarCargosSocioAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                if (_liberadoCargos || ct.IsCancellationRequested || (generacion >= 0 && generacion != _generacionCargos))
                {
                    return;
                }
                _cargosCargados = true;
                _socioConsultado = clave;
                Canal.Operativo.UltimoSocioId = r.SocioId;
                ResumenSocioCargos = $"{r.NombreTitular} · Socio {r.NumeroSocio} ({r.EstadoSocio}) · {r.Cargos.Count} cargo(s)";
                CargoSeleccionado = null;
                SupervisoresDisponibles.Clear();
                SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
                SupervisorCuotaSeleccionado = SupervisoresDisponibles[0];
                SupervisorCargoSeleccionado = SupervisoresDisponibles[0];
                _cargos.Clear();
                _cargos.AddRange(r.Cargos.Select(static c => new FilaCargoSocioTabla(
                    c.CargoSocioId,
                    c.CodigoConcepto,
                    c.Fecha,
                    FormatosOperativos.FormatearDolares(c.Valor?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(c.Pagado?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(c.SaldoPendiente?.Centavos ?? 0),
                    c.SaldoPendiente?.Centavos ?? 0,
                    c.Estado)));
                PaginadorCargos.RefrescarFuente(_cargos);
            },
            () =>
            {
                if (_liberadoCargos || ct.IsCancellationRequested || (generacion >= 0 && generacion != _generacionCargos))
                {
                    return;
                }
                _cargosCargados = false;
                CargoSeleccionado = null;
                SupervisoresDisponibles.Clear();
                SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
                SupervisorCuotaSeleccionado = SupervisoresDisponibles[0];
                SupervisorCargoSeleccionado = SupervisoresDisponibles[0];
                ResumenSocioCargos = string.Empty;
                _cargos.Clear();
                PaginadorCargos.RefrescarFuente(_cargos);
            },
            () => _cargos.Count > 0,
            "No se pudieron consultar los cargos del socio.",
            ct,
            mensajeConfirmacionPrevio);

    protected override void AlLiberar()
    {
        _cargaCatalogo?.Cancel();
        BuscadorCredito.Dispose();
        base.AlLiberar();
        CancelarConsultaActiva(BuscarCreditoCommand, BuscarCargosSocioCommand);
        _liberadoCargos = true;
        ++_generacionCargos;
        CancelarBusquedaCargos();
    }

    [RelayCommand]
    private async Task CobrarCargoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCobrarCargo)
        {
            return;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoCargoId) ? Canal.Operativo.TurnoActivoId : TurnoCargoId;
        if (!FormatosOperativos.TryParseUuid(CargoSocioId, out var cargoId)
            || !FormatosOperativos.TryParseCentavos(MontoCargoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionCargoId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorCargo, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione o ingrese el identificador del cargo, un monto positivo y identificadores opcionales válidos.");
            return;
        }

        var solicitud = new CobrarCargoSocioSolicitud
        {
            CargoSocioId = cargoId.ToString("D"),
            Monto = new Dinero { Centavos = montoCentavos },
            TurnoId = turnoId,
            DocumentoSoporte = DocumentoCargo.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };

        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraAsync(
            OperacionesIdempotentes.CobrarCargoSocio,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .CobrarCargoSocioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo cobrar el cargo del socio." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionCargoId = r.SolicitudAprobacionId;
                    ResumenPagoCargo = "Pendiente de doble firma · Solicitud vinculada.";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Cobro de cargo pendiente de doble firma ({r.SolicitudAprobacionId}).");
                    return;
                }

                ResumenPagoCargo = $"Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · Saldo pendiente {FormatosOperativos.FormatearDolares(r.SaldoPendienteResultante?.Centavos ?? 0)} ({r.EstadoCargoResultante})";
                PublicarAviso(TipoNotificacion.Exito, $"Cargo cobrado · Comprobante {r.Comprobante}.");
            },
            ct);

        if (_cargosCargados && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await EjecutarBusquedaCargosAsync(_socioConsultado, Mensaje, ct);
        }
    }

    protected override void AlCambiarUsuario()
    {
        _cargaCatalogo?.Cancel();
        CanalesDisponibles.Clear();
        CanalesDisponibles.Add("VENTANILLA");
        base.AlCambiarUsuario();
        ++_generacionCargos;
        CancelarBusquedaCargos();
        CancelarConsultaActiva(BuscarCreditoCommand, BuscarCargosSocioCommand);
        _creditoCargado = _cargosCargados = false;
    }

    protected override void LimpiarFormulario()
    {
        BuscadorCredito.Limpiar();
        BuscadorSocioCargos.Texto = string.Empty;
        BusquedaCredito = ResumenCredito = MontoCuotaTexto = TurnoCuotaId = DocumentoCuota =
            SolicitudAprobacionCuotaId = AprobadoPorCuota = ResumenPagoCuota = string.Empty;
        CanalCodigo = "VENTANILLA";
        BusquedaSocioCargos = ResumenSocioCargos = CargoSocioId = MontoCargoTexto = TurnoCargoId = DocumentoCargo =
            SolicitudAprobacionCargoId = AprobadoPorCargo = ResumenPagoCargo = string.Empty;
        CargoSeleccionado = null;
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        SupervisorCuotaSeleccionado = SupervisoresDisponibles[0];
        SupervisorCargoSeleccionado = SupervisoresDisponibles[0];
        _cuotas.Clear();
        _cargos.Clear();
        PaginadorCuotas.RefrescarFuente(_cuotas);
        PaginadorCargos.RefrescarFuente(_cargos);
    }
}
