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
    private async Task CargarCatalogosFinancierosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            await CargaAdministracion.CargarAsync(Monedas, token => _mediador.Send(new ListarMonedas(), token),
                _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
            await CargaAdministracion.CargarAsync(Fondos, token => _mediador.Send(new ListarFondos(), token),
                _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
            await CargaAdministracion.CargarAsync(GruposImpuestos, token => _mediador.Send(new ListarGruposImpuestos(), token),
                _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
            var cuentas = await _mediador.Send(new ListarPlanCuentas(), ct);
            CuentasImpuesto.Clear();
            if (!cuentas.EsExitoso)
            {
                ErrorConsulta = "No se pudieron actualizar las cuentas para impuestos. Intente de nuevo.";
                _navigationStore.MostrarErrores(cuentas.Errores);
                return;
            }
            foreach (var cuenta in cuentas.Valor.Where(c => c.Posteable && c.Activa))
                CuentasImpuesto.Add(cuenta);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando catálogos financieros...");
    }

    [RelayCommand]
    private void AbrirMoneda()
    {
        CodigoMoneda = string.Empty;
        NombreMoneda = string.Empty;
        DecimalesMoneda = 2;
        MultiploMoneda = 0.01m;
        _dialogos.MostrarDialogoCatalogo(this, "Nueva moneda", "Configure precisión y múltiplo de redondeo.",
            ModoDialogoCatalogo.Moneda, ConfirmarMonedaCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private async Task ConfirmarMonedaAsync(CancellationToken ct)
    {
        var valido = !string.IsNullOrWhiteSpace(CodigoMoneda) && CodigoMoneda.Trim().Length <= 3
            && !string.IsNullOrWhiteSpace(NombreMoneda)
            && DecimalesMoneda is >= 0 and <= 8 && DecimalesMoneda % 1 == 0
            && MultiploMoneda is > 0;
        if (!valido)
        {
            _navigationStore.MostrarError("Complete el código, nombre, decimales (0 a 8) y un múltiplo mayor a cero.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearMoneda(CodigoMoneda.Trim(), NombreMoneda.Trim(),
                decimal.ToInt32(DecimalesMoneda!.Value), MultiploMoneda!.Value, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Moneda creada correctamente.");
            await CargarCatalogosFinancierosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando moneda...");
    }

    [RelayCommand]
    private void AbrirFondo()
    {
        NombreFondo = string.Empty;
        DescripcionFondo = null;
        _dialogos.MostrarDialogoCatalogo(this, "Nuevo fondo", "Registre un fondo institucional.",
            ModoDialogoCatalogo.Fondo, ConfirmarFondoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private async Task ConfirmarFondoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NombreFondo))
        {
            _navigationStore.MostrarError("Ingrese el nombre del fondo.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearFondo(NombreFondo.Trim(), DescripcionFondo?.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Fondo creado correctamente.");
            await CargarCatalogosFinancierosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando fondo...");
    }

    [RelayCommand]
    private void AbrirGrupoImpuesto()
    {
        NombreGrupoImpuesto = string.Empty;
        DescripcionGrupoImpuesto = null;
        _dialogos.MostrarDialogoCatalogo(this, "Nuevo grupo tributario",
            "Cree el grupo antes de registrar sus tarifas y cuentas contables.",
            ModoDialogoCatalogo.GrupoImpuesto, ConfirmarGrupoImpuestoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private async Task ConfirmarGrupoImpuestoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NombreGrupoImpuesto))
        {
            _navigationStore.MostrarError("Ingrese el nombre del grupo tributario.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearGrupoImpuesto(NombreGrupoImpuesto.Trim(),
                DescripcionGrupoImpuesto?.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Grupo tributario creado correctamente.");
            await CargarCatalogosFinancierosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando grupo tributario...");
    }

    [RelayCommand]
    private void GestionarTarifa(GrupoImpuestoDto? grupo)
    {
        if (grupo is null) return;
        _grupoTarifaId = grupo.Id;
        GrupoTarifaNombre = grupo.Nombre;
        var vigente = grupo.Tramos
            .Where(t => t.VigenteHasta is null || t.VigenteHasta >= DateOnly.FromDateTime(_fecha.Ahora.Date))
            .OrderByDescending(t => t.VigenteDesde)
            .FirstOrDefault();
        EsCambioTarifa = vigente is not null;
        NombreTarifaImpuesto = vigente?.Nombre ?? grupo.Nombre;
        PorcentajeTarifaImpuesto = vigente?.Porcentaje;
        VigenteDesdeTarifa = EsCambioTarifa ? _fecha.Ahora.Date.AddDays(1) : _fecha.Ahora.Date;
        VigenteHastaTarifa = null;
        CuentaDebeTarifa = CuentasImpuesto.FirstOrDefault(c => c.Codigo == vigente?.CuentaDebeCodigo);
        CuentaHaberTarifa = CuentasImpuesto.FirstOrDefault(c => c.Codigo == vigente?.CuentaHaberCodigo);
        _dialogos.MostrarDialogoCatalogo(this,
            EsCambioTarifa ? "Programar cambio de tarifa" : "Registrar tarifa inicial",
            $"Grupo tributario: {grupo.Nombre}", ModoDialogoCatalogo.TarifaImpuesto,
            ConfirmarTarifaImpuestoCommand, CancelarDialogoCommand,
            EsCambioTarifa ? "Programar cambio" : "Registrar tarifa");
    }

    [RelayCommand]
    private async Task ConfirmarTarifaImpuestoAsync(CancellationToken ct)
    {
        var desde = VigenteDesdeTarifa?.Date;
        var hasta = VigenteHastaTarifa?.Date;
        var valido = _grupoTarifaId != Guid.Empty
            && !string.IsNullOrWhiteSpace(NombreTarifaImpuesto)
            && PorcentajeTarifaImpuesto is >= 0 and <= 100
            && desde.HasValue
            && (!EsCambioTarifa || desde > _fecha.Ahora.Date)
            && (EsCambioTarifa || CuentaDebeTarifa is not null && CuentaHaberTarifa is not null)
            && (!hasta.HasValue || hasta >= desde);
        if (!valido)
        {
            _navigationStore.MostrarError(EsCambioTarifa && desde <= _fecha.Ahora.Date
                ? "El cambio de tarifa debe iniciar en una fecha posterior a hoy."
                : "Complete nombre, porcentaje, vigencia y cuentas contables. La fecha final no puede ser anterior a la inicial.");
            return;
        }

        var grupoId = _grupoTarifaId;
        var nombre = NombreTarifaImpuesto.Trim();
        var porcentaje = PorcentajeTarifaImpuesto!.Value;
        _navigationStore.ShowConfirmation(
            EsCambioTarifa ? "Confirmar cambio de tarifa" : "Confirmar tarifa inicial",
            $"Se registrará {porcentaje:N2} % para {GrupoTarifaNombre} desde {desde:dd/MM/yyyy}.",
            EsCambioTarifa ? "Programar" : "Registrar",
            new AsyncRelayCommand(token => EjecutarGuardarTarifaAsync(grupoId, nombre, porcentaje,
                desde!.Value, hasta, token)),
            details:
            [
                ("Cuenta debe:", CuentaDebeTarifa?.Codigo ?? "Se conserva"),
                ("Cuenta haber:", CuentaHaberTarifa?.Codigo ?? "Se conserva")
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarGuardarTarifaAsync(Guid grupoId, string nombre, decimal porcentaje,
        DateTime desde, DateTime? hasta, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = EsCambioTarifa
                ? await _mediador.Send(new CambiarTarifaImpuesto(grupoId, nombre, porcentaje,
                    DateOnly.FromDateTime(desde), _sesion.UsuarioId,
                    CuentaDebeTarifa?.Codigo, CuentaHaberTarifa?.Codigo), ct)
                : await _mediador.Send(new AgregarTramoImpuesto(grupoId, nombre, porcentaje,
                    DateOnly.FromDateTime(desde), hasta.HasValue ? DateOnly.FromDateTime(hasta.Value) : null,
                    CuentaDebeTarifa!.Codigo, CuentaHaberTarifa!.Codigo, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.MostrarExito(EsCambioTarifa
                ? "Cambio de tarifa programado correctamente."
                : "Tarifa inicial registrada correctamente.");
            await CargarCatalogosFinancierosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando tarifa tributaria...");
    }
}
