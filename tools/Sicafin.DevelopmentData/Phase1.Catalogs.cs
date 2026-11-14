using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Catalogos;

internal sealed partial class Phase1
{
    private async Task PrepareCatalogsAsync()
    {
        await DoAsync(new ActualizarCalendario(true, true, true, true, true, false, false, true, Actor));
        var taxes = await ReadAsync(db => db.GruposImpuestos.Include(g => g.Tramos).ToListAsync());
        foreach (var tax in taxes)
            if (tax.Tramos.Count == 0)
                await DoAsync(new AgregarTramoImpuesto(tax.Id, tax.Nombre == "IVA" ? "Comisiones sin impuesto" : "Retención de intereses",
                    tax.Nombre == "IVA" ? 0m : 1m, start, null, tax.Nombre == "IVA" ? Fees : InterestPayable,
                    tax.Nombre == "IVA" ? "2.5.05.05" : "2.5.05.10", Actor));
        if (!await ReadAsync(db => db.CanastasMora.AnyAsync(c => c.Codigo == "GENERAL")))
            await DoAsync(new CrearCanastaMora("GENERAL", "Cartera General", 4, "Escala completa para seguimiento de atrasos", Actor));
        var basket = await ReadAsync(db => db.CanastasMora.SingleAsync(c => c.Codigo == "GENERAL"));
        (string Code, string Name, int From, int? To, decimal Provision)[] ranges =
        [
            ("CG0", "Al día", 0, 0, 0m), ("CG1", "De 1 a 7 días", 1, 7, 1m), ("CG2", "De 8 a 30 días", 8, 30, 3m),
            ("CG3", "De 31 a 60 días", 31, 60, 10m), ("CG4", "De 61 a 90 días", 61, 90, 20m),
            ("CG5", "De 91 a 180 días", 91, 180, 50m), ("CG6", "Más de 180 días", 181, null, 100m)
        ];
        foreach (var range in ranges)
            if (!await ReadAsync(db => db.RangosMora.AnyAsync(r => r.Codigo == range.Code)))
                await DoAsync(new CrearRangoMora(range.Code, range.Name, range.From, range.To, range.Provision, basket.Id, Actor));
        var processes = await ReadAsync(db => db.ProcesosProgramados.Include(p => p.Parametros).ToListAsync());
        foreach (var process in processes)
        {
            if (process.ValorParametro("OFICINA") is null) await DoAsync(new DefinirParametroProceso(process.Id, "OFICINA", "01", "Agencia principal", Actor));
            if (process.Nombre == "MORA-DIARIA" && process.ValorParametro("TOLERANCIA") is null)
                await DoAsync(new DefinirParametroProceso(process.Id, "TOLERANCIA", "0", "Días adicionales de tolerancia", Actor));
        }
        (string Name, decimal Amount, string Applies, string Timing)[] fees =
        [
            ("Ingreso de socio", 5m, "Cliente", "Inscripcion"), ("Mantenimiento de libreta", 0.50m, "Ahorro", "Mensual"),
            ("Reposición de libreta", 2m, "Ahorro", "Manual"), ("Gastos administrativos de crédito", 5m, "Credito", "Manual")
        ];
        foreach (var fee in fees)
            if (!await ReadAsync(db => db.Cargos.AnyAsync(c => c.Nombre == fee.Name)))
                await DoAsync(new CrearCargo(fee.Name, fee.Amount, fee.Applies, fee.Timing, Actor,
                    MesCobro: fee.Timing == "Mensual" ? 1 : null, DiaCobro: fee.Timing == "Mensual" ? 15 : null,
                    Intervalo: fee.Timing == "Mensual" ? 1 : null, CuentaIngresoCodigo: Fees));
    }
}
