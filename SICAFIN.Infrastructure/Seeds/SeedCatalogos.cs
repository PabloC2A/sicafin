using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Seeds;

/// <summary>
/// Seeds de Nivel 0: configuraciones, moneda, fondos, mora SEPS, calendario,
/// procesos y medios de pago. Idempotente. Lo que depende de cada caja (nombre,
/// días de gracia, servicios externos, cargos y tarifas) queda
/// vacío para que la caja lo configure: no hay valores por defecto de un cliente.
/// </summary>
internal static class SeedCatalogos
{
    public static async Task AsegurarAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        (string Clave, string Valor, string Descripcion)[] configuraciones =
        [
            ("MONEDA", "USD", "Moneda única del sistema (Ecuador dolarizado)"),
            ("NOMBRE_CAJA", "", "Nombre comercial de la caja (lo configura la caja)"),
            ("DIAS_GRACIA_MORA", "", "Días sin mora tras el vencimiento (lo configura la caja)"),
            ("INICIO_ANIO_FISCAL", "01-01", "Inicio del año fiscal SEPS (cierre 31 dic)"),
        ];

        foreach (var (clave, valor, descripcion) in configuraciones)
        {
            var existe = await context.Configuraciones.AnyAsync(c => c.Clave == clave, ct);
            if (!existe)
                await context.Configuraciones.AddAsync(ConfiguracionSistema.Crear(clave, valor, descripcion), ct);
        }

        if (!await context.Monedas.AnyAsync(m => m.Codigo == "USD", ct))
            await context.Monedas.AddAsync(Moneda.Crear("USD", "Dólar de los Estados Unidos", 2, 0.01m), ct);

        string[] fondos = ["Aportes de socios", "Financiamiento externo"];
        foreach (var nombre in fondos)
        {
            if (!await context.Fondos.AnyAsync(f => f.Nombre == nombre, ct))
                await context.Fondos.AddAsync(Fondo.Crear(nombre,
                    nombre == "Aportes de socios"
                        ? "Plata propia de los socios"
                        : "Plata de fondeadores (ej. CONAFIPS) con reporte aparte"), ct);
        }

        var iva = await context.GruposImpuestos.FirstOrDefaultAsync(g => g.Nombre == "IVA", ct);
        if (iva is null)
        {
            iva = GrupoImpuesto.Crear("IVA", "Impuesto al valor agregado (comisiones sí, mora no)");
            // Sin tramo: la tasa y la cuenta del IVA las define el contador (no hay valores por defecto).
            await context.GruposImpuestos.AddAsync(iva, ct);
        }

        var retencion = await context.GruposImpuestos
            .FirstOrDefaultAsync(g => g.Nombre == GrupoImpuesto.NombreRetencionRenta, ct);
        if (retencion is null)
        {
            retencion = GrupoImpuesto.Crear(GrupoImpuesto.NombreRetencionRenta, "Retención en la fuente de renta");
            // Sin tramo: la tasa y la cuenta de la retención las define el contador (no hay valores por defecto).
            await context.GruposImpuestos.AddAsync(retencion, ct);
        }

        (string Codigo, string Nombre, int Orden)[] canastas =
        [
            ("NORMAL", "Normal", 1),
            ("RIESGO", "Riesgo", 2),
            ("PERDIDA", "Pérdida", 3),
        ];
        foreach (var (codigo, nombre, orden) in canastas)
        {
            if (!await context.CanastasMora.AnyAsync(c => c.Codigo == codigo, ct))
                await context.CanastasMora.AddAsync(CanastaMora.Crear(codigo, nombre, orden), ct);
        }
        await context.SaveChangesAsync(ct);

        var canastaPorCodigo = await context.CanastasMora.ToDictionaryAsync(c => c.Codigo, ct);
        (string Codigo, string Nombre, int? Desde, int? Hasta, string Canasta)[] rangos =
        [
            ("A1", "Al día", 0, 0, "NORMAL"),
            ("A2", "De 1 a 15 días", 1, 15, "NORMAL"),
            ("A3", "De 16 a 30 días", 16, 30, "NORMAL"),
            ("B1", "De 31 a 60 días", 31, 60, "RIESGO"),
            ("B2", "De 61 a 90 días", 61, 90, "RIESGO"),
            ("C1", "De 91 a 180 días", 91, 180, "PERDIDA"),
            ("C2", "De 181 a 360 días", 181, 360, "PERDIDA"),
            ("D", "Más de 360 días", 361, null, "PERDIDA"),
            ("E", "Castigada", null, null, "PERDIDA"),
        ];
        foreach (var (codigo, nombre, desde, hasta, canasta) in rangos)
        {
            if (!await context.RangosMora.AnyAsync(r => r.Codigo == codigo, ct))
                await context.RangosMora.AddAsync(RangoMora.Crear(
                    codigo, nombre, desde, hasta, 0m, canastaPorCodigo[canasta].Id), ct);
        }

        if (!await context.Calendario.AnyAsync(ct))
            await context.Calendario.AddAsync(CalendarioLaboral.Crear(), ct);

        // Servicios externos (almacenamiento, SMS, correo): no tienen endpoint por defecto; la caja los da de alta.

        (string Nombre, string Cron, string Descripcion)[] procesos =
        [
            ("MORA-DIARIA", "0 22 * * *", "Califica peldaño A1–E por crédito cada noche"),
            ("INTERES-AHORRO-MENSUAL", "0 22 * * *", "Devenga el interés cada noche y abona el de cada periodo vencido"),
            ("BALANCE-DIARIO", "0 23 * * *", "Deja cuadrado el balance cada noche"),
            ("PROVISION-MENSUAL", "0 23 * * *", "Provisión de cartera cada noche: ajusta la acumulada a la base del día"),
            ("CIERRE-DIARIO", "0 23 * * *", "Orquesta mora diaria + interés del día de cierre"),
        ];
        foreach (var (nombre, cron, descripcion) in procesos)
        {
            if (!await context.ProcesosProgramados.AnyAsync(p => p.Nombre == nombre, ct))
                await context.ProcesosProgramados.AddAsync(ProcesoProgramado.Crear(nombre, cron, descripcion), ct);
        }

        // Instalaciones con la provisión del seed anterior (día 28): pasa a corrida diaria. Solo cambia ese valor exacto; un
        // cron que la caja haya ajustado se respeta.
        var provisionLegada = await context.ProcesosProgramados.FirstOrDefaultAsync(
            p => p.Nombre == "PROVISION-MENSUAL" && p.ExpresionCron == "0 23 28 * *", ct);
        provisionLegada?.ActualizarCron("0 23 * * *");
        await context.SaveChangesAsync(ct);

        var mora = await context.ProcesosProgramados.FirstOrDefaultAsync(p => p.Nombre == "MORA-DIARIA", ct);
        if (mora is not null)
        {
            if (mora.ValorParametro("MONEDA") is null)
                mora.DefinirParametro("MONEDA", "USD", "Moneda del proceso");
        }

        // Los parámetros que dependen de la caja (tolerancia de mora y oficina) no se crean: un valor vacío
        // no es válido y el parámetro aparece cuando la caja lo configura.

        (string Nombre, bool EsEfectivo, int Orden, string Descripcion)[] medios =
        [
            ("Efectivo", true, 1, "Dinero en ventanilla"),
            ("Transferencia", false, 2, "Transferencia bancaria"),
            ("Cheque", false, 3, "Cheque a la orden de la caja"),
            ("Depósito", false, 4, "Depósito en cuenta bancaria de la caja"),
        ];

        foreach (var (nombre, esEfectivo, orden, descripcion) in medios)
        {
            var existe = await context.MediosPago.AnyAsync(m => m.Nombre == nombre, ct);
            if (!existe)
                await context.MediosPago.AddAsync(MedioPago.Crear(nombre, esEfectivo, orden, descripcion), ct);
        }
        await context.SaveChangesAsync(ct);

        await context.SaveChangesAsync(ct);
    }
}
