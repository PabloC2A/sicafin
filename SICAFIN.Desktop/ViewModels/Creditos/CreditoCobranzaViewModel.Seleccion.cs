using SICAFIN.Desktop.Presentation;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditoCobranzaViewModel
{
    private readonly IDialogService? _dialogos;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAyudaSocio))]
    private SocioOperativoDto? _socioCobro;
    [ObservableProperty]
    private bool _sinCreditosDelSocio;
    public ObservableCollection<CreditoDto> CreditosParaCobro { get; } = [];
    public bool MostrarAyudaSocio => SocioCobro is null;
    public bool MostrarSelectorCredito => Credito is null;
    public bool PuedeElegirOtroCredito => Credito is not null && CreditosParaCobro.Count > 1;
    private async Task CargarAlternativasAsync(CreditoDto credito, CancellationToken ct)
    {
        try
        {
            if (SocioCobro?.Id != credito.ClienteId)
            {
                SocioCobro = null;
                CreditosParaCobro.Clear();
                var titular = await EnviarAsync(new ConsultarSocioOperativo(credito.ClienteId), ct);
                ct.ThrowIfCancellationRequested();
                if (titular is { EsExitoso: true }) SocioCobro = titular.Valor;
            }
            if (CreditosParaCobro.Count > 0) return;
            var result = await EnviarAsync(new ListarCreditos(credito.ClienteId), ct);
            ct.ThrowIfCancellationRequested();
            if (result is { EsExitoso: true })
            {
                foreach(var item in result.Valor) CreditosParaCobro.Add(item);
                OnPropertyChanged(nameof(PuedeElegirOtroCredito));
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { _navigationStore.RegistrarErrorInesperado(ex,"Consultar alternativas de crédito para cobro"); }
    }
    [RelayCommand]
    private void ElegirOtroCredito()
    {
        if (IsBusy || !PuedeElegirOtroCredito) return;
        Credito = null; MontoCobro = null; MostrarRecibo = false; UltimoCobro = null;
        Banco = string.Empty; Referencia = string.Empty; PermitirExcedente = false;
    }

    [RelayCommand]
    private void ElegirSocio()
    {
        var vigente = CapturarContexto();
        _dialogos?.MostrarSelectorSocio(socio => { if (vigente()) CargarPorSocio(socio); }, SocioCobro?.NumeroDocumento);
    }

    public void CargarPorSocio(SocioOperativoDto socio)
    {
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        _revisionCarga++;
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
            var resultado = await EnviarAsync(new ListarCreditos(socio.Id), ct);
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

    private bool PuedeElegirCredito(CreditoDto? credito) =>
        credito is not null && !IsBusy && !TokenVida.IsCancellationRequested
        && _sesion.Tiene(Permisos.CreditosConsultar)
        && ((credito.PuedeCobrarse && _sesion.Tiene(Permisos.AhorrosOperar))
            || AjustesCobranzaCredito.PuedeRevisar(credito, _sesion));

    [RelayCommand(CanExecute = nameof(PuedeElegirCredito))]
    private void ElegirCredito(CreditoDto? credito)
    {
        if (credito is null || !PuedeElegirCredito(credito)) return;
        Credito = null;
        MostrarRecibo = false;
        UltimoCobro = null;
        PermitirExcedente = false;
        Banco = string.Empty;
        Referencia = string.Empty;
        IniciarCarga(ct => CargarAsync(credito.Id, ct), _navigationStore.MostrarErrorInesperado);
    }
}
