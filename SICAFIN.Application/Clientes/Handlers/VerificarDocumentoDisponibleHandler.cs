using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
namespace SICAFIN.Application.Clientes.Handlers;
internal sealed class VerificarDocumentoDisponibleHandler(IClienteRepositorio clientes) : IManejadorConsulta<VerificarDocumentoDisponible, bool>
{
    public async Task<Resultado<bool>> Handle(VerificarDocumentoDisponible consulta, CancellationToken ct)
    {
        if (!Enum.TryParse<TipoDocumento>(consulta.TipoDocumento, true, out var tipo) || !Enum.IsDefined(tipo) || string.IsNullOrWhiteSpace(consulta.Numero))
            return DomainError.Invalid("Documento no válido.");
        var numero = consulta.Numero.Trim();
        return await clientes.ObtenerPorDocumentoAsync(numero, ct) is null
            && await clientes.ObtenerPorIdentificadorAsync(tipo, numero, ct) is null;
    }
}
