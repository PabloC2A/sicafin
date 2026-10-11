using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ConsultarLibroDiarioHandler(
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas)
    : IManejadorConsulta<ConsultarLibroDiario, IReadOnlyList<Dtos.LineaDiarioDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.LineaDiarioDto>>> Handle(
        ConsultarLibroDiario consulta, CancellationToken ct)
    {
        if (consulta.Hasta < consulta.Desde)
            return DomainError.Invalid("La fecha hasta debe ser mayor o igual que desde.");

        var listaAsientos = await asientos.ListarPublicadosAsync(consulta.Desde, consulta.Hasta, ct);
        var listaCuentas = await cuentas.ListarAsync(false, ct);
        var nombres = listaCuentas.ToDictionary(c => c.Codigo, c => c.Nombre);

        var lineas = listaAsientos
            .OrderBy(a => a.Fecha)
            .ThenBy(a => a.Numero)
            .SelectMany(a => a.Partidas.Select(p => new Dtos.LineaDiarioDto(
                a.Fecha, a.Numero, a.Tipo.ToString(), a.Detalle,
                p.CuentaCodigo,
                nombres.GetValueOrDefault(p.CuentaCodigo, "-"),
                p.Debe, p.Haber, a.Id, a.EsManual, a.EsReversado)))
            .ToList()
            .AsReadOnly();

        return lineas;
    }
}
