using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public enum ListadoTesoreria
{
    Entidades,
    Cuentas,
    Ordenes,
    Conciliaciones,
    Inversiones,
}

public sealed record OpcionListadoTesoreria(string Codigo, string Etiqueta);

public sealed record FilaTesoreriaLista(FilaListadoTesoreriaContrato Datos) : IOpcionEtiqueta
{
    public string Id => Datos.Id;
    public string Referencia => Guid.TryParse(Datos.Referencia, out _)
        ? $"Ref. {FormatosOperativos.ReferenciaCortaUuid(Datos.Referencia)}" : Datos.Referencia;
    public string Nombre => Datos.Nombre;
    public string Etiqueta => $"{Referencia} · {Nombre}";
    public string Fecha => Datos.Fecha;
    public string Periodo => Datos.Periodo;
    public string Monto => FormatosOperativos.FormatearDolares(Datos.MontoCentavos);
    public string TipoVisible => Datos.Tipo switch
    {
        "BANCO" => "Banco",
        "COOPERATIVA" => "Cooperativa",
        "MUTUALISTA" => "Mutualista",
        "AHORROS" => "Ahorros",
        "ORDEN_INGRESO" => "Ingreso",
        "ORDEN_PAGO" => "Pago",
        "PLAZO_FIJO" => "Plazo fijo",
        "CUENTA_AHORRO" => "Cuenta de ahorro",
        _ => "—",
    };
    public string EstadoVisible => Datos.Estado switch
    {
        "REGISTRADA" => "Registrada",
        "V" or "VIGENTE" => "Vigente",
        "R" => "Revertida",
        "PENDIENTE" => "Pendiente de revisión",
        "REVISADA" => "Revisada",
        "VENCIDA" => "Vencida",
        "RENOVADA" => "Renovada",
        "CANCELADA" => "Cancelada",
        _ => "—",
    };
}

public sealed partial class ListadoTesoreriaViewModel(
    CanalServicio canal, ListadoTesoreria listado, Action<string?> notificarErrorSesion) : ObservableObject, IPaginable, IDisposable
{
    private const int TamanoPagina = 8;
    private readonly DebouncerConsulta _busquedaDiferida = new(canal.Reloj);
    private CancellationTokenSource? _consulta;
    private bool _permitido;
    private bool _liberado;
    private string _entidad = string.Empty;
    private string _cuenta = string.Empty;

    public IReadOnlyList<OpcionListadoTesoreria> Estados { get; } = listado switch
    {
        ListadoTesoreria.Entidades or ListadoTesoreria.Cuentas => [new("", "Todos"), new("REGISTRADA", "Registrada")],
        ListadoTesoreria.Ordenes => [new("", "Todos"), new("V", "Vigente"), new("R", "Revertida")],
        ListadoTesoreria.Conciliaciones => [new("", "Todos"), new("PENDIENTE", "Pendiente de revisión"), new("REVISADA", "Revisada")],
        _ => [new("", "Todos"), new("VIGENTE", "Vigente"), new("VENCIDA", "Vencida"),
            new("RENOVADA", "Renovada"), new("CANCELADA", "Cancelada")],
    };

    [ObservableProperty] public partial IReadOnlyList<OpcionListadoTesoreria> Tipos { get; private set; } = [];
    [ObservableProperty] public partial string Busqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string Periodo { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionListadoTesoreria? EstadoSeleccionado { get; set; } = new("", "Todos");
    [ObservableProperty] public partial OpcionListadoTesoreria? TipoSeleccionado { get; set; }
    [ObservableProperty] public partial IReadOnlyList<FilaTesoreriaLista> Filas { get; private set; } = [];
    [ObservableProperty] public partial bool Cargando { get; private set; }
    [ObservableProperty] public partial string Error { get; private set; } = string.Empty;
    [ObservableProperty] public partial int PaginaActual { get; private set; } = 1;
    [ObservableProperty] public partial int TotalRegistros { get; private set; }

    public bool HayFilas => Filas.Count > 0;
    public bool SinFilas => !Cargando && !HayFilas && !HayError;
    public bool HayError => !string.IsNullOrEmpty(Error);
    public int TotalPaginas => Math.Max(1, (int)((TotalRegistros + (long)TamanoPagina - 1) / TamanoPagina));
    public int MostrandoDesde => HayFilas ? (PaginaActual - 1) * TamanoPagina + 1 : 0;
    public int MostrandoHasta => HayFilas ? MostrandoDesde + Filas.Count - 1 : 0;
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            int fin = Math.Min(TotalPaginas, Math.Max(5, PaginaActual + 2));
            int inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    ICommand IPaginable.PaginaAnteriorCommand => AnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => SiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;
    private bool PuedeAnterior() => !Cargando && PaginaActual > 1;
    private bool PuedeSiguiente() => !Cargando && PaginaActual < TotalPaginas;

    internal event Action? FiltrosCambiados;

    internal void Autorizar(bool permitido)
    {
        _permitido = permitido;
        if (!permitido)
        {
            Limpiar();
        }
    }

    internal void AutorizarOrdenes(bool ingreso, bool pago)
    {
        List<OpcionListadoTesoreria> tipos = [new("", "Todos")];
        if (ingreso)
        {
            tipos.Add(new("ORDEN_INGRESO", "Ingreso"));
        }

        if (pago)
        {
            tipos.Add(new("ORDEN_PAGO", "Pago"));
        }

        Autorizar(false);
        Tipos = tipos;
        TipoSeleccionado = tipos[0];
        Autorizar(ingreso || pago);
    }

    internal void FiltrarPorEntidad(string? id)
    {
        _entidad = id ?? string.Empty;
        ProgramarBusqueda();
    }

    internal void FiltrarPorCuenta(string? id)
    {
        _cuenta = id ?? string.Empty;
        ProgramarBusqueda();
    }

    partial void OnBusquedaChanged(string value) => ProgramarBusqueda();
    partial void OnPeriodoChanged(string value) => ProgramarBusqueda();
    partial void OnEstadoSeleccionadoChanged(OpcionListadoTesoreria? value) => ProgramarBusqueda();
    partial void OnTipoSeleccionadoChanged(OpcionListadoTesoreria? value) => ProgramarBusqueda();

    internal void Limpiar()
    {
        bool permiso = _permitido;
        _permitido = false;
        Busqueda = Periodo = _entidad = _cuenta = string.Empty;
        EstadoSeleccionado = Estados[0];
        TipoSeleccionado = Tipos.Count > 0 ? Tipos[0] : null;
        _permitido = permiso;
        Invalidar();
    }

    private void ProgramarBusqueda()
    {
        if (!_permitido || _liberado)
        {
            return;
        }

        Invalidar();
        FiltrosCambiados?.Invoke();
        if (listado != ListadoTesoreria.Conciliaciones || Periodo.Length is 0 or 7)
        {
            _busquedaDiferida.Programar(() => CargarAsync(1));
        }
    }

    private void Invalidar()
    {
        Cancelar();
        PaginaActual = 1;
        TotalRegistros = 0;
        Filas = [];
        Error = string.Empty;
        NotificarPagina();
    }

    internal void Cancelar()
    {
        _busquedaDiferida.Cancelar();
        CancellationTokenSource? anterior = _consulta;
        _consulta = null;
        anterior?.Cancel();
        Cargando = false;
        NotificarPagina();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarAsync() => CargarAsync(1);

    [RelayCommand]
    private Task RecargarAsync() => CargarAsync(PaginaActual);

    [RelayCommand(CanExecute = nameof(PuedeAnterior))]
    private Task AnteriorAsync() => CargarAsync(PaginaActual - 1);

    [RelayCommand(CanExecute = nameof(PuedeSiguiente))]
    private Task SiguienteAsync() => CargarAsync(PaginaActual + 1);

    [RelayCommand]
    private Task IrAPaginaAsync(int pagina) => pagina > 0 && pagina <= TotalPaginas && !Cargando
        ? CargarAsync(pagina) : Task.CompletedTask;

    internal async Task CargarAsync(int pagina = 1, CancellationToken cancellationToken = default)
    {
        if (!_permitido || _liberado)
        {
            return;
        }

        Cancelar();
        using var origen = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _consulta = origen;
        Cargando = true;
        Error = string.Empty;
        NotificarPagina();
        try
        {
            using AsyncUnaryCall<ListadoTesoreriaRespuesta> llamada = Llamar(pagina, origen.Token);
            ListadoTesoreriaRespuesta respuesta = await llamada.ResponseAsync;
            if (!EsVigente(origen))
            {
                return;
            }

            if (respuesta.Exito && respuesta.Filas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                int totalSeguro = (int)Math.Min(respuesta.TotalRegistros, int.MaxValue);
                int ultimaPagina = Math.Max(1, (int)((totalSeguro + (long)TamanoPagina - 1) / TamanoPagina));
                using AsyncUnaryCall<ListadoTesoreriaRespuesta> reintento = Llamar(ultimaPagina, origen.Token);
                respuesta = await reintento.ResponseAsync;
                if (!EsVigente(origen))
                {
                    return;
                }
            }

            if (!respuesta.Exito)
            {
                Error = respuesta.Error?.Mensaje ?? "No se pudo consultar el listado.";
                notificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            Filas = [.. respuesta.Filas.Select(static fila => new FilaTesoreriaLista(fila))];
            TotalRegistros = (int)Math.Min(respuesta.TotalRegistros, int.MaxValue);
            PaginaActual = TotalRegistros == 0 ? 1 : Math.Clamp(respuesta.Pagina, 1, TotalPaginas);
        }
        catch (OperationCanceledException) when (origen.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException) when (canal.SesionBloqueada)
        {
        }
        catch (ObjectDisposedException)
        {
            if (EsVigente(origen))
            {
                Error = "La conexión ya no está disponible.";
            }
        }
        catch (RpcException) when (!EsVigente(origen))
        {
        }
        catch (RpcException ex)
        {
            Error = "No se pudo consultar el listado de tesorería.";
            notificarErrorSesion(ex.Trailers.GetValue("codigo-error"));
        }
        finally
        {
            if (ReferenceEquals(_consulta, origen))
            {
                _consulta = null;
                Cargando = false;
                NotificarPagina();
            }
        }
    }

    private bool EsVigente(CancellationTokenSource origen) =>
        !_liberado && ReferenceEquals(_consulta, origen) && !origen.IsCancellationRequested;

    private AsyncUnaryCall<ListadoTesoreriaRespuesta> Llamar(int pagina, CancellationToken cancellationToken)
    {
        var cliente = canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>();
        DateTime plazo = canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));
        string estado = EstadoSeleccionado?.Codigo ?? string.Empty;
        string tipo = TipoSeleccionado?.Codigo ?? string.Empty;
        return listado switch
        {
            ListadoTesoreria.Entidades => cliente.ListarEntidadesSfnAsync(new ListarEntidadesSfnSolicitud
            {
                Busqueda = Busqueda,
                Periodo = Periodo,
                Estado = estado,
                Tipo = tipo,
                EntidadSfnId = _entidad,
                CuentaInstId = _cuenta,
                Pagina = pagina,
                TamanoPagina = TamanoPagina,
            }, deadline: plazo, cancellationToken: cancellationToken),
            ListadoTesoreria.Cuentas => cliente.ListarCuentasInstitucionalesAsync(new ListarCuentasInstitucionalesSolicitud
            {
                Busqueda = Busqueda,
                Periodo = Periodo,
                Estado = estado,
                Tipo = tipo,
                EntidadSfnId = _entidad,
                CuentaInstId = _cuenta,
                Pagina = pagina,
                TamanoPagina = TamanoPagina,
            }, deadline: plazo, cancellationToken: cancellationToken),
            ListadoTesoreria.Ordenes => cliente.ListarOrdenesTesoreriaAsync(new ListarOrdenesTesoreriaSolicitud
            {
                Busqueda = Busqueda,
                Periodo = Periodo,
                Estado = estado,
                Tipo = tipo,
                EntidadSfnId = _entidad,
                CuentaInstId = _cuenta,
                Pagina = pagina,
                TamanoPagina = TamanoPagina,
            }, deadline: plazo, cancellationToken: cancellationToken),
            ListadoTesoreria.Conciliaciones => cliente.ListarConciliacionesBancariasAsync(new ListarConciliacionesBancariasSolicitud
            {
                Busqueda = Busqueda,
                Periodo = Periodo,
                Estado = estado,
                Tipo = tipo,
                EntidadSfnId = _entidad,
                CuentaInstId = _cuenta,
                Pagina = pagina,
                TamanoPagina = TamanoPagina,
            }, deadline: plazo, cancellationToken: cancellationToken),
            _ => cliente.ListarInversionesAsync(new ListarInversionesSolicitud
            {
                Busqueda = Busqueda,
                Periodo = Periodo,
                Estado = estado,
                Tipo = tipo,
                EntidadSfnId = _entidad,
                CuentaInstId = _cuenta,
                Pagina = pagina,
                TamanoPagina = TamanoPagina,
            }, deadline: plazo, cancellationToken: cancellationToken),
        };
    }

    private void NotificarPagina()
    {
        OnPropertyChanged(nameof(HayFilas));
        OnPropertyChanged(nameof(SinFilas));
        OnPropertyChanged(nameof(HayError));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(NumerosPagina));
        AnteriorCommand.NotifyCanExecuteChanged();
        SiguienteCommand.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        _liberado = true;
        Cancelar();
        _busquedaDiferida.Dispose();
    }
}
