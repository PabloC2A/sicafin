using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed class MovimientoAhorroFila(MovimientoAhorroDto movimiento)
{
    public MovimientoAhorroDto Movimiento { get; } = movimiento;
    public Guid Id => Movimiento.Id;
    public string Tipo => Movimiento.Tipo;
    public decimal Monto => Movimiento.Monto;
    public DateTime Fecha => Movimiento.Fecha;
    public string FechaValorTexto => Movimiento.FechaValor == default ? "—" : Movimiento.FechaValor.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
    public string OperacionTexto => Movimiento.OperacionId is { } id
        ? $"Operación: {id} · Registrado por: {Movimiento.UsuarioId}"
        : $"Sin identificador de operación asociado · Registrado por: {Movimiento.UsuarioId}";
    public string? Descripcion => Movimiento.Descripcion;
    public string? Referencia => Movimiento.Referencia;
    public decimal SaldoPosterior => Movimiento.SaldoPosterior;
    public bool Reversado => Movimiento.Reversado;

    public bool EsCorregible => Id != Guid.Empty
        && !Reversado
        && Tipo is nameof(TipoMovimientoAhorro.Deposito) or nameof(TipoMovimientoAhorro.Retiro);

    public string TipoTexto => Tipo switch
    {
        nameof(TipoMovimientoAhorro.Deposito) => "Depósito",
        nameof(TipoMovimientoAhorro.Retiro) => "Retiro",
        nameof(TipoMovimientoAhorro.ReversoDeposito) => "Reverso de depósito",
        nameof(TipoMovimientoAhorro.ReversoRetiro) => "Reverso de retiro",
        nameof(TipoMovimientoAhorro.TransferenciaSalida) => "Transferencia enviada",
        nameof(TipoMovimientoAhorro.TransferenciaEntrada) => "Transferencia recibida",
        nameof(TipoMovimientoAhorro.Interes) => "Interés",
        nameof(TipoMovimientoAhorro.Retencion) => "Retención tributaria",
        nameof(TipoMovimientoAhorro.Cargo) => "Cargo",
        nameof(TipoMovimientoAhorro.Abandono) => "Saldo abandonado",
        nameof(TipoMovimientoAhorro.Dividendo) => "Dividendo",
        _ => Tipo,
    };

    public string EstadoCorreccion => Reversado
        ? "Este movimiento ya fue deshecho."
        : EsCorregible
            ? "Puede deshacerse o registrarse nuevamente con el monto correcto."
            : "Este tipo de movimiento no se corrige de forma individual.";
}

public sealed partial class AhorroFichaViewModel
{
    [ObservableProperty]
    private MovimientoAhorroFila? _movimientoSeleccionado;

    [ObservableProperty]
    private string _motivoCorreccion = string.Empty;

    [ObservableProperty]
    private decimal? _nuevoMontoCorreccion;

    [ObservableProperty]
    private bool _mostrarAjusteMonto;

    public bool PuedeCorregirMovimientos => Cuenta?.EstaActiva == true && _sesion.Tiene(Permisos.AhorrosCorregir);
    public bool MostrarCorreccion => MovimientoSeleccionado is not null && PuedeCorregirMovimientos;
    public bool MovimientoAdmiteCorreccion => MovimientoSeleccionado?.EsCorregible == true;

    partial void OnMovimientoSeleccionadoChanged(MovimientoAhorroFila? value)
    {
        MotivoCorreccion = string.Empty;
        NuevoMontoCorreccion = value?.Monto;
        MostrarAjusteMonto = false;
        NotificarCorreccion();
    }

    partial void OnMotivoCorreccionChanged(string value) => NotificarComandosCorreccion();
    partial void OnNuevoMontoCorreccionChanged(decimal? value) => AjustarMovimientoCommand.NotifyCanExecuteChanged();

    partial void OnMostrarAjusteMontoChanged(bool value)
    {
        OnPropertyChanged(nameof(TextoAlternarAjuste));
        AjustarMovimientoCommand.NotifyCanExecuteChanged();
    }

    public string TextoAlternarAjuste => MostrarAjusteMonto ? "Cancelar corrección de monto" : "Corregir monto";

    [RelayCommand]
    private void AlternarAjusteMonto()
    {
        MostrarAjusteMonto = !MostrarAjusteMonto;
        if (MostrarAjusteMonto)
            NuevoMontoCorreccion = MovimientoSeleccionado?.Monto;
    }

    private bool PuedeDeshacerMovimiento() =>
        PuedeCorregirMovimientos
        && MovimientoAdmiteCorreccion
        && !string.IsNullOrWhiteSpace(MotivoCorreccion);

    private bool PuedeAjustarMovimiento() =>
        PuedeDeshacerMovimiento()
        && MostrarAjusteMonto
        && NuevoMontoCorreccion is > 0m
        && NuevoMontoCorreccion != MovimientoSeleccionado?.Monto;

    [RelayCommand(CanExecute = nameof(PuedeDeshacerMovimiento))]
    private Task DeshacerMovimientoAsync(CancellationToken ct)
    {
        if (Cuenta is null || MovimientoSeleccionado is null)
            return Task.CompletedTask;

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        var movimiento = MovimientoSeleccionado;
        var motivo = MotivoCorreccion.Trim();
        _navigationStore.ShowConfirmation(
            title: "Deshacer movimiento",
            message: $"Se registrará hoy el reverso del {movimiento.TipoTexto.ToLowerInvariant()} por $ {movimiento.Monto:N2}. El movimiento original se conservará para auditoría.",
            confirmText: "Deshacer movimiento",
            confirmCommand: new AsyncRelayCommand(token => EjecutarCorreccionAsync(
                new DeshacerMovimientoAhorro(cuentaId, movimiento.Id, motivo, _sesion.UsuarioId),
                $"Movimiento de la libreta {numero} deshecho correctamente.", token)),
            isDanger: true,
            details:
            [
                ("Libreta:", numero),
                ("Movimiento:", movimiento.TipoTexto),
                ("Monto:", $"$ {movimiento.Monto:N2}"),
                ("Motivo:", motivo),
            ]);
        return Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeAjustarMovimiento))]
    private Task AjustarMovimientoAsync(CancellationToken ct)
    {
        if (Cuenta is null || MovimientoSeleccionado is null || NuevoMontoCorreccion is not { } nuevoMonto)
            return Task.CompletedTask;

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        var movimiento = MovimientoSeleccionado;
        var motivo = MotivoCorreccion.Trim();
        _navigationStore.ShowConfirmation(
            title: "Corregir monto del movimiento",
            message: $"Se deshará el movimiento original de $ {movimiento.Monto:N2} y se registrará nuevamente por $ {nuevoMonto:N2}, conservando la trazabilidad.",
            confirmText: "Corregir monto",
            confirmCommand: new AsyncRelayCommand(token => EjecutarCorreccionAsync(
                new AjustarMovimientoAhorro(cuentaId, movimiento.Id, nuevoMonto, motivo, _sesion.UsuarioId),
                $"Monto corregido en la libreta {numero}.", token)),
            isDanger: true,
            details:
            [
                ("Libreta:", numero),
                ("Monto anterior:", $"$ {movimiento.Monto:N2}"),
                ("Monto correcto:", $"$ {nuevoMonto:N2}"),
                ("Motivo:", motivo),
            ]);
        return Task.CompletedTask;
    }

    private async Task EjecutarCorreccionAsync<T>(T comando, string mensajeExito, CancellationToken ct)
        where T : MediatR.IRequest<SICAFIN.Domain.Common.Resultado<Guid>>
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(comando, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(mensajeExito, "Corrección registrada");
            MovimientoSeleccionado = null;
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Corrigiendo el movimiento...");
    }

    private void NotificarCorreccion()
    {
        OnPropertyChanged(nameof(MostrarCorreccion));
        OnPropertyChanged(nameof(MovimientoAdmiteCorreccion));
        NotificarComandosCorreccion();
    }

    private void NotificarComandosCorreccion()
    {
        DeshacerMovimientoCommand.NotifyCanExecuteChanged();
        AjustarMovimientoCommand.NotifyCanExecuteChanged();
    }
}
