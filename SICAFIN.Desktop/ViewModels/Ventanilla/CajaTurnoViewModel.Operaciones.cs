using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Personal.Consultas;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Operaciones transaccionales de ventanilla:
/// cargar catalogos, abrir/cerrar turno y registrar movimientos de caja.
/// </summary>
public sealed partial class CajaTurnoViewModel
{
    [RelayCommand]
    private async Task CargarCatalogosAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando terminales de caja y cajeros...";

            var rCajas = await _mediador.Send(new ListarCajas(true), ct);
            if (rCajas.EsExitoso)
            {
                Cajas.Clear();
                foreach (var c in rCajas.Valor) Cajas.Add(c);
                if (CajaSeleccionadaId == Guid.Empty && Cajas.Count > 0)
                    CajaSeleccionadaId = Cajas[0].Id;
            }

            var rPersonal = await _mediador.Send(new ListarPersonal(true), ct);
            if (rPersonal.EsExitoso)
            {
                Personal.Clear();
                foreach (var p in rPersonal.Valor) Personal.Add(p);
                if (CajeroSeleccionadoId == Guid.Empty && Personal.Count > 0)
                    CajeroSeleccionadoId = Personal[0].Id;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task RefrescarTurnoActivoAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarTurnos(CajaSeleccionadaId == Guid.Empty ? null : CajaSeleccionadaId, true), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            TurnoAbierto = r.Valor.FirstOrDefault(t => t.Estado == "Abierto");
            Aviso = TurnoAbierto is null
                ? "Sin turno activo. Abra la ventanilla para comenzar operaciones."
                : $"Turno abierto — Saldo en sistema: ";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task AbrirTurnoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (CajaSeleccionadaId == Guid.Empty) { Error = "Seleccione una caja para abrir el turno."; return; }
        if (CajeroSeleccionadoId == Guid.Empty) { Error = "Seleccione el cajero responsable del turno."; return; }
        try
        {
            Ocupado = true;
            MensajeCarga = "Abriendo turno de ventanilla...";
            var r = await _mediador.Send(new AbrirTurno(CajaSeleccionadaId, CajeroSeleccionadoId, FondoInicial, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Turno abierto correctamente con fondo de .";
            FondoInicial = 0m;
            await RefrescarTurnoActivoAsync(ct);
            ActivarTab(1);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task RegistrarMovimientoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (TurnoAbierto is null) { Error = "No hay turno abierto. Abra la ventanilla primero."; return; }
        if (MontoMovimiento <= 0m) { Error = "El monto debe ser mayor a cero."; return; }
        try
        {
            Ocupado = true;
            MensajeCarga = "Registrando movimiento...";
            var r = await _mediador.Send(
                new RegistrarMovimientoTurno(TurnoAbierto.Id, TipoMovimiento, MontoMovimiento, _sesion.UsuarioId, DescripcionMovimiento), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Movimiento de {TipoMovimiento} registrado: .";
            MontoMovimiento = 0m;
            DescripcionMovimiento = null;
            await RefrescarTurnoActivoAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CerrarTurnoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (TurnoAbierto is null) { Error = "No hay turno abierto para cerrar."; return; }
        try
        {
            Ocupado = true;
            MensajeCarga = "Cerrando turno y registrando arqueo...";
            var r = await _mediador.Send(new CerrarTurno(TurnoAbierto.Id, ConteoFisico, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            var diff = DiferenciaArqueo;
            Aviso = diff == 0m
                ? "Turno cerrado. Arqueo cuadrado sin diferencias."
                : $"Turno cerrado. Diferencia de arqueo:  ({(diff > 0 ? "Faltante" : "Sobrante")}).";
            ConteoFisico = 0m;
            await RefrescarTurnoActivoAsync(ct);
            ActivarTab(3);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
