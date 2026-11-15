using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Domain.Catalogos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    private bool _procesoGuardado;
    private bool _parametroGuardado;
    private bool PuedeGestionarProceso() => PuedeConsultarProcesos && !Ocupado && !TokenVida.IsCancellationRequested;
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
        PuedeGestionarProceso() && !_procesoGuardado && ObtenerError(nameof(NombreProceso)) is null
        && ObtenerError(nameof(ExpresionCronProceso)) is null;

    private bool ValidarProceso()
    {
        var valido = ValidarRequerido(NombreProceso, nameof(NombreProceso), "nombre del proceso");
        valido &= ValidarRequerido(ExpresionCronProceso, nameof(ExpresionCronProceso), "expresión de programación");
        if (!string.IsNullOrWhiteSpace(ExpresionCronProceso))
        {
            try { _ = new ExpresionCron(ExpresionCronProceso.Trim()); }
            catch (FormatException)
            {
                AsignarError(nameof(ExpresionCronProceso), "Use una expresión CRON válida de cinco campos numéricos, o seis incluyendo segundos.");
                valido = false;
            }
        }
        return valido;
    }

    [RelayCommand]
    private void AbrirProceso()
    {
        if (!PuedeGestionarProceso()) return;
        _procesoGuardado = false;
        EsEdicionProceso = false;
        _procesoIdEdicion = Guid.Empty;
        NombreProceso = string.Empty;
        DescripcionProceso = null;
        ExpresionCronProceso = string.Empty;
        ProximaEjecucionProceso = null;
        _horaProximaEjecucionProceso = TimeSpan.Zero;
        ProcesoActivo = true;
        _dialogos.MostrarDialogoCatalogo(this, "Nuevo proceso programado",
            "Configure CRON. Los procesos del sistema se ejecutan con la aplicación abierta y una sesión contable autorizada.", ModoDialogoCatalogo.Proceso,
            ConfirmarProcesoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private void EditarProceso(ProcesoProgramadoDto? proceso)
    {
        if (proceso is null || !PuedeGestionarProceso()) return;
        _procesoGuardado = false;
        EsEdicionProceso = true;
        _procesoIdEdicion = proceso.Id;
        NombreProceso = proceso.Nombre;
        DescripcionProceso = proceso.Descripcion;
        ExpresionCronProceso = proceso.ExpresionCron;
        ProximaEjecucionProceso = proceso.ProximaEjecucion;
        _horaProximaEjecucionProceso = proceso.ProximaEjecucion?.TimeOfDay ?? TimeSpan.Zero;
        ProcesoActivo = proceso.Activo;
        _dialogos.MostrarDialogoCatalogo(this, "Editar proceso programado",
            "Actualice CRON, la fecha mínima de ejecución o la disponibilidad.", ModoDialogoCatalogo.Proceso,
            ConfirmarProcesoCommand, CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarProceso))]
    private async Task ConfirmarProcesoAsync(CancellationToken ct)
    {
        if (!PuedeGestionarProceso() || _procesoGuardado) return;
        if (!ValidarProceso())
        {
            ConfirmarProcesoCommand.NotifyCanExecuteChanged();
            return;
        }

        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        var modal = _navigationStore.CurrentModalViewModel;
        bool Vigente() => sesion.SigueVigente(Permisos.CatalogosGestionar)
            && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel);
        await EjecutarOperacionAsync(async () =>
        {
            var proximaEjecucion = ProximaEjecucionProceso?.Date.Add(_horaProximaEjecucionProceso);
            var r = EsEdicionProceso
                ? await _mediador.Send(new ActualizarProcesoProgramado(_procesoIdEdicion,
                    ExpresionCronProceso.Trim(), proximaEjecucion, ProcesoActivo, sesion.UsuarioId), ligada.Token)
                : await _mediador.Send(new CrearProcesoProgramado(NombreProceso.Trim(),
                    ExpresionCronProceso.Trim(), DescripcionProceso?.Trim(), sesion.UsuarioId), ligada.Token);
            if (!Vigente()) return;
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _procesoGuardado = true;
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(EsEdicionProceso
                ? "Programación actualizada correctamente."
                : "Proceso programado creado correctamente.");
            await CargarProcesosAsync(ligada.Token);
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Guardando proceso programado...");
    }

    [RelayCommand]
    private void AbrirParametrosProceso(ProcesoProgramadoDto? proceso)
    {
        if (proceso is null || !PuedeGestionarProceso()) return;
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
        _parametroGuardado = false;
        EsEdicionParametroProceso = false;
        NombreParametroProceso = string.Empty;
        ValorParametroProceso = string.Empty;
        DescripcionParametroProceso = null;
    }

    [RelayCommand]
    private void EditarParametroProceso(ParametroProcesoDto? parametro)
    {
        if (parametro is null || !PuedeGestionarProceso()) return;
        _parametroGuardado = false;
        EsEdicionParametroProceso = true;
        NombreParametroProceso = parametro.Nombre;
        ValorParametroProceso = parametro.Valor;
        DescripcionParametroProceso = parametro.Descripcion;
    }

    [RelayCommand]
    private async Task ConfirmarParametroProcesoAsync(CancellationToken ct)
    {
        if (!PuedeGestionarProceso() || _parametroGuardado) return;
        if (_procesoParametroId == Guid.Empty || string.IsNullOrWhiteSpace(NombreParametroProceso) ||
            string.IsNullOrWhiteSpace(ValorParametroProceso))
        {
            _navigationStore.MostrarError("Ingrese el nombre y el valor del parámetro.");
            return;
        }

        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        var modal = _navigationStore.CurrentModalViewModel;
        bool Vigente() => sesion.SigueVigente(Permisos.CatalogosGestionar)
            && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel);
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DefinirParametroProceso(_procesoParametroId,
                NombreParametroProceso.Trim(), ValorParametroProceso.Trim(), DescripcionParametroProceso?.Trim(),
                sesion.UsuarioId), ligada.Token);
            if (!Vigente()) return;
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _parametroGuardado = true;
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(EsEdicionParametroProceso ? "Parámetro actualizado." : "Parámetro agregado.");
            await CargarProcesosAsync(ligada.Token);
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Guardando parámetro del proceso...");
    }

    [RelayCommand]
    private void QuitarParametroProceso(ParametroProcesoDto? parametro)
    {
        if (parametro is null || _procesoParametroId == Guid.Empty || !PuedeGestionarProceso()) return;
        var procesoId = _procesoParametroId;
        var usuario = _sesion.UsuarioId;
        var vida = TokenVida;
        var sesion = new SesionDeOperacion(_sesion, vida);
        var usado = false;
        _navigationStore.ShowConfirmation("Quitar parámetro",
            $"¿Desea quitar el parámetro '{parametro.Nombre}' de {ProcesoParametroNombre}?", "Quitar",
            new AsyncRelayCommand(async ct =>
            {
                if (usado || !PuedeGestionarProceso() || !sesion.SigueVigente(Permisos.CatalogosGestionar)) return;
                usado = true;
                using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, vida);
                await EjecutarQuitarParametroAsync(procesoId, parametro.Nombre, usuario, ligada.Token);
            }), isDanger: true);
    }

    private async Task EjecutarQuitarParametroAsync(Guid procesoId, string nombre, string usuario, CancellationToken ct)
    {
        var sesion = new SesionDeOperacion(_sesion, ct);
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new QuitarParametroProceso(procesoId, nombre, usuario), ct);
            if (!sesion.SigueVigente(Permisos.CatalogosGestionar)) return;
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.MostrarExito("Parámetro eliminado.");
            await CargarProcesosAsync(ct);
        }, ex => { if (sesion.SigueVigente(Permisos.CatalogosGestionar)) _navigationStore.MostrarErrorInesperado(ex); });
    }
}
