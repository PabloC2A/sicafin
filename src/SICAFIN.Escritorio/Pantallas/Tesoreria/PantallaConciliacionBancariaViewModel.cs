using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Movimiento del extracto bancario preparado para envío por lote.</summary>
public sealed record FilaMovimientoBancoEntrada(
    string Tipo,
    string Fecha,
    long ValorCentavos,
    string ValorTexto,
    string Referencia,
    string TransaccionId)
{
    public string TipoMostrar => PantallaConciliacionBancariaViewModel.NombreTipo(Tipo);
}

/// <summary>Partida conciliatoria entre extracto bancario y libro mayor.</summary>
public sealed record FilaPartidaConciliatoriaTabla(
    string Tipo,
    string Fecha,
    string Valor,
    string Referencia,
    string Categoria,
    string Descripcion)
{
    public string TipoMostrar => PantallaConciliacionBancariaViewModel.NombreTipo(Tipo);
}

/// <summary>Registro de movimientos bancarios y conciliación bancaria mensual.</summary>
public sealed partial class PantallaConciliacionBancariaViewModel
    : PantallaEscrituraViewModel, IPantalla
{
    private readonly List<FilaPartidaConciliatoriaTabla> _partidas = [];

    public PantallaConciliacionBancariaViewModel(CanalServicio canal) : base(canal)
    {
        ListadoConciliaciones = new(canal, ListadoTesoreria.Conciliaciones, NotificarErrorSesion);
        ListadoCuentas = new(canal, ListadoTesoreria.Cuentas, NotificarErrorSesion);
        ListadoConciliaciones.FiltrosCambiados += DesvincularConsulta;
    }

    public ListadoTesoreriaViewModel ListadoConciliaciones { get; }
    public ListadoTesoreriaViewModel ListadoCuentas { get; }

    [ObservableProperty] public partial FilaTesoreriaLista? CuentaMovimientosSeleccionada { get; set; }
    [ObservableProperty] public partial FilaTesoreriaLista? CuentaConciliacionSeleccionada { get; set; }
    [ObservableProperty] public partial FilaTesoreriaLista? CuentaFiltro { get; set; }

    partial void OnCuentaMovimientosSeleccionadaChanged(FilaTesoreriaLista? value) =>
        CuentaInstMovimientosId = value?.Id ?? string.Empty;
    partial void OnCuentaConciliacionSeleccionadaChanged(FilaTesoreriaLista? value) =>
        CuentaInstConciliacionId = value?.Id ?? string.Empty;
    partial void OnCuentaFiltroChanged(FilaTesoreriaLista? value) => ListadoConciliaciones.FiltrarPorCuenta(value?.Id);

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        bool permitido = sesion.TieneCapacidad(CatalogoPermisos.ConciliarCuentaBancaria);
        ListadoConciliaciones.Autorizar(permitido);
        ListadoCuentas.Autorizar(permitido);
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) => RecargarListadosAsync(ct);

    [RelayCommand]
    private Task RecargarListadosAsync(CancellationToken cancellationToken) => Task.WhenAll(
        ListadoCuentas.CargarAsync(cancellationToken: cancellationToken),
        ListadoConciliaciones.CargarAsync(cancellationToken: cancellationToken));

    [RelayCommand]
    private async Task ConsultarFilaAsync(FilaTesoreriaLista? fila, CancellationToken cancellationToken)
    {
        if (fila is not null && !Ocupado)
        {
            ConciliacionConsultaId = fila.Id;
            await ConsultarConciliacionBancariaAsync(cancellationToken);
        }
    }

    private void DesvincularConsulta() => ConciliacionConsultaId = string.Empty;

    /// <inheritdoc />
    public string Titulo => "Movimientos y conciliación bancaria";

    /// <inheritdoc />
    public string Modulo => "Tesorería";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConciliarCuentaBancaria];


    public IReadOnlyList<string> TiposMovimiento { get; } = ["TRANSFERENCIA_ENTRANTE", "TRANSFERENCIA_SALIENTE", "DEPOSITO", "RETIRO", "NOTA_DEBITO", "NOTA_CREDITO"];

    public ObservableCollection<FilaMovimientoBancoEntrada> MovimientosEntrada { get; } = [];
    public PaginadorLista<FilaPartidaConciliatoriaTabla> PaginadorPartidas { get; } = new(8);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarResultadoConciliacion))]
    public partial int IndicePestana { get; set; }

    public bool MostrarResultadoConciliacion => IndicePestana > 0;
    [ObservableProperty] public partial FilaMovimientoBancoEntrada? MovimientoSeleccionado { get; set; }

    // --- Tab 0: Movimientos bancarios ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCuentaInstMovimientos))]
    public partial string CuentaInstMovimientosId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TipoMovimientoMostrar))]
    public partial string TipoMovimiento { get; set; } = "DEPOSITO";

    public IReadOnlyList<string> TiposMovimientoMostrar => TiposMovimiento.Select(NombreTipo).ToArray();

    public string TipoMovimientoMostrar
    {
        get => NombreTipo(TipoMovimiento);
        set => TipoMovimiento = TiposMovimiento.FirstOrDefault(t => NombreTipo(t) == value) ?? TipoMovimiento;
    }

    internal static string NombreTipo(string tipo) => tipo switch
    {
        "TRANSFERENCIA_ENTRANTE" => "Transferencia entrante",
        "TRANSFERENCIA_SALIENTE" => "Transferencia saliente",
        "DEPOSITO" => "Depósito",
        "RETIRO" => "Retiro",
        "NOTA_DEBITO" => "Nota de débito",
        "NOTA_CREDITO" => "Nota de crédito",
        _ => tipo.Replace('_', ' '),
    };
    [ObservableProperty] public partial string FechaMovimiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorMovimientoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReferenciaMovimiento { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTransaccionMovimiento))]
    public partial string TransaccionMovimientoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenMovimientos { get; private set; } = string.Empty;

    // --- Tab 1: Conciliar y consultar ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCuentaInstConciliacion))]
    public partial string CuentaInstConciliacionId { get; set; } = string.Empty;

    [ObservableProperty] public partial string PeriodoConciliacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string SaldoEstadoCuentaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConciliacionConsultaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenConciliacion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string EstadoConciliacionMostrar { get; private set; } = string.Empty;
    [ObservableProperty] public partial string SaldoEstadoMostrar { get; private set; } = string.Empty;
    [ObservableProperty] public partial string SaldoLibrosMostrar { get; private set; } = string.Empty;
    [ObservableProperty] public partial string DiferenciaMostrar { get; private set; } = string.Empty;

    public string ResumenCuentaInstMovimientos => string.IsNullOrWhiteSpace(CuentaInstMovimientosId)
        ? "Sin cuenta bancaria institucional vinculada. Usa Precargar desde sesión o consulta/registra una cuenta en Entidades y cuentas."
        : "Cuenta bancaria institucional vinculada a la sesión.";

    public string ResumenTransaccionMovimiento => string.IsNullOrWhiteSpace(TransaccionMovimientoId)
        ? "Sin transacción de caja/tesorería vinculada (opcional)."
        : "Transacción vinculada.";

    public string ResumenCuentaInstConciliacion => string.IsNullOrWhiteSpace(CuentaInstConciliacionId)
        ? "Sin cuenta institucional vinculada. Usa Precargar desde sesión o selecciona una cuenta en Entidades y cuentas."
        : "Cuenta institucional vinculada a la sesión.";

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimaCuentaInstitucionalId is { Length: > 0 } cuentaId)
        {
            CuentaInstMovimientosId = cuentaId;
            CuentaInstConciliacionId = cuentaId;
        }

        if (Canal.Operativo.UltimaConciliacionId is { Length: > 0 } concId)
        {
            ConciliacionConsultaId = concId;
        }
    }

    [RelayCommand]
    private void AgregarMovimientoBanco()
    {
        if (!FormatosOperativos.TryParseFechaIso(FechaMovimiento, out var fecha)
            || !FormatosOperativos.TryParseCentavos(ValorMovimientoTexto, out var valor)
            || !FormatosOperativos.TryParseUuidOpcional(TransaccionMovimientoId, out var txId)
            || string.IsNullOrWhiteSpace(ReferenciaMovimiento))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese fecha (DD/MM/AAAA), monto positivo en USD, referencia y identificador de transacción opcional válido.");
            return;
        }

        MovimientosEntrada.Add(new FilaMovimientoBancoEntrada(
            string.IsNullOrWhiteSpace(TipoMovimiento) ? "CREDITO" : TipoMovimiento,
            fecha,
            valor,
            FormatosOperativos.FormatearDolares(valor),
            ReferenciaMovimiento.Trim(),
            txId));
        ValorMovimientoTexto = ReferenciaMovimiento = TransaccionMovimientoId = string.Empty;
    }

    [RelayCommand]
    private void QuitarMovimientoBanco()
    {
        if (MovimientoSeleccionado is { } m)
        {
            MovimientosEntrada.Remove(m);
            MovimientoSeleccionado = null;
        }
    }

    [RelayCommand]
    private async Task RegistrarMovimientosBancariosAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var cuentaTexto = string.IsNullOrWhiteSpace(CuentaInstMovimientosId)
            ? Canal.Operativo.UltimaCuentaInstitucionalId
            : CuentaInstMovimientosId;
        if (!FormatosOperativos.TryParseUuid(cuentaTexto, out var cuentaInstId) || MovimientosEntrada.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador válido de cuenta institucional y al menos un movimiento bancario.");
            return;
        }

        var solicitud = new RegistrarMovimientosBancariosSolicitud
        {
            CuentaInstId = cuentaInstId.ToString("D"),
        };
        solicitud.Movimientos.AddRange(MovimientosEntrada.Select(static m => new MovimientoBancarioEntradaContrato
        {
            Tipo = m.Tipo,
            Fecha = m.Fecha,
            Valor = new Dinero { Centavos = m.ValorCentavos },
            Referencia = m.Referencia,
            TransaccionId = m.TransaccionId,
        }));

        await EjecutarEscrituraAsync(
            "D9.RegistrarMovimientosBancarios",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .RegistrarMovimientosBancariosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Lote is not null ? null : r.Error ?? new Error { Mensaje = "No se pudieron registrar los movimientos bancarios." },
            r =>
            {
                var l = r.Lote!;
                Canal.Operativo.UltimaCuentaInstitucionalId = l.CuentaInstId;
                CuentaInstConciliacionId = l.CuentaInstId;
                ResumenMovimientos = $"Movimientos registrados: {l.Movimientos.Count}";
                PublicarAviso(TipoNotificacion.Exito, $"Se registraron {l.Movimientos.Count} movimientos bancarios.");
            },
            ct);
    }

    [RelayCommand]
    private async Task ConciliarCuentaBancariaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var cuentaTexto = string.IsNullOrWhiteSpace(CuentaInstConciliacionId)
            ? Canal.Operativo.UltimaCuentaInstitucionalId
            : CuentaInstConciliacionId;
        var periodoTexto = PeriodoConciliacion.Trim();
        if (!FormatosOperativos.TryParseUuid(cuentaTexto, out var cuentaInstId)
            || !DateOnly.TryParseExact(periodoTexto + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            || !FormatosOperativos.TryParseCentavos(SaldoEstadoCuentaTexto, out var saldoCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador de cuenta institucional, período YYYY-MM y saldo del estado de cuenta en USD.");
            return;
        }

        var solicitud = new ConciliarCuentaBancariaSolicitud
        {
            CuentaInstId = cuentaInstId.ToString("D"),
            Periodo = periodoTexto,
            SaldoEstadoCuenta = new Dinero { Centavos = saldoCentavos },
        };

        await EjecutarEscrituraAsync(
            "D9.ConciliarCuentaBancaria",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .ConciliarCuentaBancariaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Conciliacion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo ejecutar la conciliación bancaria." },
            r =>
            {
                CargarConciliacion(r.Conciliacion!, "Conciliación bancaria ejecutada.");
                _ = ListadoConciliaciones.CargarAsync();
            },
            ct);
    }

    [RelayCommand]
    private async Task ConsultarConciliacionBancariaAsync(CancellationToken ct)
    {
        var concTexto = string.IsNullOrWhiteSpace(ConciliacionConsultaId)
            ? Canal.Operativo.UltimaConciliacionId
            : ConciliacionConsultaId;
        if (!FormatosOperativos.TryParseUuid(concTexto, out var conciliacionId))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione una conciliación del listado.");
            return;
        }

        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .ConsultarConciliacionBancariaAsync(
                        new ConsultarConciliacionBancariaSolicitud { ConciliacionId = conciliacionId.ToString("D") },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Conciliacion is not null,
            static r => r.Error,
            r => CargarConciliacion(r.Conciliacion!, "Conciliación bancaria consultada."),
            LimpiarConciliacion,
            () => _partidas.Count > 0,
            "No se pudo consultar la conciliación bancaria.",
            ct);
    }

    private bool _cargandoConciliacion;

    public bool MostrarReintentoConsulta => !Ocupado && !PuedeMostrarEstadoVacioConsulta;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(PuedeMostrarEstadoVacioConsulta) or nameof(Ocupado))
        {
            OnPropertyChanged(nameof(MostrarReintentoConsulta));
        }
    }

    partial void OnConciliacionConsultaIdChanged(string value)
    {
        if (_cargandoConciliacion)
        {
            return;
        }

        CancelarConsultaActiva(ConsultarConciliacionBancariaCommand);
        LimpiarConciliacion();
    }
    private void CargarConciliacion(ConciliacionBancariaContrato c, string aviso)
    {
        Canal.Operativo.UltimaConciliacionId = c.ConciliacionId;
        Canal.Operativo.UltimaCuentaInstitucionalId = c.CuentaInstId;
        _cargandoConciliacion = true;
        try
        {
            ConciliacionConsultaId = c.ConciliacionId;
        }
        finally
        {
            _cargandoConciliacion = false;
        }
        _partidas.Clear();
        foreach (var p in c.Partidas)
        {
            _partidas.Add(new FilaPartidaConciliatoriaTabla(
                p.Tipo,
                p.Fecha,
                FormatosOperativos.FormatearDolares(p.Valor?.Centavos ?? 0),
                p.Referencia,
                p.Categoria,
                p.Descripcion));
        }

        PaginadorPartidas.RefrescarFuente(_partidas);
        SaldoEstadoMostrar = FormatosOperativos.FormatearDolares(c.SaldoEstadoCuenta?.Centavos ?? 0);
        SaldoLibrosMostrar = FormatosOperativos.FormatearDolares(c.SaldoLibros?.Centavos ?? 0);
        DiferenciaMostrar = FormatosOperativos.FormatearDolares(c.Diferencia?.Centavos ?? 0);
        EstadoConciliacionMostrar = $"Período {c.Periodo} · Cuadrada: {(c.EstaCuadrada ? "Sí" : "No")}";
        ResumenConciliacion =
            $"Período {c.Periodo} · Cuadrada: {(c.EstaCuadrada ? "Sí" : "No")}\n" +
            $"Saldo estado cuenta: {FormatosOperativos.FormatearDolares(c.SaldoEstadoCuenta?.Centavos ?? 0)} · " +
            $"Saldo libros: {FormatosOperativos.FormatearDolares(c.SaldoLibros?.Centavos ?? 0)} · " +
            $"Diferencia: {FormatosOperativos.FormatearDolares(c.Diferencia?.Centavos ?? 0)}";
        PublicarAviso(c.EstaCuadrada ? TipoNotificacion.Exito : TipoNotificacion.Advertencia, aviso);
    }

    private void LimpiarConciliacion()
    {
        _partidas.Clear();
        ResumenConciliacion = string.Empty;
        EstadoConciliacionMostrar = string.Empty;
        SaldoEstadoMostrar = SaldoLibrosMostrar = DiferenciaMostrar = string.Empty;
        PaginadorPartidas.RefrescarFuente(_partidas);
    }

    internal void AlDesmontarVista()
    {
        ListadoCuentas.Cancelar();
        ListadoConciliaciones.Cancelar();
        CancelarConsultaActiva(ConsultarConciliacionBancariaCommand);
    }

    protected override void AlCambiarUsuario()
    {
        CuentaMovimientosSeleccionada = CuentaConciliacionSeleccionada = CuentaFiltro = null;
        ListadoCuentas.Limpiar();
        ListadoConciliaciones.Limpiar();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarConciliacionBancariaCommand);
    }

    protected override void AlLiberar()
    {
        ListadoConciliaciones.FiltrosCambiados -= DesvincularConsulta;
        ListadoConciliaciones.Dispose();
        ListadoCuentas.Dispose();
        CancelarConsultaActiva(ConsultarConciliacionBancariaCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CuentaInstMovimientosId = FechaMovimiento = ValorMovimientoTexto = ReferenciaMovimiento =
            TransaccionMovimientoId = ResumenMovimientos = CuentaInstConciliacionId = PeriodoConciliacion =
            SaldoEstadoCuentaTexto = ConciliacionConsultaId = string.Empty;
        TipoMovimiento = "DEPOSITO";
        MovimientoSeleccionado = null;
        MovimientosEntrada.Clear();
        LimpiarConciliacion();
    }
}
