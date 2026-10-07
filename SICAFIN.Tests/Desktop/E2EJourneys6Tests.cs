using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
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
/// Integración de journeys (parte 6): cierre diario, reestructura 4-ojos y garante+buró.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys6Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e6-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E6-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()), dir);
    }

    private static async Task<SesionDto> LoginComoAsync(Mundo mundo, string codigo, string clave)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        var vm = new LoginViewModel(
            scope.ServiceProvider.GetRequiredService<IMediator>(),
            scope.ServiceProvider.GetRequiredService<SesionActual>())
        { CodigoCajero = codigo, Password = clave };
        SesionDto? dto = null;
        vm.LoginSucceeded += d => dto = d;
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.NotNull(dto);
        return dto!;
    }

    private async Task<Mundo> MundoLogueadoAsync(string nombre)
    {
        var mundo = new Mundo(Arrancar(nombre));
        mundo.Sesion = await LoginComoAsync(mundo, "admin", ClaveAdmin);
        return mundo;
    }

    private static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> comando, SesionDto? como = null)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(como ?? mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(comando);
    }

    private static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    private static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    private static async Task<Guid> SocioActivoAsync(Mundo mundo, string cedula)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Journey", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        return socio.Valor;
    }

    [Fact]
    public async Task Journey_CierreDiario_BatchNocturno_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre");
        var usuario = mundo.Usuario;

        // Cartera para calificar: socio + crédito activo.
        var socioId = await SocioActivoAsync(mundo, "1101010104");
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 10000m, usuario));
        Exitoso(turno, "AbrirTurno");
        var solicitud = await Send(mundo, new SolicitarCredito(socioId, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        Exitoso(await Send(mundo, new AprobarCredito(solicitud.Valor, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(solicitud.Valor, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");

        // El batch de la noche corre mora + interés con la fecha operativa.
        var cierre = await Send(mundo, new ProcesarCierreDiarioSistema(usuario));
        Exitoso(cierre, "ProcesarCierreDiarioSistema");
        Assert.Equal(new DateOnly(2026, 10, 3), cierre.Valor.Fecha);
    }

    [Fact]
    public async Task Journey_Reestructura_CuatroOjos_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reestructura");
        var admin = mundo.Usuario;

        // Segundo usuario: el oficial solicita, el admin aprueba (4-ojos real).
        Guid rolId = await Db(mundo, db => Task.FromResult(db.Roles.First(r => r.Nombre == "Administrador").Id));
        var creado = await Send(mundo, new RegistrarUsuario("e2eoficial", "E2E Oficial", "E2E-Oficial1!", rolId, admin));
        Exitoso(creado, "RegistrarUsuario");
        var sesionOficial = await LoginComoAsync(mundo, "e2eoficial", "E2E-Oficial1!");

        var socioId = await SocioActivoAsync(mundo, "1701234567");
        Guid productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var suc = db.Sucursales.First().Id;
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", suc);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", suc, false);
            db.ProductosCredito.Add(prod);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }
        var solicitud = await Send(mundo, new SolicitarCredito(socioId, productoId, 1200m, 12, admin));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, admin)), "AprobarCredito");
        var turnoR = await Send(mundo, new AbrirTurno(cajaId, personalId, 10000m, admin));
        Exitoso(turnoR, "AbrirTurno");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, admin, turnoR.Valor)),
            "DesembolsarCredito");

        // Solicita el oficial...
        var reest = await Send(mundo, new SolicitarReestructura(creditoId, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio de cuota", sesionOficial.Codigo), sesionOficial);
        Exitoso(reest, "SolicitarReestructura");

        // ...pero el mismo oficial no puede aprobarse (4-ojos).
        var autoAprob = await Rejected(mundo.Boot, () => Send(mundo, new AprobarReestructura(reest.Valor, sesionOficial.Codigo), sesionOficial), "distinto");
        Assert.False(autoAprob.EsExitoso);

        // Aprueba el admin y se aplica: 12 cuotas -> 18.
        Exitoso(await Send(mundo, new AprobarReestructura(reest.Valor, admin)), "AprobarReestructura");
        Exitoso(await Send(mundo, new AplicarReestructura(reest.Valor, admin)), "AplicarReestructura");

        var ficha = (await Send(mundo, new ObtenerCredito(creditoId))).Valor;
        Assert.Equal(18, ficha.Cuotas.Count);
        Assert.Equal(1200m, ficha.Cuotas.Sum(c => c.Capital));
    }

    [Fact]
    public async Task Journey_Credito_GaranteYBuro_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("garante");
        var usuario = mundo.Usuario;

        var deudorId = await SocioActivoAsync(mundo, "1101010104");
        var garanteId = await SocioActivoAsync(mundo, "1701234567");

        var producto = await Send(mundo, new CrearProductoCredito("E2E Garante", 12m, 100m, 10000m, 24,
            usuario, TasaMoraAnual: 6m, RequiereGarante: true));
        Exitoso(producto, "CrearProductoCredito");

        var solicitud = await Send(mundo, new SolicitarCredito(deudorId, producto.Valor, 1200m, 12, usuario,
            Garantes: [new GaranteSolicitado(garanteId, 1200m)],
            Garantias: [new GarantiaSolicitada("Moto", 2000m)]));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");

        var buro = await Send(mundo, new RegistrarVerificacionBuro(creditoId, "EQUIFAX", 650, "{}", 600, usuario));
        Exitoso(buro, "RegistrarVerificacionBuro");

        var ficha = (await Send(mundo, new ObtenerCredito(creditoId))).Valor;
        Assert.Equal(12, ficha.Cuotas.Count);
        var (nGarantes, nGarantias) = await Db(mundo, async db =>
        {
            var c = await db.Creditos
                .Include(x => x.Garantes)
                .Include(x => x.Garantias)
                .SingleAsync(x => x.Id == creditoId);
            return (c.Garantes.Count, c.Garantias.Count);
        });
        Assert.Equal(1, nGarantes);
        Assert.Equal(1, nGarantias);
    }
}
