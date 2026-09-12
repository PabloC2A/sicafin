using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ConsultarBalanceComprobacionHandler(
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas)
    : IManejadorConsulta<ConsultarBalanceComprobacion, IReadOnlyList<Dtos.BalanceLineaDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.BalanceLineaDto>>> Handle(
        ConsultarBalanceComprobacion consulta, CancellationToken ct)
    {
        if (consulta.Mes is < 1 or > 12)
            return DomainError.Invalid("El mes no es válido.");

        var desde = new DateOnly(consulta.Anio, consulta.Mes, 1);
        var hasta = desde.AddMonths(1).AddDays(-1);

        var listaAsientos = await asientos.ListarPublicadosAsync(desde, hasta, ct);
        var listaCuentas = await cuentas.ListarAsync(false, ct);
        var nombres = listaCuentas
            .Where(c => c.Posteable)
            .ToDictionary(c => c.Codigo, c => c.Nombre);

        var lineas = listaAsientos
            .SelectMany(a => a.Partidas)
            .GroupBy(p => p.CuentaCodigo)
            .Select(g =>
            {
                var debe = g.Sum(p => p.Debe);
                var haber = g.Sum(p => p.Haber);
                var saldo = debe - haber;
                return new Dtos.BalanceLineaDto(
                    g.Key,
                    nombres.GetValueOrDefault(g.Key, "—"),
                    debe, haber,
                    saldo > 0 ? saldo : 0,
                    saldo < 0 ? -saldo : 0);
            })
            .OrderBy(l => l.CuentaCodigo)
            .ToList()
            .AsReadOnly();

        return lineas;
    }
}
