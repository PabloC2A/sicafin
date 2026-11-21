using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Application.Common.Autorizacion;

public sealed record AutorizacionDeEscritura(SesionDto Sesion, Func<bool> SigueVigente, Func<Action, bool> Confirmar, Action Revocar);

public sealed class ContextoAutorizacionDeEscritura
{
    private readonly AsyncLocal<AutorizacionDeEscritura?> _actual = new();
    public AutorizacionDeEscritura? Actual => _actual.Value;

    public async Task<T> EjecutarAsync<T>(AutorizacionDeEscritura autorizacion, Func<Task<T>> ejecutar)
    {
        var anterior = _actual.Value;
        _actual.Value = autorizacion;
        try { return await ejecutar(); }
        finally { _actual.Value = anterior; }
    }
}

public sealed class SesionRevocadaAntesDeGuardarException()
    : Exception("La sesión perdió vigencia antes de guardar la operación. Inicie sesión nuevamente.");
