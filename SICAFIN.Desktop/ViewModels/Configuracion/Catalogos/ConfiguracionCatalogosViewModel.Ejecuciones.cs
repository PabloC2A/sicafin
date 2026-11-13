using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Presentation.Pagination;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    public PaginadorLista<FilaTableroProcesoDto> Tablero { get; } = new(8);
    public PaginadorLista<EjecucionProcesoDto> Historial { get; } = new(8);
    [ObservableProperty] private string? _errorProcesos;
    [ObservableProperty] private string? _errorHistorial;
    [ObservableProperty] private FilaTableroProcesoDto? _procesoHistorial;
    [ObservableProperty] private string? _resultadoCierre;
    [ObservableProperty] private string? _errorCierre;
    [ObservableProperty] private bool _orientarProductos;
    [ObservableProperty] private int _anioDevengo;
    [ObservableProperty] private int _mesDevengo;
    [ObservableProperty] private string? _resultadoDevengo;
    [ObservableProperty] private string? _errorDevengo;
    private int _revisionHistorial;
    private bool _ejecutandoProceso;
    private IReadOnlyList<FilaTableroProcesoDto> _filasTablero = [];

    private void FiltrarTablero(bool conservarPagina = false)
    {
        var filas = _filasTablero.Where(p => string.IsNullOrWhiteSpace(SearchText) ||
            p.Nombre.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));
        if (conservarPagina) Tablero.EstablecerFuente(filas);
        else Tablero.RefrescarFuente(filas);
    }

    public bool PuedeOperarProcesos => _sesion.Tiene(Permisos.ContabilidadRegistrar);
    public bool PuedeConsultarProcesos => _sesion.Tiene(Permisos.CatalogosGestionar);
    private bool PuedeEjecutarProceso() => PuedeOperarProcesos && !Ocupado && !_ejecutandoProceso && !TokenVida.IsCancellationRequested;

    [RelayCommand]
    private async Task CargarProcesosAsync(CancellationToken ct)
    {
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = ligada.Token;
        ErrorProcesos = null;
        await EjecutarOperacionAsync(async () =>
        {
            var tablero = await _mediador.Send(new TableroProcesos(), token);
            token.ThrowIfCancellationRequested();
            if (!tablero.EsExitoso)
            {
                _filasTablero = [];
                FiltrarTablero(true);
                ErrorProcesos = string.Join(" ", tablero.Errores.Select(e => e.Mensaje));
                return;
            }
            _filasTablero = tablero.Valor.OrderBy(p => p.Nombre).ToArray();
            FiltrarTablero(true);
            var detalle = await _mediador.Send(new ListarProcesosProgramados(), token);
            token.ThrowIfCancellationRequested();
            if (!detalle.EsExitoso)
            {
                Procesos.Clear();
                ErrorProcesos = string.Join(" ", detalle.Errores.Select(e => e.Mensaje));
                return;
            }
            var pagina = PaginadorProcesos.CurrentPage;
            Procesos.Clear();
            foreach (var proceso in detalle.Valor) Procesos.Add(proceso);
            PaginadorProcesos.GoToPageCommand.Execute(pagina);
        }, ex =>
        {
            _filasTablero = [];
            FiltrarTablero(true);
            ErrorProcesos = "No se pudo actualizar procesos. Intente consultar de nuevo.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Consultando procesos...");
    }

    [RelayCommand]
    private async Task AbrirHistorialProcesoAsync(FilaTableroProcesoDto? proceso, CancellationToken ct)
    {
        if (proceso is null || !PuedeConsultarProcesos) return;
        ProcesoHistorial = proceso;
        Historial.RefrescarFuente([]);
        await ConsultarHistorialAsync(ct);
    }

    [RelayCommand]
    private async Task ConsultarHistorialAsync(CancellationToken ct)
    {
        if (ProcesoHistorial is null || !PuedeConsultarProcesos) return;
        var id = ProcesoHistorial.ProcesoId;
        var revision = ++_revisionHistorial;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ErrorHistorial = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarEjecucionesProceso(id, 50), ligada.Token);
            if (ligada.IsCancellationRequested || revision != _revisionHistorial) return;
            Historial.EstablecerFuente(r.EsExitoso ? r.Valor.OrderByDescending(e => e.Inicio) : []);
            if (!r.EsExitoso) ErrorHistorial = string.Join(" ", r.Errores.Select(e => e.Mensaje));
        }, ex =>
        {
            if (revision != _revisionHistorial || ligada.IsCancellationRequested) return;
            Historial.EstablecerFuente([]);
            ErrorHistorial = "No se pudo consultar el historial. Intente de nuevo.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Consultando últimas 50 ejecuciones...");
    }

    [RelayCommand]
    private void EjecutarCierre()
    {
        if (!PuedeEjecutarProceso()) return;
        var usuario = _sesion.UsuarioId;
        var fecha = _fecha.Hoy;
        var usado = false;
        _navigationStore.ShowConfirmation("Ejecutar cierre operativo diario",
            $"Fecha operativa: {fecha:dd/MM/yyyy}. Procesa mora, cargos, actividad, devengo diario de ahorros y abonos por corte, y provisión. Cada paso guarda sus cambios: un fallo puede dejar procesamiento parcial. Revise el historial antes de volver a ejecutar.",
            "Ejecutar cierre", new AsyncRelayCommand(async ct =>
            {
                if (usado || !PuedeEjecutarProceso() || usuario != _sesion.UsuarioId || fecha != _fecha.Hoy) return;
                usado = true;
                await EjecutarCierreAsync(usuario, ct);
            }));
    }

    private async Task EjecutarCierreAsync(string usuario, CancellationToken ct)
    {
        _ejecutandoProceso = true;
        ErrorCierre = null;
        OrientarProductos = false;
        try
        {
            await EjecutarOperacionAsync(async () =>
            {
                var r = await _mediador.Send(new ProcesarCierreDiarioSistema(usuario), ct);
                if (!r.EsExitoso)
                {
                    ErrorCierre = string.Join(" ", r.Errores.Select(e => e.Mensaje)) +
                        " Puede haber pasos ya guardados. Revise el historial y las cuentas antes de volver a ejecutar.";
                    OrientarProductos = ErrorCierre.Contains("rol", StringComparison.OrdinalIgnoreCase) ||
                        ErrorCierre.Contains("cuenta contable", StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    var s = r.Valor;
                    ResultadoCierre = $"Último cierre completado: {s.Fecha:dd/MM/yyyy}\n" +
                        $"Créditos calificados por mora: {s.CalificadosMora}\n" +
                        $"Cargos cobrados: {s.CargosCobrados} · Sin saldo: {s.CargosSinSaldo} · Rechazados: {s.CargosRechazados}\n" +
                        $"Cuentas inactivadas: {s.CuentasInactivadas} · Dormidas: {s.CuentasDormidas} · Abandonadas: {s.CuentasAbandonadas}\n" +
                        $"Interés de ahorros: {(s.InteresEjecutado ? "procesado (devengo diario y abonos por corte)" : "no procesado")}. Cuentas informadas: {s.CuentasConInteres}.";
                    _navigationStore.MostrarExito("Consulte los contadores en el panel de resultado.", "Cierre operativo completado");
                }
                await CargarProcesosAsync(ct);
                if (ProcesoHistorial is not null) await ConsultarHistorialAsync(ct);
            }, ex =>
            {
                ErrorCierre = "No se pudo confirmar el resultado. Puede haber pasos guardados; revise el historial antes de repetir.";
                _navigationStore.MostrarErrorInesperado(ex);
            }, mensaje: "Ejecutando cierre operativo diario...", tragarCancelacion: false);
        }
        finally { _ejecutandoProceso = false; }
    }

    [RelayCommand]
    private void GenerarDevengo()
    {
        if (!PuedeEjecutarProceso()) return;
        ErrorDevengo = null;
        if (AnioDevengo is < 2000 or > 2100 || MesDevengo is < 1 or > 12)
        {
            ErrorDevengo = "Seleccione un año entre 2000 y 2100 y un mes entre 1 y 12.";
            return;
        }
        var (anio, mes, usuario) = (AnioDevengo, MesDevengo, _sesion.UsuarioId);
        var usado = false;
        _navigationStore.ShowConfirmation("Devengo mensual de créditos",
            $"Período {mes:00}/{anio}. Registra el interés devengado de créditos con producto de devengo. Omite los registros ya existentes del período. Es independiente del interés de ahorros y de la provisión.",
            "Generar devengo", new AsyncRelayCommand(async ct =>
            {
                if (usado || !PuedeEjecutarProceso() || usuario != _sesion.UsuarioId) return;
                usado = true;
                _ejecutandoProceso = true;
                try
                {
                    await EjecutarOperacionAsync(async () =>
                    {
                        var r = await _mediador.Send(new GenerarDevengoMensual(anio, mes, usuario), ct);
                        if (!r.EsExitoso) { ErrorDevengo = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
                        ResultadoDevengo = $"Último devengo completado · Período {mes:00}/{anio}: {r.Valor} registros de devengo nuevos. Los existentes no se duplican.";
                    }, ex =>
                    {
                        ErrorDevengo = "No se pudo confirmar el resultado del devengo. Consulte los registros antes de repetir.";
                        _navigationStore.MostrarErrorInesperado(ex);
                    }, mensaje: "Generando devengo mensual de créditos...", tragarCancelacion: false);
                }
                finally { _ejecutandoProceso = false; }
            }));
    }

    [RelayCommand]
    private void RevisarProductos()
    {
        if (_sesion.Tiene(Permisos.CatalogosGestionar)) _navigationStore.SolicitarNavegacion(Rutas.Productos);
        else _navigationStore.MostrarError("Solicite al responsable configurar las cuentas de los productos pendientes de habilitar.");
    }
}
