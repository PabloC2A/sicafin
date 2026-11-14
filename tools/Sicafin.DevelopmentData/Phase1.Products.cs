using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

internal sealed partial class Phase1
{
    private async Task PrepareProductsAsync()
    {
        var tax = await ReadAsync(db => db.GruposImpuestos.SingleAsync(g => g.Nombre == GrupoImpuesto.NombreRetencionRenta));
        (string Name, string Short, string Type, decimal Rate, int? Months, decimal Minimum, bool Withholding, string Control)[] savings =
        [
            ("Ahorro Solidario", "ASOL", "Vista", 2m, null, 0m, false, "2.1.01.35.01"),
            ("Ahorro Programado", "APRO", "Programado", 3m, null, 10m, true, "2.1.01.35.02"),
            ("DPF Horizonte 90", "H090", "PlazoFijo", 5m, 3, 500m, true, "2.1.03.15.01"),
            ("DPF Horizonte 180", "H180", "PlazoFijo", 6m, 6, 500m, true, "2.1.03.20.01")
        ];
        foreach (var spec in savings)
        {
            var existing = await ReadAsync(db => db.ProductosAhorro.SingleOrDefaultAsync(p => p.Nombre == spec.Name));
            var id = existing?.Id ?? await DoAsync(new CrearProductoAhorro(spec.Name, spec.Type, spec.Rate, Actor,
                SaldoMinimoApertura: spec.Minimum, PlazoMeses: spec.Months,
                Descripcion: spec.Months.HasValue ? "Depósito a plazo con liquidación al vencimiento" : "Ahorro de socios para su actividad y metas",
                RetieneImpuesto: spec.Withholding, GrupoImpuestoId: spec.Withholding ? tax.Id : null, NombreCorto: spec.Short,
                Terminos: new TerminosAhorroDto(DiasDelAnio: 365, PermiteGravamen: spec.Type == "Vista", LimiteGravamen: spec.Type == "Vista" ? 15000m : 0m),
                Inactividad: spec.Type == "Vista" ? new(true, 30, 90, 365) : new(false)));
            var roles = new[]
            {
                new CuentaRolContable(nameof(RolContableAhorro.ReferenciaFondos), Cash), new(nameof(RolContableAhorro.Control), spec.Control),
                new(nameof(RolContableAhorro.InteresSobreAhorros), InterestExpense), new(nameof(RolContableAhorro.InteresCausadoPorPagar), InterestPayable),
                new(nameof(RolContableAhorro.IngresosPorCargos), Fees), new(nameof(RolContableAhorro.IngresosPorPenalidades), Fees),
                new(nameof(RolContableAhorro.TransferenciasEnSuspenso), "2.9.01.90.01"), new(nameof(RolContableAhorro.ControlSobregiro), "1.4.02.05.04"),
                new(nameof(RolContableAhorro.IngresosPorInteres), InterestIncome), new(nameof(RolContableAhorro.PerdidasDadasDeBaja), ProvisionExpense),
                new(nameof(RolContableAhorro.PasivoPorEscheat), Escheat)
            };
            if (await ReadAsync(db => db.MapeosRolProducto.CountAsync(m => m.ProductoId == id && m.MedioPagoId == Guid.Empty)) < roles.Length)
                await DoAsync(new GuardarMapeosContablesProducto(id, "Ahorro", roles, Actor));
            await PrepareChannelsAsync(id, "Ahorro");
            if (!await ReadAsync(db => db.ProductosAhorro.Where(p => p.Id == id).Select(p => p.Activo).SingleAsync()))
                await DoAsync(new HabilitarProductoAhorro(id, Actor));
            if (spec.Name == "Ahorro Programado")
            {
                var fee = await ReadAsync(db => db.Cargos.SingleAsync(c => c.Nombre == "Mantenimiento de libreta"));
                var product = await ReadAsync(db => db.ProductosAhorro.Include(p => p.Cargos).SingleAsync(p => p.Id == id));
                if (!product.Cargos.Any(c => c.CargoId == fee.Id)) await DoAsync(new AsociarCargoAProductoAhorro(id, fee.Id, Actor));
            }
        }
        (string Name, decimal Rate, decimal Minimum, decimal Maximum, int Months, bool Guarantor, string Capital)[] loans =
        [
            ("Consumo Familiar", 14m, 500m, 5000m, 18, false, "1.4.02.05.01"),
            ("Impulso Productivo", 18m, 1000m, 10000m, 24, true, "1.4.02.05.02"),
            ("Mejora de Vivienda", 12m, 3000m, 15000m, 36, true, "1.4.02.05.03")
        ];
        var basket = await ReadAsync(db => db.CanastasMora.SingleAsync(c => c.Codigo == "GENERAL"));
        foreach (var spec in loans)
        {
            var existing = await ReadAsync(db => db.ProductosCredito.SingleOrDefaultAsync(p => p.Nombre == spec.Name));
            var id = existing?.Id ?? await DoAsync(new CrearProductoCredito(spec.Name, spec.Rate, spec.Minimum, spec.Maximum, spec.Months, Actor,
                TasaMoraAnual: 10m, RequiereGarante: spec.Guarantor, Descripcion: "Financiamiento de necesidades y actividades de socios", DevengaInteres: true));
            CuentaRolContable[] roles =
            [
                new(nameof(RolContableCredito.ReferenciaFondos), Cash), new(nameof(RolContableCredito.CarteraDeCreditos), spec.Capital),
                new(nameof(RolContableCredito.InteresSobreCreditos), InterestIncome), new(nameof(RolContableCredito.InteresDeMora), LateIncome),
                new(nameof(RolContableCredito.IngresosPorComisiones), Fees), new(nameof(RolContableCredito.SobrepagoAFavorDelSocio), Overpayment),
                new(nameof(RolContableCredito.GastoPorProvision), ProvisionExpense), new(nameof(RolContableCredito.ProvisionAcumulada), Provision)
            ];
            if (await ReadAsync(db => db.MapeosRolCredito.CountAsync(m => m.ProductoCreditoId == id && m.MedioPagoId == Guid.Empty)) < roles.Length)
                await DoAsync(new GuardarMapeosContablesProducto(id, "Credito", roles, Actor));
            await PrepareChannelsAsync(id, "Credito");
            if (!await ReadAsync(db => db.MapeosProductoCanasta.AnyAsync(m => m.ProductoCreditoId == id)))
                await DoAsync(new MapearProductoCanasta(id, basket.Id, Actor));
            if (!await ReadAsync(db => db.ProductosCredito.Where(p => p.Id == id).Select(p => p.Activo).SingleAsync()))
                await DoAsync(new HabilitarProductoCredito(id, Actor));
        }
        var contribution = await ReadAsync(db => db.ProductosAporte.SingleOrDefaultAsync(p => p.Nombre == "Certificado de Aportación"));
        var contributionId = contribution?.Id ?? await DoAsync(new CrearProductoAporte("Certificado de Aportación", 25m, Actor));
        if (await ReadAsync(db => db.MapeosRolAporte.CountAsync(m => m.ProductoAporteId == contributionId && m.MedioPagoId == Guid.Empty)) < 2)
            await DoAsync(new GuardarMapeosContablesProducto(contributionId, "Aporte", [new(nameof(RolContableAporte.ReferenciaFondos), Cash), new(nameof(RolContableAporte.CapitalSocial), SocialCapital)], Actor));
        await PrepareChannelsAsync(contributionId, "Aporte");
        if (!await ReadAsync(db => db.ProductosAporte.Where(p => p.Id == contributionId).Select(p => p.Activo).SingleAsync()))
            await DoAsync(new HabilitarProductoAporte(contributionId, Actor));
    }
    private async Task PrepareChannelsAsync(Guid product, string type)
    {
        var methods = await ReadAsync(db => db.MediosPago.AsNoTracking().ToListAsync());
        foreach (var method in methods)
        {
            var account = method.EsEfectivo ? Cash : Bank;
            switch (type)
            {
                case "Ahorro":
                    if (!await ReadAsync(db => db.MapeosRolProducto.AnyAsync(m => m.ProductoId == product && m.Rol == RolContableAhorro.ReferenciaFondos && m.MedioPagoId == method.Id)))
                        await DoAsync(new CrearMapeoRolProducto(product, RolContableAhorro.ReferenciaFondos, account, method.Id, Actor)); break;
                case "Credito":
                    if (!await ReadAsync(db => db.MapeosRolCredito.AnyAsync(m => m.ProductoCreditoId == product && m.Rol == RolContableCredito.ReferenciaFondos && m.MedioPagoId == method.Id)))
                        await DoAsync(new CrearMapeoRolCredito(product, RolContableCredito.ReferenciaFondos, account, method.Id, Actor)); break;
                case "Aporte":
                    if (!await ReadAsync(db => db.MapeosRolAporte.AnyAsync(m => m.ProductoAporteId == product && m.Rol == RolContableAporte.ReferenciaFondos && m.MedioPagoId == method.Id)))
                        await DoAsync(new CrearMapeoRolAporte(product, RolContableAporte.ReferenciaFondos, account, method.Id, Actor)); break;
            }
        }
    }
}
