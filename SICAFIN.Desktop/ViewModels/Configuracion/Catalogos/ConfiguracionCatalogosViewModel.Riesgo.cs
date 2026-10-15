using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    partial void OnCodigoCanastaChanged(string value) => ConfirmarCanastaCommand.NotifyCanExecuteChanged();
    partial void OnNombreCanastaChanged(string value) => ConfirmarCanastaCommand.NotifyCanExecuteChanged();
    partial void OnOrdenCanastaChanged(decimal? value) => ConfirmarCanastaCommand.NotifyCanExecuteChanged();
    partial void OnCodigoRangoChanged(string value) => ConfirmarRangoCommand.NotifyCanExecuteChanged();
    partial void OnNombreRangoChanged(string value) => ConfirmarRangoCommand.NotifyCanExecuteChanged();
    partial void OnDiasDesdeRangoChanged(decimal? value) => ConfirmarRangoCommand.NotifyCanExecuteChanged();
    partial void OnDiasHastaRangoChanged(decimal? value) => ConfirmarRangoCommand.NotifyCanExecuteChanged();
    partial void OnProvisionRangoChanged(decimal? value) => ConfirmarRangoCommand.NotifyCanExecuteChanged();
    partial void OnCanastaRangoSeleccionadaChanged(CanastaMoraDto? value) => ConfirmarRangoCommand.NotifyCanExecuteChanged();

    private bool PuedeConfirmarCanasta() => !Ocupado;
    private bool PuedeConfirmarRango() => !Ocupado;

    private bool ValidarCanasta()
    {
        var codigoValido = !string.IsNullOrWhiteSpace(CodigoCanasta) && CodigoCanasta.Trim().Length <= 20;
        var nombreValido = !string.IsNullOrWhiteSpace(NombreCanasta) && NombreCanasta.Trim().Length <= 100;
        var ordenValido = OrdenCanasta is >= 0 and <= int.MaxValue && OrdenCanasta % 1 == 0;
        AsignarError(nameof(CodigoCanasta), codigoValido ? null : "Ingrese un código de hasta 20 caracteres.");
        AsignarError(nameof(NombreCanasta), nombreValido ? null : "Ingrese un nombre de hasta 100 caracteres.");
        AsignarError(nameof(OrdenCanasta), ordenValido ? null : "El orden debe ser un número entero no negativo.");
        return codigoValido && nombreValido && ordenValido;
    }

    private bool ValidarRango()
    {
        var codigoValido = EsEdicionProvision || !string.IsNullOrWhiteSpace(CodigoRango) && CodigoRango.Trim().Length <= 20;
        var nombreValido = EsEdicionProvision || !string.IsNullOrWhiteSpace(NombreRango) && NombreRango.Trim().Length <= 100;
        var canastaValida = EsEdicionProvision || CanastaRangoSeleccionada is not null;
        var desdeValido = EsEdicionProvision || DiasDesdeRango is null || DiasDesdeRango is >= 0 and <= int.MaxValue && DiasDesdeRango % 1 == 0;
        var hastaValido = EsEdicionProvision || DiasHastaRango is null || DiasHastaRango is >= 0 and <= int.MaxValue && DiasHastaRango % 1 == 0;
        var secuenciaValida = EsEdicionProvision || DiasDesdeRango is null || DiasHastaRango is null || DiasHastaRango >= DiasDesdeRango;
        var provisionValida = ProvisionRango is >= 0 and <= 100;
        AsignarError(nameof(CodigoRango), codigoValido ? null : "Ingrese un código de hasta 20 caracteres.");
        AsignarError(nameof(NombreRango), nombreValido ? null : "Ingrese un nombre de hasta 100 caracteres.");
        AsignarError(nameof(CanastaRangoSeleccionada), canastaValida ? null : "Seleccione una canasta de mora.");
        AsignarError(nameof(DiasDesdeRango), desdeValido ? null : "Use días enteros no negativos.");
        AsignarError(nameof(DiasHastaRango), hastaValido && secuenciaValida ? null : "El límite final debe ser entero y no menor al inicial.");
        AsignarError(nameof(ProvisionRango), provisionValida ? null : "La provisión debe estar entre 0 y 100 %.");
        return codigoValido && nombreValido && canastaValida && desdeValido && hastaValido && secuenciaValida && provisionValida;
    }

    [RelayCommand]
    private void AbrirCanasta()
    {
        CodigoCanasta = string.Empty;
        NombreCanasta = string.Empty;
        DescripcionCanasta = null;
        OrdenCanasta = CanastasMora.Count;
        _dialogos.MostrarDialogoCatalogo(this, "Nueva canasta de mora",
            "Agrupa rangos de atraso según la clasificación institucional.", ModoDialogoCatalogo.CanastaMora,
            ConfirmarCanastaCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarCanasta))]
    private async Task ConfirmarCanastaAsync(CancellationToken ct)
    {
        if (!ValidarCanasta()) return;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearCanastaMora(CodigoCanasta.Trim(), NombreCanasta.Trim(),
                decimal.ToInt32(OrdenCanasta!.Value), DescripcionCanasta?.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Canasta de mora creada correctamente.");
            await CargarCanastasMoraAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando canasta de mora...");
    }

    [RelayCommand]
    private void AbrirRango()
    {
        EsEdicionProvision = false;
        _rangoIdEdicion = Guid.Empty;
        CodigoRango = string.Empty;
        NombreRango = string.Empty;
        DiasDesdeRango = null;
        DiasHastaRango = null;
        ProvisionRango = 0m;
        CanastaRangoSeleccionada = CanastasMora.FirstOrDefault();
        _dialogos.MostrarDialogoCatalogo(this, "Nuevo rango de atraso",
            "Defina los días de mora y el porcentaje de provisión.", ModoDialogoCatalogo.RangoMora,
            ConfirmarRangoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private void EditarProvision(RangoMoraDto? rango)
    {
        if (rango is null) return;
        EsEdicionProvision = true;
        _rangoIdEdicion = rango.Id;
        CodigoRango = rango.Codigo;
        NombreRango = rango.Nombre;
        DiasDesdeRango = rango.DiasDesde;
        DiasHastaRango = rango.DiasHasta;
        ProvisionRango = rango.ProvisionPorcentaje;
        CanastaRangoSeleccionada = CanastasMora.FirstOrDefault(c => c.Id == rango.CanastaId);
        _dialogos.MostrarDialogoCatalogo(this, "Actualizar provisión",
            $"Rango {rango.Codigo} · {rango.Nombre}", ModoDialogoCatalogo.RangoMora,
            ConfirmarRangoCommand, CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarRango))]
    private async Task ConfirmarRangoAsync(CancellationToken ct)
    {
        if (!ValidarRango()) return;
        await EjecutarOperacionAsync(async () =>
        {
            var r = EsEdicionProvision
                ? await _mediador.Send(new ActualizarProvisionRango(_rangoIdEdicion, ProvisionRango!.Value, _sesion.UsuarioId), ct)
                : await _mediador.Send(new CrearRangoMora(CodigoRango.Trim(), NombreRango.Trim(),
                    DiasDesdeRango.HasValue ? decimal.ToInt32(DiasDesdeRango.Value) : null,
                    DiasHastaRango.HasValue ? decimal.ToInt32(DiasHastaRango.Value) : null,
                    ProvisionRango!.Value, CanastaRangoSeleccionada!.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(EsEdicionProvision
                ? "Porcentaje de provisión actualizado."
                : "Rango de atraso creado correctamente.");
            await CargarCanastasMoraAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando rango de atraso...");
    }

    [RelayCommand]
    private async Task CargarCanastasMoraAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {

            await CargaAdministracion.CargarAsync(CanastasMora, token => _mediador.Send(new ListarCanastasMora(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
            await CargaAdministracion.CargarAsync(RangosMora, token => _mediador.Send(new ListarRangosMora(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando tramos de atraso...");
    }
}
