using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Socios;

public sealed partial class SocioFichaViewModel
{
    private CancellationTokenSource? _contextoFicha;
    private CancellationToken TokenFicha => _contextoFicha?.Token ?? TokenVida;
    private long _revisionFicha;
    private Guid? _socioContexto;

    private void IniciarContextoFicha(Guid socioId, CancellationToken ct)
    {
        if (_socioContexto != socioId && _navigationStore.CurrentModalViewModel is SocioDialogViewModel d && ReferenceEquals(d.Padre, this))
            _navigationStore.CloseModal();
        _contextoFicha?.Cancel();
        _contextoFicha?.Dispose();
        _contextoFicha = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        _revisionFicha++;
        _socioContexto = socioId;
    }

    internal Func<bool> CapturarContextoFicha()
    {
        var revision = _revisionFicha;
        var version = _sesion.Version;
        var vida = TokenVida;
        var ficha = TokenFicha;
        return () => !vida.IsCancellationRequested && !ficha.IsCancellationRequested
            && revision == _revisionFicha && version == _sesion.Version;
    }

    private async Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var vigente = CapturarContextoFicha();
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is SocioDialogViewModel d && ReferenceEquals(d.Padre, this);
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenFicha);
        return await SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => vigente() && (!vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel)), TokenVida, ligada.Token);
    }

    private IAsyncRelayCommand CrearConfirmacionSocio(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContextoFicha();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => vigente() && !IsBusy, TokenFicha);
    }

    protected override void AlDesactivar()
    {
        _contextoFicha?.Cancel();
        _contextoFicha?.Dispose();
        _contextoFicha = null;
        _revisionFicha++;
        MostrarDatosSensibles = false;
        _historial?.ReiniciarParaSocio();
    }
}
