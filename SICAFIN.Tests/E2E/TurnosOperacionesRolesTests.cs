using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Ventanilla;

namespace SICAFIN.Tests.E2E;

public sealed class TurnosOperacionesRolesTests : E2EJourneyTest
{
    [Fact]
    public async Task AperturaPorAdmin_DepositoRetiroYCierre_UsanElOperadorAsignadoEnCuatroRoles()
    {
        var mundo = await MundoLogueadoAsync("turnos-roles");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var inicial = await TurnoAbiertoAsync(mundo, 1000m);
        var turnoInicial = await Send(mundo, new ObtenerTurnoDelOperador());
        var datos = turnoInicial.Valor!;
        FijarFecha(mundo, DateOnly.FromDateTime(datos.AperturaEn));
        var medio = await Db(mundo, db => db.MediosPago.Where(m => m.EsEfectivo).Select(m => m.Id).FirstAsync());
        var producto = await Send(mundo, new CrearProductoAhorro("Ahorro familiar", "Vista", 0m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "FAM"));
        Exitoso(producto, "crear producto");
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, mundo.Usuario, 100m, medio, inicial));
        Exitoso(cuenta, "abrir libreta con depósito inicial");
        Exitoso(await Send(mundo, new CerrarTurno(inicial, 1100m, mundo.Usuario)), "cerrar turno inicial");
        var saldo = 100m;
        foreach (var rolNombre in new[] { "Administrador", "Gerente", "Contador", "Cajero" })
        {
            var operador = mundo.Sesion;
            if (rolNombre != "Administrador")
            {
                var rol = await Db(mundo, db => db.Roles.Where(r => r.Nombre == rolNombre).Select(r => r.Id).SingleAsync());
                var codigo = rolNombre.ToLowerInvariant() + ".atencion";
                Exitoso(await Send(mundo, new RegistrarUsuario(codigo, "Mariana Ponce", "Acceso-local-2026!", rol, mundo.Usuario)), "registrar operador");
                var login = await Send(mundo, new AutenticarUsuario(codigo, "Acceso-local-2026!"));
                Exitoso(login, "autenticar operador");
                operador = login.Valor;
            }
            await Db(mundo, async db =>
            {
                (await db.Personal.SingleAsync(p => p.Id == datos.PersonalId)).EnlazarUsuario(operador.UsuarioId);
                await db.SaveChangesAsync(); return true;
            });
            using var scope = mundo.Boot.Services.CreateScope();
            var servicios = scope.ServiceProvider;
            servicios.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
            var nav = servicios.GetRequiredService<NavigationStore>();
            var apertura = servicios.GetRequiredService<CajaAperturaViewModel>();
            await apertura.CargaActual;
            try
            {
                Assert.False(apertura.HayErrorCarga);
                apertura.CajaId = datos.CajaId; apertura.CajeroId = datos.PersonalId; apertura.FondoInicial = 500m;
                var confirmada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                nav.NavegacionSolicitada += (_, _) => confirmada.TrySetResult();
                await apertura.AbrirCommand.ExecuteAsync(null);
                Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
                await confirmada.Task.WaitAsync(TimeSpan.FromSeconds(10));
                var consulta = await Send(mundo, new ObtenerTurnoDelOperador(), operador);
                Exitoso(consulta, "consultar turno del operador");
                var abierto = consulta.Valor!;
                Assert.NotNull(abierto);
                Assert.Equal(operador.Codigo, abierto.OperadorUsuario);
                Assert.Equal(mundo.Usuario, abierto.AbiertoPor);
                apertura.RecargarCommand.Execute(null); await apertura.CargaActual;
                Assert.True(apertura.CajaOcupada);
                Assert.False(apertura.AbrirCommand.CanExecute(null));
                if (operador.Codigo != mundo.Usuario)
                {
                    Assert.Null((await Send(mundo, new ObtenerTurnoDelOperador())).Valor);
                    Assert.False((await Send(mundo, new DepositarAhorro(cuenta.Valor, 50m, medio, mundo.Usuario, abierto.Id))).EsExitoso);
                    Assert.False((await Send(mundo, new CerrarTurno(abierto.Id, 500m, mundo.Usuario))).EsExitoso);
                }
                Exitoso(await Send(mundo, new DepositarAhorro(cuenta.Valor, 50m, medio, operador.Codigo, abierto.Id), operador), "depositar con turno propio");
                Exitoso(await Send(mundo, new RetirarAhorro(cuenta.Valor, 20m, medio, operador.Codigo, abierto.Id), operador), "retirar con turno propio");
                saldo += 30m;
                Assert.Equal(saldo, await Db(mundo, db => db.CuentasAhorro.Where(c => c.Id == cuenta.Valor).Select(c => c.Saldo).SingleAsync()));
                Assert.Equal(530m, (await Send(mundo, new ObtenerTurnoDelOperador(), operador)).Valor!.SaldoSistema);
                Exitoso(await Send(mundo, new CerrarTurno(abierto.Id, 530m, operador.Codigo), operador), "arqueo y cierre por operador");
                Assert.Null((await Send(mundo, new ObtenerTurnoDelOperador(), operador)).Valor);
                Assert.False((await Send(mundo, new DepositarAhorro(cuenta.Valor, 1m, medio, operador.Codigo, abierto.Id), operador)).EsExitoso);
                Assert.Equal(saldo, await Db(mundo, db => db.CuentasAhorro.Where(c => c.Id == cuenta.Valor).Select(c => c.Saldo).SingleAsync()));
            }
            finally { apertura.Desactivar(); }
        }
    }
}
