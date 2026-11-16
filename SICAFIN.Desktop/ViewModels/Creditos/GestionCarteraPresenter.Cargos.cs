using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class GestionCarteraPresenter
{
    [RelayCommand(CanExecute = nameof(PuedeAplicarCargoCredito))]
    private async Task AplicarCargoCreditoAsync(CancellationToken ct)
    {
        if (!PuedeAplicarCargoCredito()) return;
        if (Credito is null)
        {
            Navigation.MostrarError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarCargoCredito())
        {
            AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
            return;
        }

        var catalogo = CargosCatalogo.First(c => c.Id == CargoCreditoCatalogoId);

        if (!Enum.TryParse<TipoCargoCredito>(CargoCreditoTipo, out var tipo))
        {
            Navigation.MostrarError("Elija un cargo válido.");
            return;
        }

        if (!Enum.TryParse<MomentoCargoCredito>(CargoCreditoMomento, out var momento))
        {
            Navigation.MostrarError("Elija cuándo se cobra el cargo.");
            return;
        }

        if (momento == MomentoCargoCredito.Cuota && CargoCreditoCuota <= 0)
        {
            Navigation.MostrarError("El cargo por cuota exige número de cuota.");
            return;
        }

        var monto = CargoCreditoMonto;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new AplicarCargoCredito(
                Credito.Id, catalogo.Id, catalogo.Nombre, tipo, momento,
                montoValor, UsuarioActual(),
                momento == MomentoCargoCredito.Cuota ? CargoCreditoCuota : null), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito($"Cargo '{catalogo.Nombre}' aplicado al crédito.");
            CargoCreditoMonto = null;
            await CargarGestionVigenteAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Aplicando cargo al crédito...");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCredito))]
    private async Task AnularCargoCreditoAsync(int indice, CancellationToken ct)
    {
        if (!PuedeGestionarCredito) return;
        if (Credito is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        Navigation.ShowConfirmation(
            title: "Anular cargo del crédito",
            message: "¿Confirma anular el cargo? Solo cargos pendientes.",
            confirmText: "Anular",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarAnularCargoCreditoAsync(creditoId, indice, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarAnularCargoCreditoAsync(Guid creditoId, int indice, CancellationToken ct)
    {
        if (!PuedeGestionarCredito) return;
        Navigation.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new AnularCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Cargo del crédito anulado.");
            await CargarGestionVigenteAsync(ct);
        }, Navigation.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCredito))]
    private async Task ExonerarCargoCreditoAsync(int indice, CancellationToken ct)
    {
        if (!PuedeGestionarCredito) return;
        if (Credito is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        Navigation.ShowConfirmation(
            title: "Exonerar cargo del crédito",
            message: "¿Confirma exonerar el cargo? Solo cargos pendientes.",
            confirmText: "Exonerar",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarExonerarCargoCreditoAsync(creditoId, indice, token)),
            isDanger: false);
        await Task.CompletedTask;
    }

    private async Task EjecutarExonerarCargoCreditoAsync(Guid creditoId, int indice, CancellationToken ct)
    {
        if (!PuedeGestionarCredito) return;
        Navigation.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ExonerarCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Cargo del crédito exonerado.");
            await CargarGestionVigenteAsync(ct);
        }, Navigation.MostrarErrorInesperado);
    }

}
