using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.E2E;

public sealed class InicioSeparacionCajasTests : E2EJourneyTest
{
    [Fact]
    public async Task DosAgencias_ProyeccionSoloDeLaCajaPropia_FlujoInstitucionalConciliaAmbas()
    {
        var mundo = await MundoLogueadoAsync("dos-cajas");
        var rol = await Send(mundo, new CrearRol("Operador de caja", null, [Permisos.AhorrosOperar], mundo.Usuario));
        Exitoso(rol, "rol del segundo operador");
        Exitoso(await Send(mundo, new RegistrarUsuario("diego.salas", "Diego Salas", "Clave-prueba-123!", rol.Valor, mundo.Usuario)),
            "registrar segundo operador");
        var otro = await Send(mundo, new AutenticarUsuario("diego.salas", "Clave-prueba-123!"));
        Exitoso(otro, "autenticar segundo operador");
        var propioId = await TurnoAbiertoAsync(mundo, 1000m);
        var propio = await Send(mundo, new ObtenerTurnoDelOperador());
        Exitoso(propio, "turno propio");
        var actual = propio.Valor!;
        var hoy = DateOnly.FromDateTime(actual.AperturaEn);
        FijarFecha(mundo, hoy);
        var ajenoId = await Db(mundo, async db =>
        {
            var sucursal = Sucursal.Crear("Agencia El Valle", "02");
            var caja = Caja.Crear("Ventanilla El Valle", sucursal.Id);
            var personal = Personal.Crear("Diego", "Salas", "1101010104", "0991234567", sucursal.Id, false);
            db.Sucursales.Add(sucursal); db.Cajas.Add(caja); db.Personal.Add(personal);
            var ajeno = TurnoCaja.Abrir(caja.Id, personal.Id, 5000m, "diego.salas",
                aperturaEn: hoy.ToDateTime(new TimeOnly(8, 0)));
            db.TurnosCaja.Add(ajeno);
            for (var dias = 3; dias >= 1; dias--)
            {
                var fecha = hoy.AddDays(-dias);
                var local = TurnoCaja.Abrir(actual.CajaId, actual.PersonalId, 1000m, mundo.Usuario,
                    aperturaEn: fecha.ToDateTime(new TimeOnly(8, 0)));
                local.RegistrarMovimiento(TipoMovimientoCaja.Entrada, 150m, mundo.Usuario, fechaValor: fecha);
                local.RegistrarMovimiento(TipoMovimientoCaja.Salida, 50m, mundo.Usuario, fechaValor: fecha);
                local.Cerrar(1100m, mundo.Usuario); db.TurnosCaja.Add(local);
                var remoto = TurnoCaja.Abrir(caja.Id, personal.Id, 5000m, "diego.salas",
                    aperturaEn: fecha.ToDateTime(new TimeOnly(8, 0)));
                remoto.RegistrarMovimiento(TipoMovimientoCaja.Entrada, 900m, "diego.salas", fechaValor: fecha);
                remoto.RegistrarMovimiento(TipoMovimientoCaja.Salida, 300m, "diego.salas", fechaValor: fecha);
                remoto.Cerrar(5600m, "diego.salas"); db.TurnosCaja.Add(remoto);
            }
            await db.SaveChangesAsync();
            return ajeno.Id;
        });

        var operador = mundo.Sesion with { Permisos = [Permisos.AhorrosOperar] };
        var historial = await Send(mundo, new ObtenerHistorialProyeccionInicio(propioId), operador);
        Exitoso(historial, "historial de caja propia");
        Assert.Equal(3, historial.Valor.Count);
        Assert.All(historial.Valor, d => Assert.Equal(100m, d.Neto));
        var remotoHistorial = await Send(mundo, new ObtenerHistorialProyeccionInicio(ajenoId), otro.Valor);
        Exitoso(remotoHistorial, "historial de la segunda caja");
        Assert.Equal(3, remotoHistorial.Valor.Count);
        Assert.All(remotoHistorial.Valor, d => Assert.Equal(600m, d.Neto));
        Assert.Contains((await Send(mundo, new ObtenerHistorialProyeccionInicio(ajenoId), operador)).Errores,
            e => e.Codigo == "FORBIDDEN");
        var rango = new ListarMovimientosCaja(hoy.AddDays(-3), hoy.AddDays(-1));
        Assert.Contains((await Send(mundo, rango, operador)).Errores, e => e.Codigo == "FORBIDDEN");
        var flujo = await Send(mundo, rango, mundo.Sesion with { Permisos = [Permisos.InicioInstitucional] });
        Exitoso(flujo, "flujo global autorizado");
        var operaciones = flujo.Valor.Where(m => m.Tipo is "Entrada" or "Salida").ToArray();
        Assert.Equal(12, operaciones.Length);
        Assert.Equal(2100m, operaciones.Sum(m => m.Tipo == "Entrada" ? m.Monto : -m.Monto));
    }
}
