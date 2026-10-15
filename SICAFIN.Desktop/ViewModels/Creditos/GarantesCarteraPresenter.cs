using MediatR;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Navigation.Services;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Ejecución de garantes solidarios sobre el saldo del crédito.
/// </summary>
public sealed partial class GarantesCarteraPresenter : AccionCarteraPresenter
{
    private readonly IDialogService _dialogos;

    public GarantesCarteraPresenter(IMediator mediador, SesionActual sesion,
        NavigationStore navigationStore, IContextoAccionesCartera contexto, IDialogService dialogos)
        : base(mediador, sesion, navigationStore, contexto)
    {
        _dialogos = dialogos;
    }

    [ObservableProperty]
    private bool _garanteExterno;

    [ObservableProperty]
    private ClienteDto? _socioGarante;

    [ObservableProperty]
    private string _nombresGaranteExterno = string.Empty;

    [ObservableProperty]
    private string _cedulaGaranteExterno = string.Empty;

    [ObservableProperty]
    private decimal? _montoNuevaGarantia;

    public bool PuedeGestionarGarantes =>
        Credito?.PuedeAprobarse == true && Sesion.Tiene(Permisos.CreditosSolicitar);

    public string SocioGaranteTexto => SocioGarante is null
        ? "Ningún socio seleccionado"
        : $"{SocioGarante.NombreCompleto} · {SocioGarante.NumeroDocumento}";

    [ObservableProperty]
    private decimal? _montoEjecucionGarante;

    [ObservableProperty]
    private int _indiceGarante;

    partial void OnMontoEjecucionGaranteChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoEjecucionGarante), ValidarMontoEjecucion);
        EjecutarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnIndiceGaranteChanged(int value)
    {
        RevalidarSiTieneError(nameof(IndiceGarante), ValidarIndiceGarante);
        EjecutarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnGaranteExternoChanged(bool value)
    {
        LimpiarErroresAlta();
        AgregarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnSocioGaranteChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(SocioGaranteTexto));
        RevalidarSiTieneError(nameof(SocioGarante), ValidarAltaGarante);
        AgregarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNombresGaranteExternoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombresGaranteExterno), ValidarAltaGarante);
        AgregarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnCedulaGaranteExternoChanged(string value)
    {
        RevalidarSiTieneError(nameof(CedulaGaranteExterno), ValidarAltaGarante);
        AgregarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoNuevaGarantiaChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoNuevaGarantia), ValidarAltaGarante);
        AgregarGaranteCommand.NotifyCanExecuteChanged();
    }

    public override void NotificarCreditoActualizado()
    {
        base.NotificarCreditoActualizado();
        OnPropertyChanged(nameof(PuedeGestionarGarantes));
        AgregarGaranteCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeAgregarGarante() => PuedeGestionarGarantes;

    [RelayCommand]
    private void ElegirSocioGarante() => _dialogos.MostrarSelectorSocio(socio => SocioGarante = socio);

    private bool ValidarAltaGarante()
    {
        var montoValido = MontoNuevaGarantia is > 0m;
        AsignarError(nameof(MontoNuevaGarantia), montoValido ? null : "Ingrese un monto de garantía mayor a cero.");

        if (GaranteExterno)
        {
            var nombresValidos = !string.IsNullOrWhiteSpace(NombresGaranteExterno);
            var cedulaValida = !string.IsNullOrWhiteSpace(CedulaGaranteExterno);
            AsignarError(nameof(NombresGaranteExterno), nombresValidos ? null : "Ingrese los nombres del garante externo.");
            AsignarError(nameof(CedulaGaranteExterno), cedulaValida ? null : "Ingrese la identificación del garante externo.");
            AsignarError(nameof(SocioGarante), null);
            return montoValido && nombresValidos && cedulaValida;
        }

        var socioValido = SocioGarante is { EstaActivo: true } && SocioGarante.Id != Credito?.ClienteId;
        AsignarError(nameof(SocioGarante), socioValido
            ? null
            : SocioGarante?.Id == Credito?.ClienteId
                ? "El titular del crédito no puede ser su propio garante."
                : "Seleccione un socio activo como garante.");
        AsignarError(nameof(NombresGaranteExterno), null);
        AsignarError(nameof(CedulaGaranteExterno), null);
        return montoValido && socioValido;
    }

    private void LimpiarErroresAlta()
    {
        AsignarError(nameof(SocioGarante), null);
        AsignarError(nameof(NombresGaranteExterno), null);
        AsignarError(nameof(CedulaGaranteExterno), null);
    }

    [RelayCommand(CanExecute = nameof(PuedeAgregarGarante))]
    private async Task AgregarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || !PuedeGestionarGarantes)
        {
            Navigation.MostrarError("Los garantes solo se modifican mientras el crédito está solicitado.");
            return;
        }

        if (!ValidarAltaGarante())
        {
            AgregarGaranteCommand.NotifyCanExecuteChanged();
            return;
        }

        var creditoId = Credito.Id;
        var monto = MontoNuevaGarantia!.Value;
        var nombre = GaranteExterno ? NombresGaranteExterno.Trim() : SocioGarante!.NombreCompleto;
        Navigation.ShowConfirmation(
            title: "Agregar garante",
            message: $"¿Confirma agregar a {nombre} como garante por $ {monto:N2}?",
            confirmText: "Agregar garante",
            confirmCommand: new AsyncRelayCommand(token => EjecutarAltaGaranteAsync(creditoId, monto, token)),
            isDanger: false,
            details: [("Garante:", nombre), ("Cobertura:", $"$ {monto:N2}")]);
        await Task.CompletedTask;
    }

    private async Task EjecutarAltaGaranteAsync(Guid creditoId, decimal monto, CancellationToken ct)
    {
        Navigation.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var comando = GaranteExterno
                ? new AgregarGarante(creditoId, Guid.Empty, monto, UsuarioActual(), TipoGarante.Externo,
                    NombresGaranteExterno.Trim(), CedulaGaranteExterno.Trim())
                : new AgregarGarante(creditoId, SocioGarante!.Id, monto, UsuarioActual());
            var r = await Mediador.Send(comando, ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            var recarga = await Mediador.Send(new ObtenerCredito(creditoId), ct);
            if (recarga.EsExitoso)
                Contexto.ActualizarCredito(recarga.Valor);

            SocioGarante = null;
            NombresGaranteExterno = string.Empty;
            CedulaGaranteExterno = string.Empty;
            MontoNuevaGarantia = null;
            Navigation.MostrarExito("Garante agregado a la solicitud de crédito.");
        }, Navigation.MostrarErrorInesperado, mensaje: "Agregando garante a la solicitud...");
    }

    private bool PuedeEjecutarGarante() =>
        ObtenerError(nameof(MontoEjecucionGarante)) is null
        && ObtenerError(nameof(IndiceGarante)) is null;

    private bool ValidarMontoEjecucion()
    {
        return ValidarMontoPositivo(MontoEjecucionGarante, nameof(MontoEjecucionGarante), "monto a ejecutar");
    }

    private bool ValidarIndiceGarante()
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            AsignarError(nameof(IndiceGarante), null);
            return true;
        }

        bool valido = IndiceGarante >= 0 && IndiceGarante < Credito.Garantes.Count;
        AsignarError(nameof(IndiceGarante), valido ? null : "Elija la persona que respalda.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeEjecutarGarante))]
    private async Task EjecutarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            Navigation.MostrarError("El crédito no posee garantes solidarios para ejecutar.");
            return;
        }

        bool valido = ValidarMontoEjecucion();
        valido &= ValidarIndiceGarante();
        if (!valido)
        {
            EjecutarGaranteCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = Contexto.MediosPago.FirstOrDefault(m => m.EsEfectivo)
            ?? (Contexto.MediosPago.Count > 0 ? Contexto.MediosPago[0] : null);
        if (medio is null)
        {
            Navigation.MostrarError("No hay formas de pago disponibles.");
            return;
        }

        if (medio.EsEfectivo && Contexto.TurnoActivo is null)
        {
            Navigation.MostrarError("El cobro en efectivo necesita un turno de caja abierto.");
            return;
        }

        var monto = MontoEjecucionGarante;
        if (monto is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var indice = IndiceGarante;
        var montoValor = monto.Value;
        Navigation.ShowConfirmation(
            title: "Confirmar cobro al respaldo",
            message: $"¿Confirma cobrar $ {montoValor:N2} al respaldo solidario y aplicarlo a la deuda del crédito {numero}?",
            confirmText: "Confirmar cobro",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCobroGaranteAsync(creditoId, indice, montoValor, medio.Id, medio.EsEfectivo, token)),
            isDanger: true,
            details: [("Crédito:", numero), ("Monto:", $"$ {montoValor:N2}"), ("Respaldo:", $"N.º {indice + 1}")]);
        await Task.CompletedTask;
    }

    private async Task EjecutarCobroGaranteAsync(Guid creditoId, int indice, decimal monto, Guid medioId, bool esEfectivo, CancellationToken ct)
    {
        Navigation.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var turnoId = TurnoCaja.TurnoIdParaEfectivo(Contexto.TurnoActivo, esEfectivo);
            var r = await Mediador.Send(new EjecutarGarante(
                creditoId, indice, monto, medioId, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito($"Respaldo cobrado por $ {monto:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = null;
            var recarga = await Mediador.Send(new ObtenerCredito(creditoId), ct);
            if (recarga.EsExitoso)
            {
                Contexto.ActualizarCredito(recarga.Valor);
            }
        }, Navigation.MostrarErrorInesperado, mensaje: "Ejecutando cobro al garante solidario...");
    }
}
