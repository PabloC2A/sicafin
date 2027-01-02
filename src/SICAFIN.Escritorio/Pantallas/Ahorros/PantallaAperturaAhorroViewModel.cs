using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record OfertaApertura(string ProductoId, string VersionId, string Descripcion)
{
    public override string ToString() => Descripcion;
}

/// <summary>Formulario modal para abrir una cuenta de ahorro a la vista.</summary>
public sealed record FormularioAbrirCuentaAhorro(PantallaAperturaAhorroViewModel Pantalla);

/// <summary>Destino de una cuenta del padrón.</summary>
public enum DestinoCuentaAhorro { Operaciones, Bloqueos }

/// <summary>Cuenta consultada en el padrón.</summary>
public sealed record FilaCuentaAhorroPadron(
    string CuentaAhorroId, string NumeroCuenta, string SocioId, string TitularNombre,
    string ProductoNombre, string SaldoDisponible, string Estado, string FechaApertura)
{
    public string EstadoVisible => Estado switch
    {
        "ACTIVA" => "Activa",
        "INACTIVA" => "Inactiva",
        "BLOQUEADA" => "Bloqueada",
        "CANCELADA" => "Cancelada",
        _ => "Sin estado",
    };
    public string TipoEstado => Estado switch
    {
        "ACTIVA" => "activa",
        "BLOQUEADA" => "pendiente",
        _ => "inactiva",
    };
}

public sealed record EstadoCuentaAhorroFiltro(string Codigo, string Etiqueta);

/// <summary>Apertura de cuentas de ahorro a la vista para socios activos.</summary>
public sealed partial class PantallaAperturaAhorroViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla, IPaginable
{
    private readonly DebouncerConsulta _debounceListado = new(canal.Reloj);
    private int _revisionListado;
    private CancellationTokenSource _cicloListado = new();
    private CancellationTokenSource? _consultaListado;
    private string? _ultimaBusquedaListado;
    private string? _textoSocioConfirmado;

    internal Action<DestinoCuentaAhorro, FilaCuentaAhorroPadron>? SolicitarNavegacion { get; set; }
    public IReadOnlyList<EstadoCuentaAhorroFiltro> Estados { get; } =
        [new("", "Todas"), new("ACTIVA", "Activa"), new("INACTIVA", "Inactiva"), new("BLOQUEADA", "Bloqueada"), new("CANCELADA", "Cancelada")];
    /// <summary>Indica que hay una consulta del listado de cuentas en curso.</summary>
    [ObservableProperty] public partial bool CargandoListado { get; private set; }

    [ObservableProperty] public partial string Busqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial EstadoCuentaAhorroFiltro? EstadoFiltro { get; set; } = new("", "Todas");
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditar))]
    public partial bool PuedeAbrirCuenta { get; private set; } = false;
    public override bool PuedeEditar => base.PuedeEditar && PuedeAbrirCuenta;
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        base.AplicarSesion(sesion);
        PuedeAbrirCuenta = sesion.TieneCapacidad(CatalogoPermisos.AbrirCuentaDeAhorro);
    }

    public SICAFIN.Escritorio.Controles.BuscadorSocioPredictivoViewModel BuscadorSocio
    {
        get
        {
            if (_buscadorSocio is null)
            {
                _buscadorSocio = new(Canal, SeleccionarSocioAsync, _ => Task.CompletedTask);
                _buscadorSocio.PropertyChanged += AlEditarBusquedaSocio;
            }
            return _buscadorSocio;
        }
    }

    private void AlEditarBusquedaSocio(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuscadorSocio.Texto) && BuscadorSocio.Texto != _textoSocioConfirmado)
        {
            SocioEncontrado = null;
            SocioId = string.Empty;
            _textoSocioConfirmado = null;
        }
    }
    private SICAFIN.Escritorio.Controles.BuscadorSocioPredictivoViewModel? _buscadorSocio;
    private Task SeleccionarSocioAsync(SICAFIN.Escritorio.Controles.OpcionBusquedaSocio opcion)
    {
        if (string.Equals(opcion.Estado, "ACTIVO", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(opcion.SocioId))
        {
            _textoSocioConfirmado = opcion.Identificacion;
            BuscadorSocio.Texto = opcion.Identificacion;
            SocioId = opcion.SocioId;
            Canal.Operativo.UltimoSocioId = opcion.SocioId;
            SocioEncontrado = new SocioRapidoEncontrado(opcion.PersonaId, opcion.NombreCompleto, opcion.Identificacion,
                string.Empty, opcion.SocioId, opcion.NumeroSocio, opcion.Estado);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public string Titulo => "Apertura de cuenta de ahorro";

    /// <inheritdoc />
    public string Modulo => "Ahorros";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AbrirCuentaDeAhorro];


    /// <summary>Paginador local de cuentas abiertas en esta sesión (8 filas por hoja).</summary>
    public PaginadorLista<FilaCuentaAhorroPadron> PaginadorCuentas { get; } = new(8);

    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;
    [ObservableProperty] public partial string TipoIdentificacionBusqueda { get; set; } = "Cédula";
    [ObservableProperty] public partial string IdentificacionBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura), nameof(ResumenSocioSeleccionado))]
    public partial SocioRapidoEncontrado? SocioEncontrado { get; private set; }
    [ObservableProperty] public partial string AvisoBusquedaSocio { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura), nameof(ResumenSocioSeleccionado))]
    public partial string SocioId { get; set; } = string.Empty;

    [ObservableProperty] public partial IReadOnlyList<OfertaApertura> Ofertas { get; private set; } = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura))]
    public partial OfertaApertura? OfertaSeleccionada { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura))]
    public partial string DepositoInicialTexto { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPrevioApertura), nameof(ResumenTurnoApertura))]
    public partial string TurnoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaCuentaAhorroPadron? CuentaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResumenApertura { get; private set; } = string.Empty;

    /// <summary>Resumen legible del socio titular seleccionado.</summary>
    public string ResumenSocioSeleccionado => SocioEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(SocioId)
            ? "Socio seleccionado desde la sesión."
            : string.Empty;

    /// <summary>Resumen legible del turno operativo para depósito inicial.</summary>
    public string ResumenTurnoApertura => !string.IsNullOrWhiteSpace(TurnoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si no registra depósito inicial, no requiere turno abierto.";

    /// <summary>Vista previa legible de la apertura antes de confirmar.</summary>
    public string ResumenPrevioApertura
    {
        get
        {
            var titular = SocioEncontrado is { } s
                ? $"{s.NombreCompleto} ({s.Identificacion})"
                : "Titular sin seleccionar";
            var deposito = FormatosOperativos.TryParseCentavos(DepositoInicialTexto, out var centavos, permitirCero: true)
                ? FormatosOperativos.FormatearDolares(centavos)
                : FormatosOperativos.FormatearDolares(0);
            var caja = string.IsNullOrWhiteSpace(TurnoId) ? "Sin turno indicado" : "Turno vinculado";
            return $"Titular: {titular} · {OfertaSeleccionada?.Descripcion ?? "Seleccione un producto"} · Depósito inicial: {deposito} · {caja}";
        }
    }

    partial void OnCuentaSeleccionadaChanged(FilaCuentaAhorroPadron? value)
    {
        if (value is not null)
        {
            Canal.Operativo.UltimaCuentaAhorroId = value.CuentaAhorroId;
            Canal.Operativo.UltimoNumeroCuenta = value.NumeroCuenta;
        }
    }

    internal void AplicarCuentaDesdeBusqueda(FilaCuentaAhorroPadron cuenta)
    {
        EstadoFiltro = Estados[0];
        Busqueda = cuenta.NumeroCuenta;
        CuentaSeleccionada = cuenta;
    }

    [ObservableProperty] public partial int PaginaActual { get; private set; } = 1;
    [ObservableProperty] public partial int TotalRegistros { get; private set; }
    public int TotalPaginas => Math.Max(1, (int)((TotalRegistros + 7L) / 8));
    public int MostrandoDesde => TotalRegistros == 0 || PaginadorCuentas.Vacio ? 0 : Math.Min(((PaginaActual - 1) * 8) + 1, TotalRegistros);
    public int MostrandoHasta => TotalRegistros == 0 || PaginadorCuentas.Vacio ? 0 : Math.Min(MostrandoDesde + PaginadorCuentas.Elementos.Count - 1, TotalRegistros);
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }
    System.Windows.Input.ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorCommand;
    System.Windows.Input.ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguienteCommand;
    System.Windows.Input.ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;
    [RelayCommand] private Task PaginaAnterior(CancellationToken ct) => PaginaActual > 1 ? ConsultarListadoAsync(PaginaActual - 1, ct) : Task.CompletedTask;
    [RelayCommand] private Task PaginaSiguiente(CancellationToken ct) => PaginaActual < TotalPaginas ? ConsultarListadoAsync(PaginaActual + 1, ct) : Task.CompletedTask;
    [RelayCommand] private Task IrAPagina(int pagina, CancellationToken ct) => pagina >= 1 && pagina <= TotalPaginas ? ConsultarListadoAsync(pagina, ct) : Task.CompletedTask;

    partial void OnBusquedaChanged(string value)
    {
        CancelarListado();
        _debounceListado.Programar(ConsultarListadoPorDebounceAsync);
    }

    partial void OnEstadoFiltroChanged(EstadoCuentaAhorroFiltro? value) => CancelarListado();

    private Task ConsultarListadoPorDebounceAsync() =>
        string.Equals(Busqueda.Trim(), _ultimaBusquedaListado, StringComparison.Ordinal)
            ? Task.CompletedTask
            : ConsultarListadoAsync(1, _cicloListado.Token);

    internal void CancelarListado()
    {
        _debounceListado.Cancelar();
        ++_revisionListado;
        _consultaListado?.Cancel();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) => ConsultarListadoAsync(1, ct);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarListadoAsync(CancellationToken ct)
    {
        _debounceListado.Cancelar();
        return ConsultarListadoAsync(1, ct);
    }

    [RelayCommand]
    private Task LimpiarListadoAsync(CancellationToken ct)
    {
        Busqueda = string.Empty;
        EstadoFiltro = Estados[0];
        return ConsultarListadoAsync(1, ct);
    }

    [RelayCommand]
    private Task PaginaListadoAsync(int pagina, CancellationToken ct) => pagina > 0 ? ConsultarListadoAsync(pagina, ct) : Task.CompletedTask;

    private async Task ConsultarListadoAsync(int pagina, CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        _debounceListado.Cancelar();
        _consultaListado?.Cancel();
        _ultimaBusquedaListado = Busqueda.Trim();
        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaListado = consulta;
        var revision = ++_revisionListado;
        CargandoListado = true;
        try
        {
            var paginaEfectiva = pagina;
            var respuesta = await SolicitarPaginaAsync(paginaEfectiva);
            if (revision != _revisionListado || consulta.IsCancellationRequested)
            {
                return;
            }

            if (respuesta.Exito && respuesta.Cuentas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                var totalSeguro = (int)Math.Clamp(respuesta.TotalRegistros, 0L, int.MaxValue);
                paginaEfectiva = Math.Max(1, (int)((totalSeguro + 7L) / 8));
                respuesta = await SolicitarPaginaAsync(paginaEfectiva);
                if (revision != _revisionListado || consulta.IsCancellationRequested)
                {
                    return;
                }
            }

            if (!respuesta.Exito)
            {
                PublicarAviso(TipoNotificacion.Error, respuesta.Error?.Mensaje ?? "No se pudieron consultar las cuentas.");
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }
            TotalRegistros = (int)Math.Clamp(respuesta.TotalRegistros, 0L, int.MaxValue);
            PaginaActual = TotalRegistros == 0 ? 1 : Math.Clamp(paginaEfectiva, 1, TotalPaginas);
            PaginadorCuentas.RefrescarFuente(respuesta.Cuentas.Select(c => new FilaCuentaAhorroPadron(
                c.CuentaAhorroId, c.NumeroCuenta, c.SocioId, c.TitularNombre, c.ProductoNombre,
                FormatosOperativos.FormatearDolares(c.SaldoDisponibleCentavos), c.Estado, c.FechaApertura)));
            OnPropertyChanged(nameof(TotalPaginas));
            OnPropertyChanged(nameof(MostrandoDesde));
            OnPropertyChanged(nameof(MostrandoHasta));
            OnPropertyChanged(nameof(NumerosPagina));
        }
        catch (OperationCanceledException) when (consulta.IsCancellationRequested) { }
        catch (InvalidOperationException) when (Canal.SesionBloqueada) { }
        catch (ObjectDisposedException)
        {
            if (revision == _revisionListado)
            {
                PublicarAviso(TipoNotificacion.Error, "La conexión ya no está disponible.");
            }
        }
        catch (RpcException) when (consulta.IsCancellationRequested) { }
        catch (RpcException ex)
        {
            if (revision == _revisionListado)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudieron consultar las cuentas.");
                NotificarErrorSesion(ex.Trailers.GetValue("codigo-error"));
            }
        }
        finally
        {
            if (ReferenceEquals(_consultaListado, consulta))
            {
                _consultaListado = null;
                CargandoListado = false;
            }
        }

        async Task<ListarCuentasAhorroRespuesta> SolicitarPaginaAsync(int paginaSolicitada)
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>().ListarCuentasAhorroAsync(
                new ListarCuentasAhorroSolicitud
                {
                    Busqueda = Busqueda.Trim(),
                    Estado = EstadoFiltro?.Codigo ?? string.Empty,
                    Pagina = paginaSolicitada,
                    TamanoPagina = 8
                }, deadline: Plazo(), cancellationToken: consulta.Token);
            return await llamada.ResponseAsync;
        }
    }

    [RelayCommand]
    private void AbrirOperaciones(FilaCuentaAhorroPadron? fila)
    {
        if (fila is not null)
        {
            SolicitarNavegacion?.Invoke(DestinoCuentaAhorro.Operaciones, fila);
        }
    }

    [RelayCommand]
    private void AbrirBloqueos(FilaCuentaAhorroPadron? fila)
    {
        if (fila is not null)
        {
            SolicitarNavegacion?.Invoke(DestinoCuentaAhorro.Bloqueos, fila);
        }
    }

    [RelayCommand]
    private async Task AbrirFormularioAperturaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        PrecargarDesdeSesion();
        OfertaSeleccionada = null;
        Ofertas = [];
        AbrirModalFlotante(new FormularioAbrirCuentaAhorro(this), 640);
        try
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                .ListarOfertasAhorroAsync(new ListarOfertasAhorroSolicitud(), deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            ct.ThrowIfCancellationRequested();
            if (respuesta.Error is { } error)
            {
                PublicarAviso(TipoNotificacion.Error, error.Mensaje, error.Codigo);
                NotificarErrorSesion(error.Codigo);
                return;
            }

            Ofertas = respuesta.Ofertas.Select(o => new OfertaApertura(o.ProductoId, o.VersionProductoId,
                $"{o.Codigo} · {o.Nombre} · saldo mínimo {FormatosOperativos.FormatearDolares(o.SaldoMinimoCentavos)}" +
                (o.Retirable ? string.Empty : " · sin retiro a la vista"))).ToArray();
            if (Ofertas.Count == 1)
            {
                OfertaSeleccionada = Ofertas[0];
            }
            else if (Ofertas.Count == 0)
            {
                PublicarAviso(TipoNotificacion.Error, "No hay productos de ahorro en oferta para la fecha operativa.");
            }
        }
        catch (RpcException) when (ct.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (RpcException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo consultar las ofertas. Vuelva a abrir el formulario.");
        }
    }

    [RelayCommand]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            TipoIdentificacionBusqueda,
            IdentificacionBusqueda,
            Plazo(),
            ct);
        SocioEncontrado = socio;
        AvisoBusquedaSocio = aviso ?? string.Empty;
        if (socio is not null)
        {
            if (socio.EsSocio)
            {
                SocioId = socio.SocioId!;
                Canal.Operativo.UltimoSocioId = socio.SocioId!;
            }
            else
            {
                AvisoBusquedaSocio = "La persona encontrada aún no está admitida como socio. Registre primero su admisión.";
            }
        }

        OnPropertyChanged(nameof(ResumenPrevioApertura));
    }

    [RelayCommand]
    private void FijarDepositoInicial(string? monto)
    {
        if (!string.IsNullOrWhiteSpace(monto))
        {
            DepositoInicialTexto = monto;
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimoSocioId))
        {
            SocioId = Canal.Operativo.UltimoSocioId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoId = Canal.Operativo.TurnoActivoId;
        }
    }

    [RelayCommand]
    private Task AbrirCuentaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        var socioTexto = SocioId;
        var turnoTexto = string.IsNullOrWhiteSpace(TurnoId) ? Canal.Operativo.TurnoActivoId : TurnoId;
        if (!FormatosOperativos.TryParseUuid(socioTexto, out var socio)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del socio y, si aplica, del turno de caja.");
            return Task.CompletedTask;
        }

        if (OfertaSeleccionada is not { } oferta)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione un producto de ahorro vigente.");
            return Task.CompletedTask;
        }

        var solicitud = new AbrirCuentaDeAhorroSolicitud
        {
            SocioId = socio.ToString("D"),
            ProductoId = oferta.ProductoId,
            VersionEsperadaId = oferta.VersionId,
            TurnoId = turnoId,
            DocumentoSoporte = DocumentoSoporte.Trim(),
        };
        if (!string.IsNullOrWhiteSpace(DepositoInicialTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(DepositoInicialTexto, out var depositoCentavos, permitirCero: true))
            {
                PublicarAviso(TipoNotificacion.Error, "El depósito inicial debe ser un monto válido en dólares.");
                return Task.CompletedTask;
            }

            solicitud.DepositoInicialCentavos = depositoCentavos;
        }

        return EjecutarEscrituraAsync(
            "D3.AbrirCuentaDeAhorro",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .AbrirCuentaDeAhorroAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Cuenta is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo abrir la cuenta de ahorro." },
            r =>
            {
                var c = r.Cuenta!;
                Canal.Operativo.UltimoSocioId = c.SocioId;
                Canal.Operativo.UltimaCuentaAhorroId = c.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = c.NumeroCuenta;
                _ = ConsultarListadoAsync(PaginaActual, _cicloListado.Token);
                var detalleDeposito = r.DepositoInicial is { } dep
                    ? $" · Depósito inicial {FormatosOperativos.FormatearDolares(dep.MontoCentavos)} (Comp. {dep.Comprobante})"
                        + (dep.RequiereFormularioLicitud ? " · Requiere formulario de licitud" : string.Empty)
                    : string.Empty;
                ResumenApertura = $"Cuenta {c.NumeroCuenta} ({c.Estado}) · Saldo {FormatosOperativos.FormatearDolares(c.SaldoDisponibleCentavos)}{detalleDeposito}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, r.YaExistia
                    ? $"El socio ya registraba la cuenta {c.NumeroCuenta}."
                    : $"Cuenta de ahorro {c.NumeroCuenta} abierta.");
            },
            ct);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        _debounceListado.Cancelar();
        CancelarListado();
    }

    protected override void AlLiberar()
    {
        _cicloListado.Cancel();
        _cicloListado.Dispose();
        _debounceListado.Dispose();
        ++_revisionListado;
        _consultaListado?.Cancel();
        if (_buscadorSocio is not null)
        {
            _buscadorSocio.PropertyChanged -= AlEditarBusquedaSocio;
        }

        CancelarConsultaActiva(AbrirFormularioAperturaCommand);
        CancelarConsultaActiva(BuscarSocioCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        SocioEncontrado = null;
        AvisoBusquedaSocio = IdentificacionBusqueda = string.Empty;
        TipoIdentificacionBusqueda = "Cédula";
        OfertaSeleccionada = null;
        Ofertas = [];
        SocioId = DepositoInicialTexto = TurnoId = DocumentoSoporte = ResumenApertura = string.Empty;
        CuentaSeleccionada = null;
        _debounceListado.Cancelar();
        _ultimaBusquedaListado = null;
        ++_revisionListado;
        _consultaListado?.Cancel();
        PaginadorCuentas.RefrescarFuente(Array.Empty<FilaCuentaAhorroPadron>());
    }
}
