using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed record AlcanceBloqueoOpcion(string Valor, string Nombre, string Ayuda);

public sealed class RetencionFondosFila(RetencionDeFondosDto retencion)
{
    public RetencionDeFondosDto Retencion { get; } = retencion;
    public Guid Id => Retencion.Id;
    public decimal Monto => Retencion.Monto;
    public string Motivo => Retencion.Motivo;
    public bool Gravamen => Retencion.Gravamen;
    public DateOnly Fecha => Retencion.Fecha;
    public DateOnly? FechaLiberacion => Retencion.FechaLiberacion;
    public bool Vigente => Retencion.Vigente;
    public string TipoTexto => Gravamen ? "Gravamen" : "Retención";
    public string EstadoTexto => Vigente ? "Vigente" : "Liberada";
    public string EstadoKind => Vigente ? "warning" : "success";
}

public sealed partial class AhorroFichaViewModel
{
    public ObservableCollection<AlcanceBloqueoOpcion> AlcancesBloqueo { get; } =
    [
        new(nameof(AlcanceDeBloqueo.Creditos), "Depósitos", "Impide que entren fondos por ventanilla."),
        new(nameof(AlcanceDeBloqueo.Debitos), "Retiros", "Impide retiros y otras salidas de ventanilla."),
        new(nameof(AlcanceDeBloqueo.Total), "Depósitos y retiros", "Bloquea completamente la operación de ventanilla."),
    ];

    public ObservableCollection<RetencionFondosFila> RetencionesFondos { get; } = [];

    [ObservableProperty]
    private AlcanceBloqueoOpcion? _alcanceBloqueoSeleccionado;

    [ObservableProperty]
    private string _motivoBloqueo = string.Empty;

    [ObservableProperty]
    private decimal? _montoRetencion;

    [ObservableProperty]
    private string _motivoRetencion = string.Empty;

    [ObservableProperty]
    private bool _retencionConGravamen;

    public bool PuedeGestionarFondos => Cuenta?.EstaActiva == true && _sesion.Tiene(Permisos.AhorrosBloquear);
    public bool HayBloqueoCreditos => Cuenta?.BloqueoDeCreditos == true;
    public bool HayBloqueoDebitos => Cuenta?.BloqueoDeDebitos == true;
    public bool HayAlgunBloqueo => HayBloqueoCreditos || HayBloqueoDebitos;
    public bool HayRetencionesFondos => RetencionesFondos.Count > 0;
    public int RetencionesVigentes => RetencionesFondos.Count(x => x.Vigente);
    public bool PermiteGravamen => Cuenta?.Terminos?.PermiteGravamen == true;
    public decimal LimiteGravamen => Cuenta?.Terminos?.LimiteGravamen ?? 0m;
    public string BloqueoCreditosTexto => HayBloqueoCreditos
        ? $"Depósitos bloqueados: {Cuenta?.MotivoBloqueoDeCreditos}"
        : "Depósitos habilitados";
    public string BloqueoDebitosTexto => HayBloqueoDebitos
        ? $"Retiros bloqueados: {Cuenta?.MotivoBloqueoDeDebitos}"
        : "Retiros habilitados";

    partial void OnAlcanceBloqueoSeleccionadoChanged(AlcanceBloqueoOpcion? value) => NotificarComandosFondos();
    partial void OnMotivoBloqueoChanged(string value) => BloquearCuentaCommand.NotifyCanExecuteChanged();
    partial void OnMontoRetencionChanged(decimal? value) => RetenerFondosCommand.NotifyCanExecuteChanged();
    partial void OnMotivoRetencionChanged(string value) => RetenerFondosCommand.NotifyCanExecuteChanged();
    partial void OnRetencionConGravamenChanged(bool value) => RetenerFondosCommand.NotifyCanExecuteChanged();

    private bool PuedeBloquearCuenta() =>
        PuedeGestionarFondos
        && AlcanceBloqueoSeleccionado is not null
        && !string.IsNullOrWhiteSpace(MotivoBloqueo)
        && MotivoBloqueo.Trim().Length <= 100
        && !EstaBloqueado(AlcanceBloqueoSeleccionado.Valor);

    private bool PuedeDesbloquearCuenta() =>
        PuedeGestionarFondos
        && AlcanceBloqueoSeleccionado is not null
        && EstaBloqueado(AlcanceBloqueoSeleccionado.Valor);

    private bool PuedeRetenerFondos() =>
        PuedeGestionarFondos
        && MontoRetencion is > 0m
        && !string.IsNullOrWhiteSpace(MotivoRetencion)
        && MotivoRetencion.Trim().Length <= 100
        && (!RetencionConGravamen || PermiteGravamen);

    private bool EstaBloqueado(string alcance) => alcance switch
    {
        nameof(AlcanceDeBloqueo.Creditos) => HayBloqueoCreditos,
        nameof(AlcanceDeBloqueo.Debitos) => HayBloqueoDebitos,
        nameof(AlcanceDeBloqueo.Total) => HayBloqueoCreditos && HayBloqueoDebitos,
        _ => false,
    };

    [RelayCommand(CanExecute = nameof(PuedeBloquearCuenta))]
    private Task BloquearCuentaAsync(CancellationToken ct)
    {
        if (Cuenta is null || AlcanceBloqueoSeleccionado is null)
            return Task.CompletedTask;

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        var alcance = AlcanceBloqueoSeleccionado;
        var motivo = MotivoBloqueo.Trim();
        _navigationStore.ShowConfirmation(
            "Bloquear operaciones de la libreta",
            $"Se impedirán {alcance.Nombre.ToLowerInvariant()} en la libreta {numero}. Los intereses y cargos automáticos continuarán ejecutándose.",
            "Aplicar bloqueo",
            new AsyncRelayCommand(token => EjecutarControlFondosAsync(
                new BloquearCuentaAhorro(cuentaId, alcance.Valor, motivo, _sesion.UsuarioId),
                "Bloqueo aplicado correctamente.", token)),
            isDanger: true,
            details: [("Alcance:", alcance.Nombre), ("Motivo:", motivo)]);
        return Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeDesbloquearCuenta))]
    private Task DesbloquearCuentaAsync(CancellationToken ct)
    {
        if (Cuenta is null || AlcanceBloqueoSeleccionado is null)
            return Task.CompletedTask;

        var cuentaId = Cuenta.Id;
        var alcance = AlcanceBloqueoSeleccionado;
        _navigationStore.ShowConfirmation(
            "Restablecer operaciones",
            $"Se habilitarán nuevamente {alcance.Nombre.ToLowerInvariant()} en la libreta {Cuenta.NumeroCuenta}.",
            "Quitar bloqueo",
            new AsyncRelayCommand(token => EjecutarControlFondosAsync(
                new DesbloquearCuentaAhorro(cuentaId, alcance.Valor, _sesion.UsuarioId),
                "Bloqueo retirado correctamente.", token)),
            details: [("Alcance:", alcance.Nombre)]);
        return Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeRetenerFondos))]
    private Task RetenerFondosAsync(CancellationToken ct)
    {
        if (Cuenta is null || MontoRetencion is not { } monto)
            return Task.CompletedTask;

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        var motivo = MotivoRetencion.Trim();
        var tipo = RetencionConGravamen ? "gravamen" : "retención";
        _navigationStore.ShowConfirmation(
            "Retener fondos",
            $"Se registrará un {tipo} por $ {monto:N2}. El saldo contable no cambia, pero el importe dejará de estar disponible para retiros.",
            "Retener fondos",
            new AsyncRelayCommand(token => EjecutarControlFondosAsync(
                new RetenerFondosCuentaAhorro(cuentaId, monto, motivo, _sesion.UsuarioId, RetencionConGravamen),
                $"Fondos retenidos en la libreta {numero}.", token)),
            isDanger: true,
            details: [("Monto:", $"$ {monto:N2}"), ("Tipo:", tipo), ("Motivo:", motivo)]);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task LiberarFondosAsync(RetencionFondosFila fila, CancellationToken ct)
    {
        if (Cuenta is null || !PuedeGestionarFondos || !fila.Vigente)
            return Task.CompletedTask;

        var cuentaId = Cuenta.Id;
        _navigationStore.ShowConfirmation(
            "Liberar fondos retenidos",
            $"Los $ {fila.Monto:N2} volverán a formar parte del saldo disponible de la libreta.",
            "Liberar fondos",
            new AsyncRelayCommand(token => EjecutarControlFondosAsync(
                new LiberarFondosCuentaAhorro(cuentaId, fila.Id, _sesion.UsuarioId),
                "Fondos liberados correctamente.", token)),
            details: [("Tipo:", fila.TipoTexto), ("Monto:", $"$ {fila.Monto:N2}"), ("Motivo original:", fila.Motivo)]);
        return Task.CompletedTask;
    }

    private async Task EjecutarControlFondosAsync<T>(T comando, string mensajeExito, CancellationToken ct)
        where T : IRequest<Resultado<Guid>>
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
            _navigationStore.MostrarExito(mensajeExito, "Control de fondos actualizado");
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando el control de fondos...");
    }

    private void CargarControlDeFondos(CuentaAhorroDto? cuenta)
    {
        AlcanceBloqueoSeleccionado ??= AlcancesBloqueo[0];
        MotivoBloqueo = string.Empty;
        MontoRetencion = null;
        MotivoRetencion = string.Empty;
        RetencionConGravamen = false;

        RetencionesFondos.Clear();
        foreach (var retencion in cuenta?.Retenciones?.OrderByDescending(x => x.Fecha)
                     ?? Enumerable.Empty<RetencionDeFondosDto>())
            RetencionesFondos.Add(new RetencionFondosFila(retencion));

        OnPropertyChanged(nameof(PuedeGestionarFondos));
        OnPropertyChanged(nameof(HayBloqueoCreditos));
        OnPropertyChanged(nameof(HayBloqueoDebitos));
        OnPropertyChanged(nameof(HayAlgunBloqueo));
        OnPropertyChanged(nameof(HayRetencionesFondos));
        OnPropertyChanged(nameof(RetencionesVigentes));
        OnPropertyChanged(nameof(PermiteGravamen));
        OnPropertyChanged(nameof(LimiteGravamen));
        OnPropertyChanged(nameof(BloqueoCreditosTexto));
        OnPropertyChanged(nameof(BloqueoDebitosTexto));
        NotificarComandosFondos();
    }

    private void NotificarComandosFondos()
    {
        BloquearCuentaCommand.NotifyCanExecuteChanged();
        DesbloquearCuentaCommand.NotifyCanExecuteChanged();
        RetenerFondosCommand.NotifyCanExecuteChanged();
    }
}
