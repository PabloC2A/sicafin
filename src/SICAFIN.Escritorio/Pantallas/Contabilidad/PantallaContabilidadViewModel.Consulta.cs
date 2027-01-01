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
    public bool TieneEstadoCartera => !string.IsNullOrWhiteSpace(EstadoCartera) && EstadoCartera != "—";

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
    private readonly List<FilaConceptoSesionTabla> _conceptosSesion = [];
    private string _filtroPlanAplicado = string.Empty;
    private bool _soloVigentesAplicado = true;
    private bool _soloMovimientoAplicado;
    private bool _planConsultado;
    private string _filtroMatrizAplicado = string.Empty;
    private string _moduloMatrizAplicado = string.Empty;
    private bool _matrizConsultada;
    private bool _planModificadoPendienteReconsulta;
    private readonly DebouncerConsulta _debouncePlanCuentas;
    private readonly DebouncerConsulta _debounceMatrizContable;
    private bool _omitiendoDebounceContable;
    private int _revisionDebouncePlan;
    private int _revisionDebounceMatriz;
    private Task _consultaContableEnCurso = Task.CompletedTask;

    /// <summary>Paginador de cuentas contables consultadas (8 filas por hoja).</summary>
    public PaginadorLista<FilaPlanCuentaTabla> PaginadorPlanCuentas { get; } = new(8);

    /// <summary>Paginador de reglas contables consultadas (8 filas por hoja).</summary>
    public PaginadorLista<FilaMatrizContableTabla> PaginadorMatrizContable { get; } = new(8);

    /// <summary>Paginador de conceptos de nómina registrados en la sesión (8 filas por hoja).</summary>
    public PaginadorLista<FilaConceptoSesionTabla> PaginadorConceptosSesion { get; } = new(8);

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
    private void AbrirFormularioCuenta()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirDrawerFlotante(new PanelFormularioCuentaContable(this));
        }
    }

    [RelayCommand]
    private void AbrirFormularioMatriz()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirDrawerFlotante(new PanelFormularioMatrizContable(this));
        }
    }

    [RelayCommand]
    private void UsarCuentaComoPadre()
    {
        if (PuedeEditar && CuentaSeleccionada is { } cuenta)
        {
            Cuenta.CodigoPadre = cuenta.Codigo;
            AbrirFormularioCuenta();
        }
    }

    [RelayCommand]
    private void UsarCuentaComoPadreFila(FilaPlanCuentaTabla? fila)
    {
        if (PuedeEditar && fila is not null)
        {
            Cuenta.CodigoPadre = fila.Codigo;
            AbrirFormularioCuenta();
        }
    }

    partial void OnBusquedaPlanCuentasChanged(string value) => ProgramarConsultaPlanPorCambio();
    partial void OnSoloVigentesPlanChanged(bool value) => ProgramarConsultaPlanPorCambio();
    partial void OnSoloMovimientoPlanChanged(bool value) => ProgramarConsultaPlanPorCambio();
    partial void OnBusquedaMatrizContableChanged(string value) => ProgramarConsultaMatrizPorCambio();
    partial void OnModuloFiltroMatrizChanged(string value) => ProgramarConsultaMatrizPorCambio();

    private bool PuedeProgramarConsultaContable() =>
        !_omitiendoDebounceContable && UsuarioActualId is not null && CapturaHabilitada;

    private void ProgramarConsultaPlanPorCambio()
    {
        if (PuedeProgramarConsultaContable())
        {
            var revision = ++_revisionDebouncePlan;
            var generacion = GeneracionConsultaActual;
            _debouncePlanCuentas.Programar(() => ReconsultarPorDebounceAsync(
                BuscarPlanCuentasCommand, generacion, () => revision == _revisionDebouncePlan));
        }
    }

    private void ProgramarConsultaMatrizPorCambio()
    {
        if (PuedeProgramarConsultaContable())
        {
            var revision = ++_revisionDebounceMatriz;
            var generacion = GeneracionConsultaActual;
            _debounceMatrizContable.Programar(() => ReconsultarPorDebounceAsync(
                BuscarMatrizContableCommand, generacion, () => revision == _revisionDebounceMatriz));
        }
    }

    private async Task ReconsultarPorDebounceAsync(IAsyncRelayCommand comando, int generacion, Func<bool> esFiltroVigente)
    {
        while (generacion == GeneracionConsultaActual && esFiltroVigente())
        {
            if (_consultaContableEnCurso is { IsCompleted: false } consulta)
            {
                await consulta;
                continue;
            }

            if (PuedeConsultarContabilidad() && comando.CanExecute(null))
            {
                await comando.ExecuteAsync(null);
            }

            return;
        }
    }

    [RelayCommand]
    private Task BuscarPlanCuentasAsync(CancellationToken ct)
    {
        _revisionDebouncePlan++;
        _debouncePlanCuentas.Cancelar();
        return ConsultarPlanCuentasAsync(BusquedaPlanCuentas.Trim(), SoloVigentesPlan, SoloMovimientoPlan, ct);
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (BuscarPlanCuentasCommand.CanExecute(null))
        {
            await BuscarPlanCuentasAsync(ct);
        }

        if (!ct.IsCancellationRequested)
        {
            await CargarCatalogosFormularioAsync(ct);
        }
    }

    [RelayCommand]
    private Task LimpiarPlanCuentasAsync(CancellationToken ct)
    {
        if (!PuedeConsultarContabilidad())
        {
            return Task.CompletedTask;
        }

        _omitiendoDebounceContable = true;
        try
        {
            BusquedaPlanCuentas = string.Empty;
            SoloVigentesPlan = true;
            SoloMovimientoPlan = false;
        }
        finally
        {
            _omitiendoDebounceContable = false;
        }

        _revisionDebouncePlan++;
        _debouncePlanCuentas.Cancelar();
        return ConsultarPlanCuentasAsync(string.Empty, soloVigentes: true, soloMovimiento: false, ct);
    }

    [RelayCommand]
    private Task BuscarMatrizContableAsync(CancellationToken ct)
    {
        _revisionDebounceMatriz++;
        _debounceMatrizContable.Cancelar();
        return ConsultarMatrizContableAsync(BusquedaMatrizContable.Trim(), ModuloFiltroMatriz.Trim(), ct);
    }

    [RelayCommand]
    private Task LimpiarMatrizContableAsync(CancellationToken ct)
    {
        if (!PuedeConsultarContabilidad())
        {
            return Task.CompletedTask;
        }

        _omitiendoDebounceContable = true;
        try
        {
            BusquedaMatrizContable = string.Empty;
            ModuloFiltroMatriz = string.Empty;
        }
        finally
        {
            _omitiendoDebounceContable = false;
        }

        _revisionDebounceMatriz++;
        _debounceMatrizContable.Cancelar();
        return ConsultarMatrizContableAsync(string.Empty, string.Empty, ct);
    }

    private bool PuedeConsultarContabilidad() => UsuarioActualId is not null && PuedeEditar;

    private Task RastrearConsultaContable(Task consulta)
    {
        if (!consulta.IsCompleted)
        {
            _consultaContableEnCurso = consulta;
        }

        return consulta;
    }

    private Task ConsultarPlanCuentasAsync(
        string filtro,
        bool soloVigentes,
        bool soloMovimiento,
        CancellationToken ct,
        string? mensajeConfirmacionPrevio = null) =>
        RastrearConsultaContable(EjecutarConsultaAsync(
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
            mensajeConfirmacionPrevio));

    private Task ConsultarMatrizContableAsync(
        string filtro,
        string modulo,
        CancellationToken ct,
        string? mensajeConfirmacionPrevio = null) =>
        RastrearConsultaContable(EjecutarConsultaAsync(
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
            mensajeConfirmacionPrevio));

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
                Procesar(resultado, operacion);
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
        _omitiendoDebounceContable = true;
        try
        {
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
        finally
        {
            _omitiendoDebounceContable = false;
            _debouncePlanCuentas.Cancelar();
            _debounceMatrizContable.Cancelar();
        }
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

    private void RegistrarConceptoEnSesion()
    {
        var codigo = (Concepto.Codigo ?? string.Empty).Trim();
        var tipoEtiqueta = TiposConcepto.FirstOrDefault(o => string.Equals(o.Codigo, Concepto.Tipo, StringComparison.OrdinalIgnoreCase))?.Nombre
            ?? TraducirCodigoGenerico(Concepto.Tipo);
        var calculoEtiqueta = FormasCalculo.FirstOrDefault(o => string.Equals(o.Codigo, Concepto.Calculo, StringComparison.OrdinalIgnoreCase))?.Nombre
            ?? TraducirCodigoGenerico(Concepto.Calculo);
        var vigencia = Concepto.VigenteDesde is { } fecha ? fecha.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) : "—";

        _conceptosSesion.RemoveAll(c => string.Equals(c.Codigo, codigo, StringComparison.OrdinalIgnoreCase));
        _conceptosSesion.Insert(0, new FilaConceptoSesionTabla(
            codigo,
            (Concepto.Nombre ?? string.Empty).Trim(),
            tipoEtiqueta,
            calculoEtiqueta,
            vigencia));
        PaginadorConceptosSesion.RefrescarFuente(_conceptosSesion);
    }

    private static FilaMatrizContableTabla MapearMatriz(MatrizContableResumen regla) => new(
        regla.MatrizId,
        regla.TipoCodigo,
        TraducirModulo(regla.TipoModulo),
        TraducirComponente(regla.Componente),
        $"{regla.CuentaDebeCodigo} · {regla.CuentaDebeNombre}",
        $"{regla.CuentaHaberCodigo} · {regla.CuentaHaberNombre}",
        TraducirEstadoCartera(regla.EstadoCartera),
        regla.VigenteDesde);

    private static string TraducirModulo(string codigo) => codigo.Trim().ToUpperInvariant() switch
    {
        "" => "—",
        "AHO" => "Ahorro",
        "CRE" => "Crédito",
        "TES" => "Tesorería",
        "PER" => "Socios y personal",
        "CON" => "Contabilidad",
        "CAJ" => "Caja",
        "APO" => "Aportaciones",
        "NOM" => "Nómina",
        "CIE" => "Cierre",
        _ => TraducirCodigoGenerico(codigo),
    };

    private static string TraducirComponente(string codigo) => codigo.Trim().ToUpperInvariant() switch
    {
        "" => "—",
        "CAPITAL" => "Capital",
        "INTERES" => "Interés",
        "MORA" => "Mora",
        "FONDEO_EFECTIVO" => "Fondeo: efectivo",
        "FONDEO_AHORRO" => "Fondeo: ahorro",
        "FONDEO_BANCO" => "Fondeo: banco",
        "FONDEO_APORTACION" => "Fondeo: aportación",
        "AHORRO" => "Ahorro",
        "APORTACION_PATRIMONIAL" => "Aportación patrimonial",
        "FONDO_INSTITUCIONAL" => "Fondo institucional",
        "CARGO_SOCIO" => "Cargo al socio",
        _ => TraducirCodigoGenerico(codigo),
    };

    private static string TraducirCodigoGenerico(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return "—";
        }

        var limpio = codigo.Trim().Replace('_', ' ').ToLowerInvariant();
        return char.ToUpperInvariant(limpio[0]) + limpio[1..];
    }

    private static string TraducirEstadoCartera(string codigo) => codigo switch
    {
        "" => "—",
        "POR_VENCER" => "Por vencer",
        "NO_DEVENGA" => "No devenga",
        "VENCIDA" => "Vencida",
        "CASTIGADA" => "Castigada",
        _ => TraducirCodigoGenerico(codigo),
    };
}
