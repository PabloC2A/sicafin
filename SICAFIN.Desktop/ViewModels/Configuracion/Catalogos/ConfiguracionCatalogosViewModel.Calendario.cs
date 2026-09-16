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
    private async Task CargarFeriadosAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando feriados...";
            var r = await _mediador.Send(new ListarFeriados(), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Feriados.Clear();
            foreach (var f in r.Valor) Feriados.Add(f);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void AbrirFormFeriado() { NombreFeriado = string.Empty; FechaFeriadoDesde = DateTimeOffset.Now; FechaFeriadoHasta = DateTimeOffset.Now; Error = null; MostrarFormFeriado = true; }

    [RelayCommand]
    private void CerrarFormFeriado() { MostrarFormFeriado = false; Error = null; }

    [RelayCommand]
    private async Task CrearFeriadoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (string.IsNullOrWhiteSpace(NombreFeriado)) { Error = "El nombre del feriado es obligatorio."; return; }
        try
        {
            Ocupado = true;
            MensajeCarga = "Guardando feriado...";
            var desde = DateOnly.FromDateTime(FechaFeriadoDesde.DateTime);
            var hasta = DateOnly.FromDateTime(FechaFeriadoHasta.DateTime);
            var r = await _mediador.Send(new CrearFeriado(NombreFeriado, desde, hasta, _sesion.UsuarioId, null, null), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Feriado registrado correctamente.";
            MostrarFormFeriado = false;
            await CargarFeriadosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DesactivarFeriadoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (FeriadoSeleccionado is null) { Error = "Seleccione un feriado para desactivar."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarFeriado(FeriadoSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Feriado desactivado.";
            FeriadoSeleccionado = null;
            await CargarFeriadosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
