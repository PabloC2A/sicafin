using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed record GaranteCarteraFila(GaranteDto Garante, int IndiceReal)
{
    public string Nombres => Garante.Nombres;
    public string Cedula => Garante.Cedula;
    public string Tipo => Garante.Tipo;
    public string Estado => Garante.Estado;
    public decimal Cobertura => Garante.MontoGarantia;
    public decimal Ejecutado => Garante.MontoEjecutado;
    public bool Activo => Estado == nameof(SICAFIN.Domain.Creditos.EstadoGarante.Activo);
    public string EstadoKind => Estado switch { nameof(SICAFIN.Domain.Creditos.EstadoGarante.Activo) => "success", nameof(SICAFIN.Domain.Creditos.EstadoGarante.Retirado) => "cancelled", nameof(SICAFIN.Domain.Creditos.EstadoGarante.Ejecutado) => "warning", _ => "info" };
}

public sealed partial class GarantesCarteraPresenter
{
    public ObservableCollection<GaranteCarteraFila> FilasGarantes { get; } = [];
    public ObservableCollection<GaranteCarteraFila> GarantesActivos { get; } = [];
    [ObservableProperty] private GaranteCarteraFila? _garanteSeleccionado;
    [ObservableProperty] private MedioPagoDto? _medioCobroGarante;
    public System.Collections.Generic.IReadOnlyList<MedioPagoDto> MediosCobro => Contexto.MediosPago;
    public string ContextoCobro => MedioCobroGarante?.EsEfectivo == true
        ? Contexto.TurnoActivo is { EstaAbierto: true } ? "Turno del operador abierto" : "Sin turno abierto para cobrar efectivo"
        : "El medio seleccionado no mueve caja.";
    partial void OnMedioCobroGaranteChanged(MedioPagoDto? value) { OnPropertyChanged(nameof(ContextoCobro)); EjecutarGaranteCommand.NotifyCanExecuteChanged(); }
    public bool PuedeCobrarGarante => PuedeUsarCredito && Credito?.PuedeCobrarse == true && Sesion.Tiene(Permisos.CreditosAprobar);
    partial void OnGaranteSeleccionadoChanged(GaranteCarteraFila? value) => IndiceGarante = value?.IndiceReal ?? -1;
    public void NotificarDisponibilidad()
    {
        OnPropertyChanged(nameof(PuedeUsarCredito)); OnPropertyChanged(nameof(PuedeGestionarGarantes)); OnPropertyChanged(nameof(PuedeCobrarGarante));
        OnPropertyChanged(nameof(MediosCobro)); OnPropertyChanged(nameof(ContextoCobro));
        AgregarGaranteCommand.NotifyCanExecuteChanged(); EjecutarGaranteCommand.NotifyCanExecuteChanged();
    }
    private void CargarFilasGarantes()
    {
        FilasGarantes.Clear(); GarantesActivos.Clear(); GaranteSeleccionado = null; IndiceGarante = -1;
        MedioCobroGarante = Contexto.MediosPago.FirstOrDefault(m => m.Id == MedioCobroGarante?.Id)
            ?? Contexto.MediosPago.FirstOrDefault(m => m.EsEfectivo) ?? (Contexto.MediosPago.Count > 0 ? Contexto.MediosPago[0] : null);
        if (Credito is null) return;
        foreach (var fila in Credito.Garantes.Select((g, i) => new GaranteCarteraFila(g, g.IndiceOriginal >= 0 ? g.IndiceOriginal : i)).OrderBy(g => g.Nombres))
        {
            FilasGarantes.Add(fila); if (fila.Activo) GarantesActivos.Add(fila);
        }
    }
    [RelayCommand]
    private Task RetirarGaranteAsync(GaranteCarteraFila fila, CancellationToken ct)
    {
        if (!PuedeGestionarGarantes || Credito is null || !fila.Activo || !FilasGarantes.Contains(fila)) return Task.CompletedTask;
        var credito = Credito;
        Navigation.ShowConfirmation("Retirar garante de la solicitud",
            $"Se retirará a {fila.Nombres} del crédito {credito.NumeroCredito}. El registro se conservará con estado Retirado; no se elimina su historial.", "Retirar garante",
            CrearAccionGarante(new RetirarGarante(credito.Id, fila.IndiceReal, UsuarioActual()), credito.Id, Permisos.CreditosSolicitar,
                "Garante retirado de la solicitud. Se conserva su historial."), true,
            [("Crédito:", credito.NumeroCredito), ("Garante:", fila.Nombres), ("Identificación:", fila.Cedula), ("Cobertura:", $"$ {fila.Cobertura:N2}")]);
        return Task.CompletedTask;
    }
    private IAsyncRelayCommand CrearAccionGarante(IRequest<Resultado<Guid>> comando, Guid creditoId, string permiso,
        string exito, Action? alCompletar = null, Guid? turnoRevisado = null)
    {
        bool registrado = false;
        return CrearConfirmacionVigente(async ct =>
        {
            if (registrado || !PuedeUsarCredito || Credito?.Id != creditoId || !Sesion.Tiene(permiso)) return;
            await EjecutarOperacionAsync(async () =>
            {
                if (turnoRevisado.HasValue)
                {
                    var turno = await EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), ct);
                    if (!turno.EsExitoso || turno.Valor is not { EstaAbierto: true } || turno.Valor.Id != turnoRevisado)
                    { Navigation.MostrarError("El turno cambió o ya no está abierto. Actualice y revise nuevamente el cobro."); return; }
                }
                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso) { Navigation.MostrarErrores(r.Errores); return; }
                registrado = true; Navigation.CloseModal(); Navigation.MostrarExito(exito); alCompletar?.Invoke();
                await RecargarCreditoAsync(creditoId, ct);
            }, Navigation.MostrarErrorInesperado);
        });
    }
}
