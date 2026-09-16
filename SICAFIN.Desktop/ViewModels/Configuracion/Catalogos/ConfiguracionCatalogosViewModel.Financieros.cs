using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    [RelayCommand]
    private async Task CargarMediosCargosAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando medios de pago y cargos...";
            var rM = await _mediador.Send(new ListarMediosPago(), ct);
            if (rM.EsExitoso) { MediosPago.Clear(); foreach (var m in rM.Valor) MediosPago.Add(m); }
            var rC = await _mediador.Send(new ListarCargos(), ct);
            if (rC.EsExitoso) { Cargos.Clear(); foreach (var c in rC.Valor) Cargos.Add(c); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void AbrirFormMedio() { NombreMedioPago = string.Empty; DescripcionMedioPago = null; EsEfectivo = false; MostrarFormMedio = true; }

    [RelayCommand]
    private void CerrarFormMedio() { MostrarFormMedio = false; Error = null; }

    [RelayCommand]
    private async Task CrearMedioPagoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (string.IsNullOrWhiteSpace(NombreMedioPago)) { Error = "El nombre es obligatorio."; return; }
        try
        {
            Ocupado = true;
            MensajeCarga = "Guardando medio de pago...";
            var r = await _mediador.Send(new CrearMedioPago(NombreMedioPago, EsEfectivo, _sesion.UsuarioId, 0, DescripcionMedioPago), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Medio de pago registrado correctamente.";
            MostrarFormMedio = false;
            await CargarMediosCargosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DesactivarMedioPagoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (MedioPagoSeleccionado is null) { Error = "Seleccione un medio de pago."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarMedioPago(MedioPagoSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Medio de pago desactivado.";
            MedioPagoSeleccionado = null;
            await CargarMediosCargosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}

