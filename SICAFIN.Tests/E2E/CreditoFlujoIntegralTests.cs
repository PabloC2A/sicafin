using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.E2E;

public sealed class CreditoFlujoIntegralTests
{
    private static readonly DateOnly FechaOperativa = new(2026, 10, 3);

    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => FechaOperativa;
        public DateTime Ahora => FechaOperativa.ToDateTime(new TimeOnly(12, 0));
    }

    [Fact]
    public async Task FlujoReal_RecargaCadaOperacion_CuotasCajaContabilidadYReversion()
    {
        var dir = Path.Combine(CarpetasPrueba.Raiz, "sicafin-credito-test-" + Guid.NewGuid().ToString("N"));
        using var boot = PlanContablePrueba.Con(Bootstrapper.Iniciar(["--environment", "Development"], rutaDbOverride: Path.Combine(dir, "qa.db"),
            claveDbOverride: "QA-credito-integral-local", claveAdminOverride: "QA-admin-local-2026",
            rutaLogsOverride: dir, configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()));
        Guid sucursalId, productoId, cajaId, personalId, efectivoId, transferenciaId, turnoAjenoId;
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            sucursalId = db.Sucursales.First().Id;
            // El arranque solo asegura el período del mes real del reloj; la prueba opera en su propia fecha.
            if (!db.PeriodosContables.Any(p => p.Anio == FechaOperativa.Year && p.Mes == FechaOperativa.Month))
                db.PeriodosContables.Add(PeriodoContable.Crear(FechaOperativa.Year, FechaOperativa.Month));
            var producto = ProductoCredito.Crear("QA integral", 12m, 100m, 10000m, 24, 24m, false);
            var caja = SICAFIN.Domain.Caja.Caja.Crear("QA integral", sucursalId);
            var personal = Personal.Crear("QA", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(producto); db.Cajas.Add(caja); db.Personal.Add(personal);
            PlanContablePrueba.HabilitarCredito(db, producto);
            var cajaAjena = SICAFIN.Domain.Caja.Caja.Crear("QA otro operador", sucursalId);
            db.Cajas.Add(cajaAjena);
            var turnoAjeno = TurnoCaja.Abrir(cajaAjena.Id, personal.Id, 500m, "otro-operador");
            db.TurnosCaja.Add(turnoAjeno);
            turnoAjenoId = turnoAjeno.Id;
            await db.SaveChangesAsync();
            productoId = producto.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
            transferenciaId = db.MediosPago.First(m => m.Nombre == "Transferencia").Id;
        }

        async Task<Resultado<T>> Send<T>(IRequest<Resultado<T>> command)
        {
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var admin = await db.Usuarios.FirstAsync(u => u.Codigo == "admin");
            var rol = await db.Roles.FirstAsync(r => r.Nombre == "Administrador");
            scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(new SesionDto(admin.Id,
                "admin", "Prueba integral", rol.Id, rol.Nombre, Permisos.Todos(), DateTime.UtcNow) { RevisionSeguridad = admin.RevisionSeguridad });
            return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(command);
        }

        var socio = await Send(new RegistrarCliente("1710034065", "Cedula", "QA", "Integral", sucursalId, "admin"));
        Assert.True(socio.EsExitoso);
        Assert.True((await Send(new AprobarCliente(socio.Valor, "admin"))).EsExitoso);
        var turno = await Send(new AbrirTurno(cajaId, personalId, 10000m, "admin"));
        Assert.True(turno.EsExitoso);
        var solicitud = await Send(new SolicitarCredito(socio.Valor, productoId, 1200m, 12, "admin"));
        Assert.True(solicitud.EsExitoso);
        var id = solicitud.Valor;
        Assert.False((await Send(new PagarCuota(id, 100m, efectivoId, "admin", turno.Valor))).EsExitoso);
        Assert.False((await Send(new DesembolsarCredito(id, efectivoId, "admin", turno.Valor))).EsExitoso);
        Assert.True((await Send(new AprobarCredito(id, "admin"))).EsExitoso);
        Assert.False((await Send(new AprobarCredito(id, "admin"))).EsExitoso);
        var aprobado = (await Send(new ObtenerCredito(id))).Valor;
        Assert.Equal("Aprobado", aprobado.Estado); Assert.Equal(12, aprobado.Cuotas.Count);
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.Empty(await db.AsientosContables.ToListAsync());
            Assert.Equal(10000m, (await db.TurnosCaja.SingleAsync(t => t.Id == turno.Valor)).SaldoSistema);
        }
        Assert.False((await Send(new DesembolsarCredito(id, efectivoId, "admin"))).EsExitoso);
        Assert.True((await Send(new DesembolsarCredito(id, efectivoId, "admin", turno.Valor))).EsExitoso);
        Assert.False((await Send(new DesembolsarCredito(id, efectivoId, "admin", turno.Valor))).EsExitoso);
        Assert.True((await Send(new PagarCuota(id, 100m, efectivoId, "admin", turno.Valor))).EsExitoso);
        var parcial = (await Send(new ObtenerCredito(id))).Valor;
        Assert.Equal(1112m, parcial.SaldoCapital);
        Assert.Equal(6.62m, parcial.ProximaCuota!.SaldoPendiente);
        Assert.Equal(12m, parcial.Transacciones[^1].AInteres);
        Assert.Equal(88m, parcial.Transacciones[^1].ACapital);
        Assert.False((await Send(new ReversarPagoCredito(id, "Turno ajeno", "admin", turnoAjenoId))).EsExitoso);
        Assert.Equal(1112m, (await Send(new ObtenerCredito(id))).Valor.SaldoCapital);
        Assert.True((await Send(new PagarCuota(id, 6.62m, efectivoId, "admin", turno.Valor))).EsExitoso);
        var trasSegundoPago = (await Send(new ObtenerCredito(id))).Valor;
        Assert.Equal(2, trasSegundoPago.ProximaCuota!.Numero);
        var reversoObsoleto = await Send(new ReversarPagoCredito(id, "Revisión obsoleta", "admin", turno.Valor)
        {
            SecuenciaPagoRevisado = parcial.UltimoPagoReversible!.Secuencia,
        });
        Assert.Equal("CONFLICT", Assert.Single(reversoObsoleto.Errores).Codigo);
        var trasConflicto = (await Send(new ObtenerCredito(id))).Valor;
        Assert.Equal(trasSegundoPago.Transacciones, trasConflicto.Transacciones);
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.DoesNotContain(await db.AsientosContables.ToListAsync(), a => a.Detalle.Contains("Revisión obsoleta"));
            var caja = await db.TurnosCaja.SingleAsync(t => t.Id == turno.Valor);
            Assert.Equal(10000m - 1200m + 100m + 6.62m, caja.SaldoSistema);
        }
        Assert.True((await Send(new ReversarPagoCredito(id, "Prueba parcial", "admin", turno.Valor)
        {
            SecuenciaPagoRevisado = trasSegundoPago.UltimoPagoReversible!.Secuencia,
        })).EsExitoso);
        Assert.Equal(6.62m, (await Send(new ObtenerCredito(id))).Valor.ProximaCuota!.SaldoPendiente);
        Assert.True((await Send(new PagarCuota(id, 200m, efectivoId, "admin", turno.Valor))).EsExitoso);
        var deuda = (await Send(new ObtenerCredito(id))).Valor.TotalAdeudado!.Value;
        Assert.False((await Send(new PagarCuota(id, deuda + 10m, efectivoId, "admin", turno.Valor))).EsExitoso);
        Assert.Equal(deuda, (await Send(new ObtenerCredito(id))).Valor.TotalAdeudado);
        Assert.True((await Send(new PagarCuota(id, deuda + 10m, efectivoId, "admin", turno.Valor, PermitirExcedente: true))).EsExitoso);
        var pagado = (await Send(new ObtenerCredito(id))).Valor;
        Assert.Equal("Pagado", pagado.Estado); Assert.Equal(0m, pagado.SaldoCapital);
        Assert.Equal(10m, pagado.SaldoAFavor);
        Assert.Equal("Sobrepago", pagado.Transacciones[^1].Tipo);
        Assert.True(pagado.PuedeReversarUltimoPago);
        using (var scopeObsoleto = boot.Services.CreateScope())
        {
            var mediadorObsoleto = scopeObsoleto.ServiceProvider.GetRequiredService<IMediator>();
            Assert.Equal(10m, (await mediadorObsoleto.Send(new ObtenerCredito(id))).Valor.SaldoAFavor);
            Assert.True((await Send(new ReversarPagoCredito(id, "Devolver valor a favor", "admin", turno.Valor))).EsExitoso);
            var reembolsoObsoleto = await mediadorObsoleto.Send(new ReembolsarFavor(id, 10m, transferenciaId, "admin", null));
            Assert.Equal("CONFLICT", Assert.Single(reembolsoObsoleto.Errores).Codigo);
        }
        var trasReversion = (await Send(new ObtenerCredito(id))).Valor;
        Assert.Equal(0m, trasReversion.SaldoAFavor);
        Assert.Equal("Reversion", trasReversion.Transacciones[^1].Tipo);
        Assert.True(trasReversion.PuedeReversarUltimoPago);
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var asientos = await db.AsientosContables.Include(a => a.Partidas).ToListAsync();
            Assert.All(asientos, a => Assert.Equal(a.TotalDebe, a.TotalHaber));
            Assert.DoesNotContain(trasReversion.Transacciones, t => t.Tipo == nameof(TipoTransaccionCredito.ReembolsoFavor));
            Assert.DoesNotContain(asientos, a => a.OrigenId == id && a.Origen == ContabilizadorDeCartera.OrigenDevolucionFavor);
            var reversoFavor = asientos.Single(a => a.Detalle.Contains("Devolver valor a favor"));
            Assert.Equal(10m, reversoFavor.TotalDebe);
            Assert.Contains(reversoFavor.Partidas, p => p.CuentaCodigo == "2.5.90.90.20" && p.Debe == 10m);
            var caja = await db.TurnosCaja.Include(t => t.Movimientos).SingleAsync(t => t.Id == turno.Valor);
            Assert.Equal(10000m - 1200m + aprobado.Cuotas.Sum(q => q.Total), caja.SaldoSistema);
        }

        var segunda = await Send(new SolicitarCredito(socio.Valor, productoId, 500m, 6, "admin"));
        Assert.True(segunda.EsExitoso);
        Assert.True((await Send(new AprobarCredito(segunda.Valor, "admin"))).EsExitoso);
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            db.CierresContables.Add(CierreContable.Crear(sucursalId, FechaOperativa, "admin"));
            await db.SaveChangesAsync();
        }
        Assert.False((await Send(new DesembolsarCredito(segunda.Valor, efectivoId, "admin", turno.Valor))).EsExitoso);
        Assert.Equal("Aprobado", (await Send(new ObtenerCredito(segunda.Valor))).Valor.Estado);
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.DoesNotContain(await db.AsientosContables.ToListAsync(), a => a.OrigenId == segunda.Valor);
        }
    }
}
