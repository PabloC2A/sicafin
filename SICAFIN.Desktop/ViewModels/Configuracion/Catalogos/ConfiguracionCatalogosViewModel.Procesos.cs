using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    partial void OnNombreProcesoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreProceso), ValidarProceso);
        ConfirmarProcesoCommand.NotifyCanExecuteChanged();
    }

    partial void OnExpresionCronProcesoChanged(string value)
    {
        RevalidarSiTieneError(nameof(ExpresionCronProceso), ValidarProceso);
        ConfirmarProcesoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmarProceso() =>
        ObtenerError(nameof(NombreProceso)) is null
        && ObtenerError(nameof(ExpresionCronProceso)) is null;

    private bool ValidarProceso()
    {
        var valido = ValidarRequerido(NombreProceso, nameof(NombreProceso), "nombre del proceso");
        valido &= ValidarRequerido(ExpresionCronProceso, nameof(ExpresionCronProceso), "expresión de programación");
        return valido;
    }

    [RelayCommand]
    private void AbrirProceso()
    {
        EsEdicionProceso = false;
        _procesoIdEdicion = Guid.Empty;
        NombreProceso = string.Empty;
        DescripcionProceso = null;
        ExpresionCronProceso = string.Empty;
        ProximaEjecucionProceso = null;
        ProcesoActivo = true;
        _dialogos.MostrarDialogoCatalogo(this, "Nuevo proceso programado",
            "Registre una programación de referencia; el sistema no ejecuta este proceso automáticamente.", ModoDialogoCatalogo.Proceso,
            ConfirmarProcesoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private void EditarProceso(ProcesoProgramadoDto? proceso)
    {
        if (proceso is null) return;
        EsEdicionProceso = true;
        _procesoIdEdicion = proceso.Id;
        NombreProceso = proceso.Nombre;
        DescripcionProceso = proceso.Descripcion;
        ExpresionCronProceso = proceso.ExpresionCron;
        ProximaEjecucionProceso = proceso.ProximaEjecucion;
        _horaProximaEjecucionProceso = proceso.ProximaEjecucion?.TimeOfDay ?? TimeSpan.Zero;
        ProcesoActivo = proceso.Activo;
        _dialogos.MostrarDialogoCatalogo(this, "Editar proceso programado",
            "Actualice la programación, próxima ejecución o disponibilidad.", ModoDialogoCatalogo.Proceso,
            ConfirmarProcesoCommand, CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarProceso))]
    private async Task ConfirmarProcesoAsync(CancellationToken ct)
    {
        if (!ValidarProceso())
        {
            ConfirmarProcesoCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var proximaEjecucion = ProximaEjecucionProceso?.Date.Add(_horaProximaEjecucionProceso);
            var r = EsEdicionProceso
                ? await _mediador.Send(new ActualizarProcesoProgramado(_procesoIdEdicion,
                    ExpresionCronProceso.Trim(), proximaEjecucion, ProcesoActivo, _sesion.UsuarioId), ct)
                : await _mediador.Send(new CrearProcesoProgramado(NombreProceso.Trim(),
                    ExpresionCronProceso.Trim(), DescripcionProceso?.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(EsEdicionProceso
                ? "Programación actualizada correctamente."
                : "Proceso programado creado correctamente.");
            await CargarProcesosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando proceso programado...");
    }

    [RelayCommand]
    private async Task CargarProcesosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new TableroProcesos(), ct);
            if (!r.EsExitoso) { ErrorConsulta = "No se pudo actualizar el tablero de procesos."; _navigationStore.MostrarErrores(r.Errores); return; }
            var detalle = await _mediador.Send(new ListarProcesosProgramados(), ct);
            if (detalle.EsExitoso) { Procesos.Clear(); foreach (var p in detalle.Valor) Procesos.Add(p); }
            else { ErrorConsulta = "No se pudo actualizar la lista de procesos."; _navigationStore.MostrarErrores(detalle.Errores); }
        }, ex => { ErrorConsulta = "No se pudo actualizar el tablero de procesos."; _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Cargando tablero de procesos...");
    }

    [RelayCommand]
    private void EjecutarCierre()
    {
        _navigationStore.ShowConfirmation(
            "Ejecutar cierre de hoy",
            "Actualiza atrasos y cargos, clasifica la inactividad de las libretas y, si corresponde, procesa los intereses del mes.",
            "Ejecutar",
            new AsyncRelayCommand(async ct => await EjecutarCierreAsync(ct)));
    }

    private async Task EjecutarCierreAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ProcesarCierreDiarioSistema(_sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            var resumen = r.Valor;
            var interes = resumen.InteresEjecutado
                ? $"Interés mensual: {resumen.CuentasConInteres} libretas."
                : "Interés mensual: no es día de cierre.";
            var actividad = $"Actividad de libretas: {resumen.CuentasInactivadas} inactivas, "
                + $"{resumen.CuentasDormidas} dormidas y {resumen.CuentasAbandonadas} abandonadas.";
            _navigationStore.MostrarExito(
                $"Mora calificada en {resumen.CalificadosMora} créditos. {actividad} {interes}", "Cierre completado");
            await CargarProcesosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Ejecutando cierre diario...");
    }

    [RelayCommand]
    private void AbrirParametrosProceso(ProcesoProgramadoDto? proceso)
    {
        if (proceso is null) return;
        _procesoParametroId = proceso.Id;
        ProcesoParametroNombre = proceso.Nombre;
        ParametrosProcesoSeleccionado.Clear();
        foreach (var parametro in proceso.Parametros) ParametrosProcesoSeleccionado.Add(parametro);
        PrepararNuevoParametro();
        _dialogos.MostrarDialogoCatalogo(this, "Parámetros del proceso",
            $"Proceso: {proceso.Nombre}", ModoDialogoCatalogo.ParametroProceso,
            ConfirmarParametroProcesoCommand, CancelarDialogoCommand, "Guardar parámetro");
    }

    [RelayCommand]
    private void NuevoParametroProceso() => PrepararNuevoParametro();

    private void PrepararNuevoParametro()
    {
        EsEdicionParametroProceso = false;
        NombreParametroProceso = string.Empty;
        ValorParametroProceso = string.Empty;
        DescripcionParametroProceso = null;
    }

    [RelayCommand]
    private void EditarParametroProceso(ParametroProcesoDto? parametro)
    {
        if (parametro is null) return;
        EsEdicionParametroProceso = true;
        NombreParametroProceso = parametro.Nombre;
        ValorParametroProceso = parametro.Valor;
        DescripcionParametroProceso = parametro.Descripcion;
    }

    [RelayCommand]
    private async Task ConfirmarParametroProcesoAsync(CancellationToken ct)
    {
        if (_procesoParametroId == Guid.Empty || string.IsNullOrWhiteSpace(NombreParametroProceso) ||
            string.IsNullOrWhiteSpace(ValorParametroProceso))
        {
            _navigationStore.MostrarError("Ingrese el nombre y el valor del parámetro.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DefinirParametroProceso(_procesoParametroId,
                NombreParametroProceso.Trim(), ValorParametroProceso.Trim(), DescripcionParametroProceso?.Trim(),
                _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(EsEdicionParametroProceso ? "Parámetro actualizado." : "Parámetro agregado.");
            await CargarProcesosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando parámetro del proceso...");
    }

    [RelayCommand]
    private void QuitarParametroProceso(ParametroProcesoDto? parametro)
    {
        if (parametro is null || _procesoParametroId == Guid.Empty) return;
        _navigationStore.ShowConfirmation("Quitar parámetro",
            $"¿Desea quitar el parámetro '{parametro.Nombre}' de {ProcesoParametroNombre}?", "Quitar",
            new AsyncRelayCommand(ct => EjecutarQuitarParametroAsync(parametro.Nombre, ct)), isDanger: true);
    }

    private async Task EjecutarQuitarParametroAsync(string nombre, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new QuitarParametroProceso(_procesoParametroId, nombre, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.MostrarExito("Parámetro eliminado.");
            await CargarProcesosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
