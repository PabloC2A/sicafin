using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;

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
}
