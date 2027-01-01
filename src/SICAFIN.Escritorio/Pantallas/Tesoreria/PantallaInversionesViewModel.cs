using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para registrar una inversión financiera.</summary>
public sealed record FormularioRegistrarInversion(PantallaInversionesViewModel Pantalla);

/// <summary>Cuota proyectada de rendimientos del cronograma de inversión.</summary>
public sealed record FilaCuotaInversionTabla(
    int NumeroCuota,
    string FechaPago,
    int DiasPeriodo,
    string RendimientoEstimado);

/// <summary>Opción con etiqueta visible y valor de contrato independiente.</summary>
public sealed record OpcionInversion(string Valor, string Etiqueta);

/// <summary>Registro y consulta de inversiones financieras institucionales.</summary>
public sealed partial class PantallaInversionesViewModel
    : PantallaEscrituraViewModel, IPantalla
{
    private readonly List<FilaCuotaInversionTabla> _cuotas = [];

    public PantallaInversionesViewModel(CanalServicio canal) : base(canal)
    {
        ListadoInversiones = new(canal, ListadoTesoreria.Inversiones, NotificarErrorSesion);
        ListadoEntidades = new(canal, ListadoTesoreria.Entidades, NotificarErrorSesion);
        ListadoInversiones.FiltrosCambiados += DesvincularConsulta;
    }

    public ListadoTesoreriaViewModel ListadoInversiones { get; }
    public ListadoTesoreriaViewModel ListadoEntidades { get; }

    [ObservableProperty] public partial FilaTesoreriaLista? EntidadInversionSeleccionada { get; set; }

    partial void OnEntidadInversionSeleccionadaChanged(FilaTesoreriaLista? value)
    {
        EntidadSfnId = value?.Id ?? string.Empty;
        OnPropertyChanged(nameof(ResumenEntidadSfn));
    }

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        bool permitido = sesion.TieneCapacidad(CatalogoPermisos.RegistrarInversion);
        ListadoInversiones.Autorizar(permitido);
        ListadoEntidades.Autorizar(permitido);
    }

    [RelayCommand]
    private Task RecargarListadosAsync(CancellationToken cancellationToken) => Task.WhenAll(
        ListadoInversiones.CargarAsync(cancellationToken: cancellationToken),
        ListadoEntidades.CargarAsync(cancellationToken: cancellationToken));

    [RelayCommand]
    private async Task ConsultarFilaAsync(FilaTesoreriaLista? fila, CancellationToken cancellationToken)
    {
        if (fila is not null && !Ocupado)
        {
            InversionConsultaId = fila.Id;
            await ConsultarInversionAsync(cancellationToken);
        }
    }

    private void DesvincularConsulta() => InversionConsultaId = string.Empty;

    /// <inheritdoc />
    public string Titulo => "Inversiones";

    /// <inheritdoc />
    public string Modulo => "Tesorería";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarInversion];


    public IReadOnlyList<OpcionInversion> OpcionesTipoInversion { get; } =
        [new("CUENTA_AHORRO", "Cuenta de ahorro"), new("PLAZO_FIJO", "Plazo fijo")];
    public IReadOnlyList<string> BasesDias { get; } = ["360", "365"];
    public IReadOnlyList<OpcionInversion> OpcionesPeriodicidadPago { get; } =
        [new("MENSUAL", "Mensual"), new("TRIMESTRAL", "Trimestral"), new("SEMESTRAL", "Semestral"),
         new("ANUAL", "Anual"), new("AL_VENCIMIENTO", "Al vencimiento")];

    public IReadOnlyList<string> TiposInversion => [.. OpcionesTipoInversion.Select(x => x.Valor)];
    public IReadOnlyList<string> PeriodicidadesPago => [.. OpcionesPeriodicidadPago.Select(x => x.Valor)];

    public OpcionInversion? TipoSeleccionado
    {
        get => OpcionesTipoInversion.FirstOrDefault(x => x.Valor == TipoInversion);
        set
        {
            if (value is not null)
            {
                TipoInversion = value.Valor;
            }
        }
    }

    public OpcionInversion? PeriodicidadSeleccionada
    {
        get => OpcionesPeriodicidadPago.FirstOrDefault(x => x.Valor == PeriodicidadPago);
        set
        {
            if (value is not null)
            {
                PeriodicidadPago = value.Valor;
            }
        }
    }

    partial void OnTipoInversionChanged(string value) => OnPropertyChanged(nameof(TipoSeleccionado));
    partial void OnPeriodicidadPagoChanged(string value) => OnPropertyChanged(nameof(PeriodicidadSeleccionada));

    public PaginadorLista<FilaCuotaInversionTabla> PaginadorCronograma { get; } = new(8);
    [ObservableProperty] public partial string BusquedaCronograma { get; set; } = string.Empty;
    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } = [];
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } = [];
    public ObservableCollection<OpcionTipoTransaccionCatalogo> TiposTransaccionDisponibles { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaContableSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionTipoTransaccionCatalogo? TipoTransaccionSeleccionado { get; set; }

    // --- Tab 0: Registrar ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEntidadSfn))]
    public partial string EntidadSfnId { get; set; } = string.Empty;

    [ObservableProperty] public partial string TipoInversion { get; set; } = "PLAZO_FIJO";
    [ObservableProperty] public partial string MontoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TasaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaApertura { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlazoDiasTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaVencimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string BaseDiasTexto { get; set; } = "360";
    [ObservableProperty] public partial string PeriodicidadPago { get; set; } = "AL_VENCIMIENTO";
    [ObservableProperty] public partial string CuentaContableId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudAprobacion))]
    public partial string SolicitudAprobacionId { get; set; } = string.Empty;

    [ObservableProperty] public partial string TipoTransaccionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string Glosa { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;

    // --- Tab 1: Consultar + cronograma compartido ---
    [ObservableProperty] public partial string InversionConsultaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReferenciaSesion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenInversion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string DetallePlazo { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MontoVisible { get; private set; } = string.Empty;
    [ObservableProperty] public partial string TasaVisible { get; private set; } = string.Empty;
    [ObservableProperty] public partial string RendimientoVisible { get; private set; } = string.Empty;

    public bool HayCuotasCronograma => _cuotas.Count > 0;

    [RelayCommand]
    private void LimpiarBusquedaCronograma() => BusquedaCronograma = string.Empty;

    partial void OnBusquedaCronogramaChanged(string value) => ActualizarCronogramaVisible();

    private void ActualizarCronogramaVisible()
    {
        var termino = BusquedaCronograma.Trim();
        PaginadorCronograma.RefrescarFuente(string.IsNullOrEmpty(termino)
            ? _cuotas
            : _cuotas.Where(c => c.NumeroCuota.ToString(CultureInfo.InvariantCulture).Contains(termino, StringComparison.OrdinalIgnoreCase)
                || c.FechaPago.Contains(termino, StringComparison.OrdinalIgnoreCase)
                || c.DiasPeriodo.ToString(CultureInfo.InvariantCulture).Contains(termino, StringComparison.OrdinalIgnoreCase)
                || c.RendimientoEstimado.Contains(termino, StringComparison.OrdinalIgnoreCase)));
        OnPropertyChanged(nameof(HayCuotasCronograma));
    }
    private bool _normalizandoConsulta;
    private ConsultarInversionSolicitud? _ultimaConsulta;
    [ObservableProperty] public partial bool ConsultaReintentable { get; private set; }

    partial void OnInversionConsultaIdChanged(string value)
    {
        if (_normalizandoConsulta) return;
        CancelarConsultaActiva(ConsultarInversionCommand, ReintentarConsultaCommand);
        _ultimaConsulta = null;
        ConsultaReintentable = false;
        LimpiarConsulta();
    }

    [RelayCommand]
    private Task ReintentarConsultaAsync(CancellationToken ct) => _ultimaConsulta is { } solicitud
        ? EjecutarConsultaInversionAsync(solicitud, ct) : Task.CompletedTask;

    internal void AlDesmontarVista()
    {
        ListadoInversiones.Cancelar();
        ListadoEntidades.Cancelar();
        CancelarConsultaActiva(ConsultarInversionCommand, ReintentarConsultaCommand);
        ConsultaReintentable = false;
    }

    public string ResumenEntidadSfn => EntidadInversionSeleccionada?.Etiqueta ?? (string.IsNullOrWhiteSpace(EntidadSfnId)
        ? "Sin entidad SFN vinculada. Regístrala en Entidades y cuentas o usa Precargar desde sesión."
        : $"Entidad SFN vinculada · referencia {FormatosOperativos.FormatearReferencia(EntidadSfnId, FormatosOperativos.EstiloReferencia.IdentificadorCorto)}.");

    public string ResumenSolicitudAprobacion => string.IsNullOrWhiteSpace(SolicitudAprobacionId)
        ? "Sin solicitud de doble firma previa (se generará si supera umbral)."
        : $"Solicitud de doble firma · referencia {FormatosOperativos.FormatearReferencia(SolicitudAprobacionId, FormatosOperativos.EstiloReferencia.IdentificadorCorto)}.";

    partial void OnCuentaContableSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaContableId)))
        {
            CuentaContableId = value.CuentaContableId;
        }
    }

    partial void OnResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionId)))
        {
            ResolucionId = value.ResolucionId;
        }
    }

    partial void OnTipoTransaccionSeleccionadoChanged(OpcionTipoTransaccionCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.TipoId) || string.IsNullOrWhiteSpace(TipoTransaccionId)))
        {
            TipoTransaccionId = value.TipoId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var cuentasTask = ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        var organosTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var tiposTask = ConsultasRapidasCanal.ListarTiposTransaccionAsync(Canal, Plazo(), ct);
        var version = VersionSesion;
        await Task.WhenAll(cuentasTask, organosTask, tiposTask, RecargarListadosAsync(ct));
        if (!EsSesionVigente(version))
        {
            return;
        }

        var (cuentas, avisoCuentas) = await cuentasTask;
        CuentasContablesDisponibles.Clear();
        foreach (var cuenta in cuentas)
        {
            CuentasContablesDisponibles.Add(cuenta);
        }

        CuentaContableSeleccionada = !string.IsNullOrWhiteSpace(CuentaContableId)
            ? CuentasContablesDisponibles.FirstOrDefault(
                x => string.Equals(x.CuentaContableId, CuentaContableId, StringComparison.OrdinalIgnoreCase))
            : CuentasContablesDisponibles.FirstOrDefault();

        var (_, resoluciones, avisoOrganos) = await organosTask;
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada"));
        foreach (var resolucion in resoluciones)
        {
            ResolucionesDisponibles.Add(resolucion);
        }

        ResolucionSeleccionada = string.IsNullOrWhiteSpace(ResolucionId)
            ? ResolucionesDisponibles.FirstOrDefault()
            : ResolucionesDisponibles.FirstOrDefault(
                x => string.Equals(x.ResolucionId, ResolucionId, StringComparison.OrdinalIgnoreCase));

        var (tipos, avisoTipos) = await tiposTask;
        TiposTransaccionDisponibles.Clear();
        TiposTransaccionDisponibles.Add(new OpcionTipoTransaccionCatalogo(string.Empty, "Sin tipo de transacción asignado"));
        foreach (var tipo in tipos)
        {
            TiposTransaccionDisponibles.Add(tipo);
        }

        TipoTransaccionSeleccionado = string.IsNullOrWhiteSpace(TipoTransaccionId)
            ? TiposTransaccionDisponibles.FirstOrDefault()
            : TiposTransaccionDisponibles.FirstOrDefault(
                x => string.Equals(x.TipoId, TipoTransaccionId, StringComparison.OrdinalIgnoreCase));

        var aviso = avisoCuentas ?? avisoOrganos ?? avisoTipos;
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    [RelayCommand]
    private void AbrirRegistrarInversion()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioRegistrarInversion(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimaEntidadSfnId is { Length: > 0 } entidadId)
        {
            EntidadSfnId = entidadId;
        }

        if (Canal.Operativo.UltimaInversionId is { Length: > 0 })
        {
            InversionConsultaId = string.Empty;
            ReferenciaSesion = $"Inversión de sesión disponible · referencia {FormatosOperativos.FormatearReferencia(Canal.Operativo.UltimaInversionId, FormatosOperativos.EstiloReferencia.IdentificadorCorto)}.";
        }

        if (Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solId)
        {
            SolicitudAprobacionId = solId;
        }
    }

    [RelayCommand]
    private async Task RegistrarInversionAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var entTexto = string.IsNullOrWhiteSpace(EntidadSfnId) ? Canal.Operativo.UltimaEntidadSfnId : EntidadSfnId;
        var solAprobTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionId;
        if (!FormatosOperativos.TryParseUuid(entTexto, out var entidadId)
            || !FormatosOperativos.TryParseUuid(CuentaContableId, out var cuentaId)
            || !FormatosOperativos.TryParseCentavos(MontoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(TasaTexto, out var tasaMillonesimas)
            || tasaMillonesimas > 1_000_000
            || !FormatosOperativos.TryParseFechaIso(FechaApertura, out var apertura)
            || !FormatosOperativos.TryParseEntero(PlazoDiasTexto, 1, 3650, out var plazoDias)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaVencimiento, out var vencimiento)
            || !FormatosOperativos.TryParseEntero(BaseDiasTexto, 360, 365, out var baseDias)
            || baseDias is not (360 or 365)
            || !FormatosOperativos.TryParseUuidOpcional(ResolucionId, out var resolucionId)
            || !FormatosOperativos.TryParseUuidOpcional(solAprobTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(TipoTransaccionId, out var tipoTxId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique entidad SFN, cuenta contable, monto, tasa (%), fecha de apertura y plazo.");
            return;
        }

        var solicitud = new RegistrarInversionSolicitud
        {
            EntidadSfnId = entidadId.ToString("D"),
            Tipo = string.IsNullOrWhiteSpace(TipoInversion) ? "PLAZO_FIJO" : TipoInversion,
            Monto = new Dinero { Centavos = montoCentavos },
            Tasa = new Tasa { Millonesimas = tasaMillonesimas },
            Apertura = apertura,
            PlazoDias = plazoDias,
            Vencimiento = vencimiento,
            BaseDias = baseDias,
            PeriodicidadPagoInteres = string.IsNullOrWhiteSpace(PeriodicidadPago) ? "AL_VENCIMIENTO" : PeriodicidadPago,
            CuentaContableId = cuentaId.ToString("D"),
            ResolucionId = resolucionId,
            SolicitudAprobacionId = solAprobId,
            TipoTransaccionId = tipoTxId,
            Glosa = Glosa.Trim(),
            DocumentoSoporte = DocumentoSoporte.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D9.RegistrarInversion",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .RegistrarInversionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Inversion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar la inversión." },
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                CargarInversion(r.Inversion!, $"Inversión {r.Inversion.Tipo} registrada ({r.Inversion.Comprobante}).");
                _ = ListadoInversiones.CargarAsync();
            },
            ct);
    }

    [RelayCommand]
    private async Task ConsultarInversionAsync(CancellationToken ct)
    {
        var invTexto = string.IsNullOrWhiteSpace(InversionConsultaId)
            ? Canal.Operativo.UltimaInversionId
            : InversionConsultaId;
        if (!FormatosOperativos.TryParseUuid(invTexto, out var inversionId))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione una inversión del listado.");
            return;
        }

        _ultimaConsulta = new ConsultarInversionSolicitud { InversionId = inversionId.ToString("D") };
        await EjecutarConsultaInversionAsync(_ultimaConsulta, ct);
    }

    private async Task EjecutarConsultaInversionAsync(ConsultarInversionSolicitud solicitud, CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        ConsultaReintentable = false;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .ConsultarInversionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Inversion is not null,
            static r => r.Error,
            r => CargarInversion(r.Inversion!, "Inversión consultada."),
            LimpiarConsulta,
            () => !string.IsNullOrEmpty(ResumenInversion),
            "No se pudo consultar la inversión financiera.",
            ct);
        if (generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            ConsultaReintentable = MensajeErrorActual is not null;
        }
    }


    private static string EtiquetaTipo(string tipo) =>
        tipo == "CUENTA_AHORRO" ? "Cuenta de ahorro" : tipo == "PLAZO_FIJO" ? "Plazo fijo" : "Tipo no reconocido";

    private static string EtiquetaEstado(string estado) => estado switch
    {
        "RENOVADA" => "Renovada",
        "VIGENTE" => "Vigente",
        "VENCIDA" => "Vencida",
        "CANCELADA" => "Cancelada",
        _ => "Estado no reconocido"
    };

    private void CargarInversion(InversionContrato inv, string aviso)
    {
        Canal.Operativo.UltimaInversionId = inv.InversionId;
        ReferenciaSesion = $"Inversión de sesión disponible · referencia {FormatosOperativos.FormatearReferencia(inv.InversionId, FormatosOperativos.EstiloReferencia.IdentificadorCorto)}.";
        Canal.Operativo.UltimaEntidadSfnId = inv.EntidadSfnId;
        _normalizandoConsulta = true;
        try { InversionConsultaId = string.Empty; }
        finally { _normalizandoConsulta = false; }
        _cuotas.Clear();
        foreach (var c in inv.Cronograma)
        {
            _cuotas.Add(new FilaCuotaInversionTabla(
                c.NumeroCuota,
                c.FechaPago,
                c.DiasPeriodo,
                FormatosOperativos.FormatearDolares(c.RendimientoEstimado?.Centavos ?? 0)));
        }

        ActualizarCronogramaVisible();
        ResumenInversion = $"{EtiquetaTipo(inv.Tipo)} · {EtiquetaEstado(inv.Estado)} · Entidad {inv.CodigoEntidad} · " +
            (string.IsNullOrWhiteSpace(inv.Comprobante) ? $"Referencia {FormatosOperativos.FormatearReferencia(inv.InversionId, FormatosOperativos.EstiloReferencia.IdentificadorCorto)}" : $"Comprobante {inv.Comprobante}");
        DetallePlazo = $"Apertura {inv.Apertura} · Vencimiento {inv.Vencimiento} · {inv.PlazoDias} días · Base {inv.BaseDias}";
        MontoVisible = FormatosOperativos.FormatearDolares(inv.Monto?.Centavos ?? 0);
        TasaVisible = FormatosOperativos.FormatearPorcentaje(inv.Tasa?.Millonesimas ?? 0);
        RendimientoVisible = FormatosOperativos.FormatearDolares(inv.RendimientoProyectado?.Centavos ?? 0);
        PublicarAviso(TipoNotificacion.Exito, aviso);
    }

    private void LimpiarConsulta()
    {
        _cuotas.Clear();
        ResumenInversion = DetallePlazo = MontoVisible = TasaVisible = RendimientoVisible = string.Empty;
        ActualizarCronogramaVisible();
        BusquedaCronograma = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        EntidadInversionSeleccionada = null;
        ListadoEntidades.Limpiar();
        ListadoInversiones.Limpiar();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarInversionCommand, ReintentarConsultaCommand);
    }

    protected override void AlLiberar()
    {
        ListadoInversiones.FiltrosCambiados -= DesvincularConsulta;
        ListadoEntidades.Dispose();
        ListadoInversiones.Dispose();
        CancelarConsultaActiva(ConsultarInversionCommand, ReintentarConsultaCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        EntidadSfnId = MontoTexto = TasaTexto = FechaApertura = PlazoDiasTexto = FechaVencimiento =
            CuentaContableId = ResolucionId = SolicitudAprobacionId = TipoTransaccionId =
            Glosa = DocumentoSoporte = InversionConsultaId = string.Empty;
        TipoInversion = "PLAZO_FIJO";
        BaseDiasTexto = "360";
        PeriodicidadPago = "AL_VENCIMIENTO";
        CuentaContableSeleccionada = null;
        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        TipoTransaccionSeleccionado = TiposTransaccionDisponibles.FirstOrDefault();
        LimpiarConsulta();
        ReferenciaSesion = string.Empty;
    }
}
