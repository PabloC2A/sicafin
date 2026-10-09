using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Seeds;

/// <summary>
/// Seeds de Nivel 0: configuraciones, moneda, fondos, impuestos, mora SEPS,
/// calendario, servicios externos, procesos, medios de pago.
/// Idempotente. Los cargos los define cada caja (no se siembran montos).
/// </summary>
internal static class SeedCatalogos
{
    public static async Task AsegurarAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        (string Clave, string Valor, string Descripcion)[] configuraciones =
        [
            ("MONEDA", "USD", "Moneda única del sistema (Ecuador dolarizado)"),
            ("NOMBRE_CAJA", "Caja de Ahorro", "Nombre comercial mostrado en reportes"),
            ("DIAS_GRACIA_MORA", "3", "Días sin mora tras el vencimiento (penalty-wait-period)"),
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
            iva.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "1.1.01.05.05", "2.5.05.05");
            await context.GruposImpuestos.AddAsync(iva, ct);
        }

        var retencion = await context.GruposImpuestos
            .FirstOrDefaultAsync(g => g.Nombre == GrupoImpuesto.NombreRetencionRenta, ct);
        if (retencion is null)
        {
            retencion = GrupoImpuesto.Crear(GrupoImpuesto.NombreRetencionRenta, "Retención en la fuente de renta");
            retencion.AgregarTramo("Retención 2%", 2m, new DateOnly(2024, 1, 1), null, "4.1.01.15.05", "2.5.05.10");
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

        (string Nombre, TipoServicioExterno Tipo, string Endpoint)[] servicios =
        [
            ("S3-DOCUMENTOS", TipoServicioExterno.Almacenamiento, "s3://caja-documentos"),
            ("SMS-CLARO", TipoServicioExterno.Mensajeria, "https://api.claro.com.ec/sms"),
            ("SMTP-CAJA", TipoServicioExterno.Correo, "smtp://correo.caja.ec:587"),
        ];
        foreach (var (nombre, tipo, endpoint) in servicios)
        {
            if (!await context.ServiciosExternos.AnyAsync(s => s.Nombre == nombre, ct))
                await context.ServiciosExternos.AddAsync(ServicioExterno.Crear(
                    nombre, tipo, endpoint, "Configurar credenciales en el servidor"), ct);
        }

        (string Nombre, string Cron, string Descripcion)[] procesos =
        [
            ("MORA-DIARIA", "0 22 * * *", "Califica peldaño A1–E por crédito cada noche"),
            ("INTERES-AHORRO-MENSUAL", "0 22 30 * *", "Capitaliza interés el día 30"),
            ("BALANCE-DIARIO", "0 23 * * *", "Deja cuadrado el balance cada noche"),
            ("PROVISION-MENSUAL", "0 23 28 * *", "Provisión de cartera gasto vs. acumulada"),
            ("CIERRE-DIARIO", "0 23 * * *", "Orquesta mora diaria + interés del día de cierre"),
        ];
        foreach (var (nombre, cron, descripcion) in procesos)
        {
            if (!await context.ProcesosProgramados.AnyAsync(p => p.Nombre == nombre, ct))
                await context.ProcesosProgramados.AddAsync(ProcesoProgramado.Crear(nombre, cron, descripcion), ct);
        }
        await context.SaveChangesAsync(ct);

        var smtp = await context.ServiciosExternos.FirstOrDefaultAsync(s => s.Nombre == "SMTP-CAJA", ct);
        if (smtp is not null)
        {
            if (smtp.ValorPropiedad("HOST") is null)
                smtp.DefinirPropiedad("HOST", "smtp.caja.fin.ec", esSecreto: false);
            if (smtp.ValorPropiedad("PUERTO") is null)
                smtp.DefinirPropiedad("PUERTO", "587", esSecreto: false);
            if (smtp.ValorPropiedad("USUARIO") is null)
                smtp.DefinirPropiedad("USUARIO", "caja", esSecreto: false);
        }

        var mora = await context.ProcesosProgramados.FirstOrDefaultAsync(p => p.Nombre == "MORA-DIARIA", ct);
        if (mora is not null)
        {
            if (mora.ValorParametro("TOLERANCIA") is null)
                mora.DefinirParametro("TOLERANCIA", "0", "Días de tolerancia antes de mora");
            if (mora.ValorParametro("MONEDA") is null)
                mora.DefinirParametro("MONEDA", "USD", "Moneda del proceso");
        }

        var interes = await context.ProcesosProgramados.FirstOrDefaultAsync(p => p.Nombre == "INTERES-AHORRO-MENSUAL", ct);
        if (interes is not null)
        {
            if (interes.ValorParametro("FECHA_CIERRE") is null)
                interes.DefinirParametro("FECHA_CIERRE", "30", "Día de cierre mensual");
            if (interes.ValorParametro("OFICINA") is null)
                interes.DefinirParametro("OFICINA", "01", "Oficina del proceso");
        }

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

        // Amarre medio de cobro → cuenta (cuadre de ventanilla): efectivo a
        // caja, no-efectivo a cuenta de tránsito bancario (misma caja hasta
        // abrir plan de bancos por agencia).
        var mediosDb = await context.MediosPago.ToListAsync(ct);
        foreach (var medio in mediosDb)
        {
            var tiene = await context.MapeosMedioPagoCuenta.AnyAsync(m => m.MedioPagoId == medio.Id, ct);
            if (!tiene)
                await context.MapeosMedioPagoCuenta.AddAsync(
                    SICAFIN.Domain.Contabilidad.MapeoMedioPagoCuenta.Crear(medio.Id, "1.1.01.05.05"), ct);
        }

        await context.SaveChangesAsync(ct);
    }
}
