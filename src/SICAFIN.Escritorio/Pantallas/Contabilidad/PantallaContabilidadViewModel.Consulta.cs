using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila de cuenta contable consultada desde el servidor.</summary>
public sealed record FilaPlanCuentaTabla(
    string CuentaId,
    string Codigo,
    string Nombre,
    int Nivel,
    string CodigoPadre,
    string Naturaleza,
    string Vigencia,
    bool Movimiento,
    bool UsadaPorCaja);

/// <summary>Fila de regla contable consultada desde la matriz institucional.</summary>
public sealed record FilaMatrizContableTabla(
    string MatrizId,
    string TipoCodigo,
    string Modulo,
    string Componente,
    string CuentaDebe,
    string CuentaHaber,
    string EstadoCartera,
    string VigenteDesde)
{
    public string TipoEstadoCartera => EstadoCartera switch
    {
        "Vigente" => "activa",
        "Por vencer" => "pendiente",
        "Vencida" or "Vencido" => "vencida",
        "Castigada" or "Castigado" => "inactiva",
        _ => "info",
    };
}

public sealed partial class PantallaContabilidadViewModel
{
    private readonly List<FilaPlanCuentaTabla> _planCuentasEnTabla = [];
    private readonly List<FilaMatrizContableTabla> _matrizEnTabla = [];
    private string _filtroPlanAplicado = string.Empty;
    private bool _soloVigentesAplicado = true;
    private bool _soloMovimientoAplicado;
    private bool _planConsultado;
    private string _filtroMatrizAplicado = string.Empty;
    private string _moduloMatrizAplicado = string.Empty;
    private bool _matrizConsultada;
    private bool _planModificadoPendienteReconsulta;

    /// <summary>Paginador de cuentas contables consultadas (10 filas por hoja).</summary>
    public PaginadorLista<FilaPlanCuentaTabla> PaginadorPlanCuentas { get; } = new(10);

    /// <summary>Paginador de reglas contables consultadas (10 filas por hoja).</summary>
    public PaginadorLista<FilaMatrizContableTabla> PaginadorMatrizContable { get; } = new(10);

    /// <summary>Módulos opcionales para filtrar la matriz contable.</summary>
    public IReadOnlyList<OpcionContable> ModulosMatriz { get; } =
    [
        new("", "Todos los módulos"),
        new("AHO", "Ahorro"),
        new("CRE", "Crédito"),
        new("TES", "Tesorería"),
        new("PER", "Socios y personal"),
        new("CON", "Contabilidad"),
    ];

    /// <summary>Filtro textual sobre código o nombre de cuenta.</summary>
    [ObservableProperty]
    public partial string BusquedaPlanCuentas { get; set; } = string.Empty;

    /// <summary>Restringe la consulta a cuentas vigentes a la fecha operativa.</summary>
    [ObservableProperty]
    public partial bool SoloVigentesPlan { get; set; } = true;

    /// <summary>Restringe la consulta a cuentas de movimiento.</summary>
    [ObservableProperty]
    public partial bool SoloMovimientoPlan { get; set; }

    /// <summary>Cuenta contable seleccionada actualmente en la tabla.</summary>
    [ObservableProperty]
    public partial FilaPlanCuentaTabla? CuentaSeleccionada { get; set; }

    /// <summary>Filtro textual sobre código de cuenta, tipo o componente de la matriz.</summary>
    [ObservableProperty]
    public partial string BusquedaMatrizContable { get; set; } = string.Empty;

    /// <summary>Filtro opcional por módulo en la matriz contable.</summary>
    [ObservableProperty]
    public partial string ModuloFiltroMatriz { get; set; } = string.Empty;

    /// <summary>Regla seleccionada actualmente en la tabla de matriz contable.</summary>
    [ObservableProperty]
    public partial FilaMatrizContableTabla? ReglaMatrizSeleccionada { get; set; }

    [RelayCommand]
    private void UsarCuentaComoPadre()
    {
        if (PuedeEditar && CuentaSeleccionada is { } cuenta)
        {
            Cuenta.CodigoPadre = cuenta.Codigo;
        }
    }

    [RelayCommand]
    private void UsarCuentaComoPadreFila(FilaPlanCuentaTabla? fila)
    {
        if (PuedeEditar && fila is not null)
        {
            Cuenta.CodigoPadre = fila.Codigo;
        }
    }

    [RelayCommand]
    private Task BuscarPlanCuentasAsync(CancellationToken ct) =>
        ConsultarPlanCuentasAsync(BusquedaPlanCuentas.Trim(), SoloVigentesPlan, SoloMovimientoPlan, ct);

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (BuscarPlanCuentasCommand.CanExecute(null))
        {
            await BuscarPlanCuentasCommand.ExecuteAsync(null);
        }

        await CargarCatalogosFormularioAsync(ct);
    }

    [RelayCommand]
    private Task LimpiarPlanCuentasAsync(CancellationToken ct)
    {
        if (!PuedeConsultarContabilidad())
        {
            return Task.CompletedTask;
        }

        BusquedaPlanCuentas = string.Empty;
        SoloVigentesPlan = true;
        SoloMovimientoPlan = false;
        return ConsultarPlanCuentasAsync(string.Empty, soloVigentes: true, soloMovimiento: false, ct);
    }

    [RelayCommand]
    private Task BuscarMatrizContableAsync(CancellationToken ct) =>
        ConsultarMatrizContableAsync(BusquedaMatrizContable.Trim(), ModuloFiltroMatriz.Trim(), ct);

    [RelayCommand]
    private Task LimpiarMatrizContableAsync(CancellationToken ct)
    {
        if (!PuedeConsultarContabilidad())
        {
            return Task.CompletedTask;
        }

        BusquedaMatrizContable = string.Empty;
        ModuloFiltroMatriz = string.Empty;
        return ConsultarMatrizContableAsync(string.Empty, string.Empty, ct);
    }

    private bool PuedeConsultarContabilidad() => UsuarioActualId is not null && PuedeEditar;

    private Task ConsultarPlanCuentasAsync(
        string filtro,
        bool soloVigentes,
        bool soloMovimiento,
        CancellationToken ct,
        string? mensajeConfirmacionPrevio = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarContabilidad,
            async token =>
            {
                using var llamada = _canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .ConsultarPlanCuentasAsync(
                        new ConsultarPlanCuentasSolicitud
                        {
                            FiltroTexto = filtro,
                            SoloVigentes = soloVigentes,
                            SoloMovimiento = soloMovimiento,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                _planConsultado = true;
                _filtroPlanAplicado = filtro;
                _soloVigentesAplicado = soloVigentes;
                _soloMovimientoAplicado = soloMovimiento;
                CuentaSeleccionada = null;
                _planCuentasEnTabla.Clear();
                _planCuentasEnTabla.AddRange(respuesta.Cuentas.Select(MapearPlanCuenta));
                PaginadorPlanCuentas.RefrescarFuente(_planCuentasEnTabla);
            },
            LimpiarTablaPlanCuentas,
            () => _planCuentasEnTabla.Count > 0,
            "No se pudo consultar el plan de cuentas. Intente nuevamente.",
            ct,
            mensajeConfirmacionPrevio);

    private Task ConsultarMatrizContableAsync(
        string filtro,
        string modulo,
        CancellationToken ct,
        string? mensajeConfirmacionPrevio = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarContabilidad,
            async token =>
            {
                using var llamada = _canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .ConsultarMatrizContableAsync(
                        new ConsultarMatrizContableSolicitud
                        {
                            FiltroTexto = filtro,
                            Modulo = modulo,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                _matrizConsultada = true;
                _filtroMatrizAplicado = filtro;
                _moduloMatrizAplicado = modulo;
                ReglaMatrizSeleccionada = null;
                _matrizEnTabla.Clear();
                _matrizEnTabla.AddRange(respuesta.Reglas.Select(MapearMatriz));
                PaginadorMatrizContable.RefrescarFuente(_matrizEnTabla);
            },
            LimpiarTablaMatrizContable,
            () => _matrizEnTabla.Count > 0,
            "No se pudo consultar la matriz contable. Intente nuevamente.",
            ct,
            mensajeConfirmacionPrevio);

    private async Task EjecutarYReconsultarContabilidadAsync(
        string operacion,
        EntidadComando entidad,
        Func<Guid, CancellationToken, Task<ContabilidadRespuesta>> enviar,
        Func<Guid, bool, CancellationToken, Task<ContabilidadRespuesta?>> consultar,
        CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraPersonalizadaAsync(
            operacion,
            enviar,
            consultar,
            (resultado, _) =>
            {
                Procesar(resultado);
                return Task.CompletedTask;
            },
            ct);

        if (!_planModificadoPendienteReconsulta || generacion != GeneracionConsultaActual || ct.IsCancellationRequested)
        {
            return;
        }

        if (entidad == EntidadComando.PlanCuentas && _planConsultado)
        {
            await ConsultarPlanCuentasAsync(_filtroPlanAplicado, _soloVigentesAplicado, _soloMovimientoAplicado, ct, Mensaje);
        }
        else if (entidad == EntidadComando.MatrizContable && _matrizConsultada)
        {
            await ConsultarMatrizContableAsync(_filtroMatrizAplicado, _moduloMatrizAplicado, ct, Mensaje);
        }
    }

    private void ReiniciarConsultasContables()
    {
        CancelarConsultasContables();
        BusquedaPlanCuentas = string.Empty;
        SoloVigentesPlan = true;
        SoloMovimientoPlan = false;
        _filtroPlanAplicado = string.Empty;
        _soloVigentesAplicado = true;
        _soloMovimientoAplicado = false;
        BusquedaMatrizContable = string.Empty;
        ModuloFiltroMatriz = string.Empty;
        _filtroMatrizAplicado = string.Empty;
        _moduloMatrizAplicado = string.Empty;
        _planModificadoPendienteReconsulta = false;
        LimpiarTablaPlanCuentas();
        LimpiarTablaMatrizContable();
    }

    private void LimpiarTablaPlanCuentas()
    {
        _planConsultado = false;
        CuentaSeleccionada = null;
        _planCuentasEnTabla.Clear();
        PaginadorPlanCuentas.RefrescarFuente(_planCuentasEnTabla);
    }

    private void LimpiarTablaMatrizContable()
    {
        _matrizConsultada = false;
        ReglaMatrizSeleccionada = null;
        _matrizEnTabla.Clear();
        PaginadorMatrizContable.RefrescarFuente(_matrizEnTabla);
    }

    private void CancelarConsultasContables() =>
        CancelarConsultaActiva(
            BuscarPlanCuentasCommand,
            LimpiarPlanCuentasCommand,
            BuscarMatrizContableCommand,
            LimpiarMatrizContableCommand);

    internal void CancelarConsultasAlSepararVista() => CancelarConsultasContables();

    private static FilaPlanCuentaTabla MapearPlanCuenta(PlanCuentaResumen cuenta)
    {
        var vigencia = string.IsNullOrWhiteSpace(cuenta.VigenteHasta)
            ? $"Desde {FechaVisible.Formatear(cuenta.VigenteDesde)}"
            : $"{FechaVisible.Formatear(cuenta.VigenteDesde)} a {FechaVisible.Formatear(cuenta.VigenteHasta)}";
        return new FilaPlanCuentaTabla(
            cuenta.CuentaContableId,
            cuenta.Codigo,
            cuenta.Nombre,
            cuenta.Nivel,
            string.IsNullOrWhiteSpace(cuenta.CodigoPadre) ? "—" : cuenta.CodigoPadre,
            cuenta.Naturaleza == "D" ? "Deudora" : cuenta.Naturaleza == "A" ? "Acreedora" : cuenta.Naturaleza,
            vigencia,
            cuenta.Movimiento,
            cuenta.UsadaPorCaja);
    }

    private static FilaMatrizContableTabla MapearMatriz(MatrizContableResumen regla) => new(
        regla.MatrizId,
        regla.TipoCodigo,
        regla.TipoModulo,
        string.IsNullOrWhiteSpace(regla.Componente) ? "—" : regla.Componente,
        $"{regla.CuentaDebeCodigo} · {regla.CuentaDebeNombre}",
        $"{regla.CuentaHaberCodigo} · {regla.CuentaHaberNombre}",
        TraducirEstadoCartera(regla.EstadoCartera),
        regla.VigenteDesde);

    private static string TraducirEstadoCartera(string codigo) => codigo switch
    {
        "" => "—",
        "POR_VENCER" => "Por vencer",
        "NO_DEVENGA" => "No devenga",
        "VENCIDA" => "Vencida",
        "CASTIGADA" => "Castigada",
        _ => codigo,
    };
}
