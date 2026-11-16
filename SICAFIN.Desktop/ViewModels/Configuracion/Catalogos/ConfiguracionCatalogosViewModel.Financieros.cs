using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Consultas;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    [RelayCommand]
    private async Task CargarMediosCargosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {

            await CargaAdministracion.CargarAsync(MediosPago, token => EnviarAsync(new ListarMediosPago(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct, paginador: PaginadorMedios);
            await CargaAdministracion.CargarAsync(Cargos, token => EnviarAsync(new ListarCargos(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct, paginador: PaginadorCargos);
            var cuentas = await EnviarAsync(new ListarPlanCuentas(), ct);
            if (!cuentas.EsExitoso)
            {
                _navigationStore.MostrarErrores(cuentas.Errores);
                return;
            }

            CuentasIngresoCargo.Clear();
            foreach (var cuenta in cuentas.Valor.Where(c => c.Posteable && c.Tipo is "Ingresos" or "Pasivo"))
                CuentasIngresoCargo.Add(cuenta);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando medios de pago y cargos...");
    }

    partial void OnNombreMedioPagoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreMedioPago), ValidarMedioPago);
        ConfirmarMedioPagoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNombreCargoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreCargo), ValidarCargo);
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCargoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCargo), ValidarCargo);
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnAplicaCargoAChanged(string value)
    {
        OnPropertyChanged(nameof(EsCargoAhorro));
        OnPropertyChanged(nameof(MomentoCargoOpciones));
        OnPropertyChanged(nameof(MuestraTipoCalculoCargo));
        OnPropertyChanged(nameof(MuestraMesCobroCargo));
        OnPropertyChanged(nameof(MuestraDiaCobroCargo));
        OnPropertyChanged(nameof(MuestraIntervaloCargo));
        if (!MomentoCargoOpciones.Contains(MomentoCargo)) MomentoCargo = value == "Ahorro" ? "Manual" : "Inscripcion";
    }

    partial void OnMomentoCargoChanged(string value)
    {
        OnPropertyChanged(nameof(MuestraTipoCalculoCargo));
        OnPropertyChanged(nameof(MuestraMesCobroCargo));
        OnPropertyChanged(nameof(MuestraDiaCobroCargo));
        OnPropertyChanged(nameof(MuestraIntervaloCargo));
        if (!MuestraTipoCalculoCargo) TipoCalculoCargo = "Fijo";
        if (!MuestraMesCobroCargo) MesCobroCargo = null;
        if (!MuestraDiaCobroCargo) DiaCobroCargo = null;
        if (!MuestraIntervaloCargo) IntervaloCargo = null;
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnEsEdicionCargoChanged(bool value) => OnPropertyChanged(nameof(PuedeEditarDefinicionCargo));

    partial void OnEsMultaCargoChanged(bool value)
    {
        if (value) UsarCuentaIngresoCargo = true;
        if (value && CuentaIngresoCargoSeleccionada?.Tipo != "Ingresos") CuentaIngresoCargoSeleccionada = null;
        OnPropertyChanged(nameof(CuentasIngresoCargoVisibles));
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnTipoCalculoCargoChanged(string value)
    {
        OnPropertyChanged(nameof(EtiquetaMontoCargo));
        OnPropertyChanged(nameof(SimboloMontoCargo));
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnUsarCuentaIngresoCargoChanged(bool value)
    {
        if (!value) CuentaIngresoCargoSeleccionada = null;
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaIngresoCargoSeleccionadaChanged(SICAFIN.Application.Contabilidad.Dtos.CuentaDto? value) =>
        ConfirmarCargoCommand.NotifyCanExecuteChanged();

    partial void OnMesCobroCargoChanged(decimal? value) => ConfirmarCargoCommand.NotifyCanExecuteChanged();
    partial void OnDiaCobroCargoChanged(decimal? value) => ConfirmarCargoCommand.NotifyCanExecuteChanged();
    partial void OnIntervaloCargoChanged(decimal? value) => ConfirmarCargoCommand.NotifyCanExecuteChanged();

    private bool PuedeConfirmarMedioPago() => ObtenerError(nameof(NombreMedioPago)) is null;

    private bool PuedeConfirmarCargo() =>
        ObtenerError(nameof(NombreCargo)) is null
        && ObtenerError(nameof(MontoCargo)) is null
        && (TipoCalculoCargo != "PorcentajeDelMonto" || MontoCargo is > 0 and <= 100)
        && (!MuestraMesCobroCargo || MesCobroCargo is >= 1 and <= 12)
        && (!MuestraDiaCobroCargo || DiaCobroCargo is >= 1 and <= 31)
        && (!MuestraIntervaloCargo || IntervaloCargo is >= 1)
        && (!UsarCuentaIngresoCargo || CuentaIngresoCargoSeleccionada is not null)
        && (!EsMultaCargo || CuentaIngresoCargoSeleccionada?.Tipo == "Ingresos");

    private bool ValidarMedioPago() =>
        ValidarRequerido(NombreMedioPago, nameof(NombreMedioPago), "nombre");

    private bool ValidarCargo()
    {
        bool valido = ValidarRequerido(NombreCargo, nameof(NombreCargo), "nombre del cargo");
        valido &= ValidarMontoPositivo(MontoCargo, nameof(MontoCargo), "monto del cargo"); return valido;
    }

    // ---- Medio de pago ----
    [RelayCommand]
    private void AbrirMedio()
    {
        NombreMedioPago = string.Empty;
        DescripcionMedioPago = null;
        EsEfectivo = false;
        _dialogos.MostrarDialogoCatalogo(
            this, "Nueva forma de pago", "Medio aceptado en ventanilla y operaciones.",
            ModoDialogoCatalogo.Medio, ConfirmarMedioPagoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarMedioPago))]
    private async Task ConfirmarMedioPagoAsync(CancellationToken ct)
    {
        if (!ValidarMedioPago())
        {
            ConfirmarMedioPagoCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new CrearMedioPago(NombreMedioPago.Trim(), EsEfectivo, _sesion.UsuarioId, 0, DescripcionMedioPago?.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Medio de pago registrado correctamente.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando forma de pago...");
    }

    [RelayCommand]
    private void DesactivarMedioPago(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar forma de pago", "El medio quedará inactivo y no podrá usarse en operaciones.", SICAFIN.Desktop.Presentation.Lifecycle.ConfirmacionVigente.Crear(_sesion, ct => EjecutarDesactivarMedioAsync(id, ct), () => !Ocupado, TokenVida));
    }

    private async Task EjecutarDesactivarMedioAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new DesactivarMedioPago(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Medio de pago desactivado.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    // ---- Cargo ----
    [RelayCommand]
    private void AbrirCargo()
    {
        EsEdicionCargo = false;
        _cargoIdEdicion = Guid.Empty;
        NombreCargo = string.Empty;
        DescripcionCargo = null;
        MontoCargo = null;
        AplicaCargoA = "Cliente";
        MomentoCargo = "Manual";
        EsMultaCargo = false;
        TipoCalculoCargo = "Fijo";
        MesCobroCargo = null;
        DiaCobroCargo = null;
        IntervaloCargo = null;
        UsarCuentaIngresoCargo = false;
        CuentaIngresoCargoSeleccionada = null;
        _dialogos.MostrarDialogoCatalogo(
            this, "Nuevo cargo", "Cargo aplicable a socios y operaciones.",
            ModoDialogoCatalogo.Cargo, ConfirmarCargoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private void EditarCargo(CargoDto item)
    {
        if (item is null)
        {
            return;
        }

        EsEdicionCargo = true;
        _cargoIdEdicion = item.Id;
        NombreCargo = item.Nombre;
        DescripcionCargo = item.Descripcion;
        MontoCargo = item.Monto;
        AplicaCargoA = item.AplicaA;
        MomentoCargo = item.Momento;
        EsMultaCargo = item.EsMulta;
        TipoCalculoCargo = item.TipoCalculo;
        MesCobroCargo = item.MesCobro;
        DiaCobroCargo = item.DiaCobro;
        IntervaloCargo = item.Intervalo;
        UsarCuentaIngresoCargo = !string.IsNullOrWhiteSpace(item.CuentaIngresoCodigo);
        CuentaIngresoCargoSeleccionada = CuentasIngresoCargo.FirstOrDefault(c => c.Codigo == item.CuentaIngresoCodigo);
        _dialogos.MostrarDialogoCatalogo(
            this, "Editar cargo", "Actualice el monto, calendario o cuenta de ingreso. El momento y el cálculo no cambian.",
            ModoDialogoCatalogo.Cargo, ConfirmarCargoCommand, CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarCargo))]
    private async Task ConfirmarCargoAsync(CancellationToken ct)
    {
        if (!ValidarCargo())
        {
            ConfirmarCargoCommand.NotifyCanExecuteChanged();
            return;
        }

        var monto = MontoCargo;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionCargo ? "Actualizando cargo..." : "Creando cargo...";

            if (EsEdicionCargo)
            {
                var r = await EnviarAsync(new ActualizarCargo(
                    _cargoIdEdicion, montoValor, _sesion.UsuarioId,
                    string.IsNullOrWhiteSpace(DescripcionCargo) ? null : DescripcionCargo.Trim(),
                    UsarCuentaIngresoCargo ? CuentaIngresoCargoSeleccionada?.Codigo : string.Empty,
                    ConvertirEntero(MesCobroCargo), ConvertirEntero(DiaCobroCargo), ConvertirEntero(IntervaloCargo)), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Cargo actualizado correctamente.");
            }
            else
            {
                var r = await EnviarAsync(new CrearCargo(
                    NombreCargo.Trim(), montoValor, AplicaCargoA, MomentoCargo,
                    _sesion.UsuarioId, EsMultaCargo,
                    string.IsNullOrWhiteSpace(DescripcionCargo) ? null : DescripcionCargo.Trim(),
                    TipoCalculoCargo, ConvertirEntero(MesCobroCargo), ConvertirEntero(DiaCobroCargo),
                    ConvertirEntero(IntervaloCargo), UsarCuentaIngresoCargo ? CuentaIngresoCargoSeleccionada?.Codigo : null), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Cargo creado correctamente.");
            }

            _navigationStore.CloseModal();
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private static int? ConvertirEntero(decimal? valor) => valor is null ? null : decimal.ToInt32(valor.Value);

    [RelayCommand]
    private void DesactivarCargo(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar cargo", "El cargo quedará inactivo y no podrá aplicarse.", SICAFIN.Desktop.Presentation.Lifecycle.ConfirmacionVigente.Crear(_sesion, ct => EjecutarDesactivarCargoAsync(id, ct), () => !Ocupado, TokenVida));
    }

    private async Task EjecutarDesactivarCargoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new DesactivarCargo(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Cargo desactivado.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
