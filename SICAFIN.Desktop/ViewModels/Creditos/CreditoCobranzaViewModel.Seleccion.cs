using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditoCobranzaViewModel
{
    private readonly IDialogService? _dialogos;
    [ObservableProperty]
    private ClienteDto? _socioCobro;
    [ObservableProperty]
    private bool _sinCreditosDelSocio;
    public ObservableCollection<CreditoDto> CreditosParaCobro { get; } = [];

    [RelayCommand]
    private void ElegirSocio()
    {
        _dialogos?.MostrarSelectorSocio(CargarPorSocio, SocioCobro?.NumeroDocumento);
    }

    public void CargarPorSocio(ClienteDto socio)
    {
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        IniciarCarga(ct => EjecutarOperacionAsync(async () =>
        {
            SocioCobro = socio;
            Credito = null;
            MontoCobro = null;
            MostrarRecibo = false;
            UltimoCobro = null;
            PermitirExcedente = false;
        Banco = string.Empty;
        Referencia = string.Empty;
            ErrorCarga = null;
            SinCreditosDelSocio = false;
            CreditosParaCobro.Clear();
            var resultado = await _mediador.Send(new ListarCreditos(socio.Id), ct);
            ct.ThrowIfCancellationRequested();
            if (!resultado.EsExitoso)
            {
                ErrorCarga = "No se pudieron consultar los créditos. Vuelva a seleccionar el socio para intentar de nuevo.";
                return;
            }
            foreach (var credito in resultado.Valor.OrderByDescending(c => c.PuedeCobrarse).ThenBy(c => c.NumeroCredito))
                CreditosParaCobro.Add(credito);
            SinCreditosDelSocio = CreditosParaCobro.Count == 0;
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Consultando créditos del socio..."), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void ElegirCredito(CreditoDto credito)
    {
        if (credito is null || !credito.PuedeCobrarse || IsBusy || TokenVida.IsCancellationRequested) return;
        Credito = null;
        MostrarRecibo = false;
        UltimoCobro = null;
        PermitirExcedente = false;
        Banco = string.Empty;
        Referencia = string.Empty;
        IniciarCarga(ct => CargarAsync(credito.Id, ct), _navigationStore.MostrarErrorInesperado);
    }
}