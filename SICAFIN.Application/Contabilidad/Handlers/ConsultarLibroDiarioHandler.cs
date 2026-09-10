using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ConsultarLibroDiarioHandler
    : IManejadorConsulta<ConsultarLibroDiario, IReadOnlyList<Dtos.LineaDiarioDto>>
{
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _cuentas;

    public ConsultarLibroDiarioHandler(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas)
    {
        _asientos = asientos;
        _cuentas = cuentas;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.LineaDiarioDto>>> Handle(
        ConsultarLibroDiario consulta, CancellationToken ct)
    {
        if (consulta.Hasta < consulta.Desde)
            return DomainError.Invalid("La fecha hasta debe ser mayor o igual que desde.");

        var asientos = await _asientos.ListarPublicadosAsync(consulta.Desde, consulta.Hasta, ct);
        var cuentas = await _cuentas.ListarAsync(false, ct);
        var nombres = cuentas.ToDictionary(c => c.Codigo, c => c.Nombre);

        var lineas = asientos
            .OrderBy(a => a.Fecha)
            .ThenBy(a => a.Numero)
            .SelectMany(a => a.Partidas.Select(p => new Dtos.LineaDiarioDto(
                a.Fecha, a.Numero, a.Tipo.ToString(), a.Detalle,
                p.CuentaCodigo,
                nombres.GetValueOrDefault(p.CuentaCodigo, "-"),
                p.Debe, p.Haber, a.Id)))
            .ToList()
            .AsReadOnly();

        return lineas;
    }
}
