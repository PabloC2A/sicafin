using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 8): sobrepago, cargos del crédito y reverso de asiento.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys8Tests : E2EJourneyTest
{
    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";

    private sealed class Mundo(BootstrapResult boot)
    {
        public BootstrapResult Boot { get; } = boot;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private BootstrapResult Arrancar(string nombre)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e8-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E8-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()), dir);
    }

    private async Task<Mundo> MundoLogueadoAsync(string nombre)
    {
        var mundo = new Mundo(Arrancar(nombre));
        using (var login = mundo.Boot.Services.CreateScope())
        {
            var mediador = login.ServiceProvider.GetRequiredService<IMediator>();
            var sesion = login.ServiceProvider.GetRequiredService<SesionActual>();
            var vm = new LoginViewModel(mediador, sesion) { CodigoCajero = "admin", Password = ClaveAdmin };
            SesionDto? dto = null;
            vm.LoginSucceeded += d => dto = d;
            await vm.LoginCommand.ExecuteAsync(null);
            Assert.NotNull(dto);
            mundo.Sesion = dto!;
        }
        return mundo;
    }

    private static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> comando)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(comando);
    }

    private static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    private static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    private sealed record CreditoVivo(Guid CreditoId, Guid TurnoId, Guid EfectivoId);

    private static async Task<CreditoVivo> CreditoDesembolsadoAsync(Mundo mundo, string cedula)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId, productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            sucursalId = db.Sucursales.First().Id;
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(prod);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Vivo", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        Exitoso(await Send(mundo, new AprobarCredito(solicitud.Valor, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(solicitud.Valor, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");
        return new CreditoVivo(solicitud.Valor, turno.Valor, efectivoId);
    }

    [Fact]
    public async Task Journey_Credito_SobrepagoDejaValorAFavor_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("sobrepago");
        var usuario = mundo.Usuario;
        var vivo = await CreditoDesembolsadoAsync(mundo, "1101010104");

        var deuda = (await Send(mundo, new ObtenerCredito(vivo.CreditoId))).Valor.TotalAdeudado!.Value;

        // Sin permiso de excedente, pagar de más se rechaza.
        var estricto = await Rejected(mundo.Boot, () => Send(mundo, new PagarCuota(vivo.CreditoId, deuda + 10m, vivo.EfectivoId,
            usuario, vivo.TurnoId)), "excede");
        Assert.False(estricto.EsExitoso);

        Exitoso(await Send(mundo, new PagarCuota(vivo.CreditoId, deuda + 10m, vivo.EfectivoId,
            usuario, vivo.TurnoId, PermitirExcedente: true)), "PagarCuotaExcedente");

        var ficha = (await Send(mundo, new ObtenerCredito(vivo.CreditoId))).Valor;
        Assert.Equal("Pagado", ficha.Estado);
        Assert.Equal(10m, ficha.SaldoAFavor);
    }

    [Fact]
    public async Task Journey_Credito_CargoYExoneracion_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cargo-credito");
        var usuario = mundo.Usuario;
        var vivo = await CreditoDesembolsadoAsync(mundo, "1701234567");

        var catalogo = await Send(mundo, new CrearCargo("E2E seguro", 8m, "Credito", "Manual", usuario));
        Exitoso(catalogo, "CrearCargo");

        var indice = await Send(mundo, new AplicarCargoCredito(vivo.CreditoId, catalogo.Valor,
            "Seguro E2E", TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota,
            8m, usuario, CuotaNumero: 1));
        Exitoso(indice, "AplicarCargoCredito");

        Exitoso(await Send(mundo, new ExonerarCargoCredito(vivo.CreditoId, indice.Valor, usuario, "Apoyo")),
            "ExonerarCargoCredito");

        Assert.Equal(EstadoCargoCredito.Exonerado, await Db(mundo, async db =>
            (await db.Creditos.SingleAsync(c => c.Id == vivo.CreditoId)).Cargos[indice.Valor].Estado));
    }

    [Fact]
    public async Task Journey_Asiento_ReversarDejaParCompensado_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reverso-asiento");
        var usuario = mundo.Usuario;

        var numero = await Send(mundo, new RegistrarAsientoManual(
            "Ingresos", new DateOnly(2026, 10, 3), "E2E reversible", null, usuario,
            [new PartidaDto("1.1.01.05.05", 100m, 0m), new PartidaDto("2.1.01.35.05", 0m, 100m)]));
        Exitoso(numero, "RegistrarAsientoManual");

        Guid asientoId = await Db(mundo, async db =>
            (await db.AsientosContables.FirstAsync(a => a.Numero == numero.Valor)).Id);

        var reverso = await Send(mundo, new ReversarAsiento(asientoId, "E2E error digitación", usuario));
        Exitoso(reverso, "ReversarAsiento");

        var (total, reversos) = await Db(mundo, async db =>
        {
            var todos = await db.AsientosContables.Include(a => a.Partidas).ToListAsync();
            return (todos.Count, todos.Count(a => a.EsReverso));
        });
        Assert.Equal(2, total);
        Assert.Equal(1, reversos);
    }
}
