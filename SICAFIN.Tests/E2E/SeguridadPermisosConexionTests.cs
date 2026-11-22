using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Respaldo;
using SICAFIN.Application.Notificaciones;

namespace SICAFIN.Tests.E2E;

public sealed class SeguridadPermisosConexionTests : E2EJourneyTest
{
    [Fact]
    public async Task NotificacionesPrivadas_SoloDestinatarioPuedeVerYMarcarEnLaMismaAgencia()
    {
        var mundo = await MundoLogueadoAsync("privacidad-notificaciones");
        var rol = await Send(mundo, new CrearRol("Avisos QA", null,
            [Permisos.CreditosConsultar, Permisos.ContabilidadCerrar], mundo.Usuario));
        Exitoso(rol, "crear rol de prueba");
        var uno = await Send(mundo, new RegistrarUsuario("avisos.uno", "Avisos Uno", "Prueba123!", rol.Valor, mundo.Usuario));
        var dos = await Send(mundo, new RegistrarUsuario("avisos.dos", "Avisos Dos", "Prueba123!", rol.Valor, mundo.Usuario));
        Exitoso(uno, "crear primer usuario");
        Exitoso(dos, "crear segundo usuario");
        var loginUno = await Send(mundo, new AutenticarUsuario("avisos.uno", "Prueba123!"));
        var loginDos = await Send(mundo, new AutenticarUsuario("avisos.dos", "Prueba123!"));
        Exitoso(loginUno, "autenticar primero");
        Exitoso(loginDos, "autenticar segundo");
        var (agencia, privado, general) = await Db(mundo, async db =>
        {
            var sucursal = await db.Sucursales.Select(s => s.Id).FirstAsync();
            var fecha = DateOnly.FromDateTime(DateTime.Today);
            var a = SICAFIN.Domain.Notificaciones.Notificacion.Crear(sucursal, SICAFIN.Domain.Notificaciones.TipoNotificacion.CuotaVencida, "Aviso privado", fecha, uno.Valor);
            var b = SICAFIN.Domain.Notificaciones.Notificacion.Crear(sucursal, SICAFIN.Domain.Notificaciones.TipoNotificacion.CierrePendiente, "Aviso general", fecha);
            db.Notificaciones.AddRange(a, b);
            await db.SaveChangesAsync();
            return (sucursal, a.Id, b.Id);
        });

        var listaUno = await Send(mundo, new ListarPendientes(agencia), loginUno.Valor);
        var listaDos = await Send(mundo, new ListarPendientes(agencia), loginDos.Valor);
        Exitoso(listaUno, "listar avisos del destinatario");
        Exitoso(listaDos, "listar avisos del otro usuario");
        Assert.Contains(listaUno.Valor, n => n.Id == privado);
        Assert.Contains(listaUno.Valor, n => n.Id == general);
        Assert.DoesNotContain(listaDos.Valor, n => n.Id == privado);
        Assert.Contains(listaDos.Valor, n => n.Id == general);
        var prohibido = await Send(mundo, new MarcarNotificacionLeida(privado, loginDos.Valor.Codigo), loginDos.Valor);
        Assert.False(prohibido.EsExitoso);
        Assert.False(await Db(mundo, db => db.Notificaciones.Where(n => n.Id == privado).Select(n => n.Leida).SingleAsync()));
        Exitoso(await Send(mundo, new MarcarNotificacionLeida(privado, loginUno.Valor.Codigo), loginUno.Valor), "marcar aviso propio");
        Exitoso(await Send(mundo, new MarcarNotificacionLeida(general, loginDos.Valor.Codigo), loginDos.Valor), "marcar aviso general");
    }

    [Fact]
    public async Task OperadorConTurnoAbierto_NoPuedeDesactivarseNiPerderPermisoHastaCerrar()
    {
        var mundo = await MundoLogueadoAsync("operador-turno-activo");
        var rolOperador = await Send(mundo, new CrearRol("Operador caja prueba", null, [Permisos.AhorrosOperar], mundo.Usuario));
        Exitoso(rolOperador, "crear rol de operador");
        var rolSinCaja = await Send(mundo, new CrearRol("Consulta sin caja prueba", null, [Permisos.ClientesConsultar], mundo.Usuario));
        Exitoso(rolSinCaja, "crear rol sin caja");
        var usuario = await Send(mundo, new RegistrarUsuario("operador.turno", "Operador de prueba", "Prueba123!", rolOperador.Valor, mundo.Usuario));
        Exitoso(usuario, "crear operador");
        var login = await Send(mundo, new AutenticarUsuario("operador.turno", "Prueba123!"));
        Exitoso(login, "autenticar operador");
        var (cajaId, personalId) = await Db(mundo, async db =>
        {
            var agencia = await db.Sucursales.Select(s => s.Id).FirstAsync();
            var caja = Caja.Crear("Caja operador prueba", agencia);
            var persona = Personal.Crear("Operador", "Prueba", "1710034065", "0999999999", agencia, false);
            persona.EnlazarUsuario(usuario.Valor);
            db.Cajas.Add(caja);
            db.Personal.Add(persona);
            await db.SaveChangesAsync();
            return (caja.Id, persona.Id);
        });
        var apertura = await Send(mundo, new AbrirTurno(cajaId, personalId, 0m, mundo.Usuario));
        Exitoso(apertura, "abrir turno asignado al operador");

        var desactivar = await Send(mundo, new DesactivarUsuario(usuario.Valor, mundo.Usuario));
        var asignar = await Send(mundo, new AsignarRol(usuario.Valor, rolSinCaja.Valor, mundo.Usuario));
        Assert.False(desactivar.EsExitoso);
        Assert.False(asignar.EsExitoso);
        await Db(mundo, async db =>
        {
            var persistido = await db.Usuarios.SingleAsync(u => u.Id == usuario.Valor);
            Assert.True(persistido.Activo);
            Assert.Equal(rolOperador.Valor, persistido.RolId);
            Assert.True((await db.TurnosCaja.SingleAsync(t => t.Id == apertura.Valor)).EstaAbierto);
            return true;
        });

        Exitoso(await Send(mundo, new CerrarTurno(apertura.Valor, 0m, login.Valor.Codigo), login.Valor), "cerrar turno por su operador");
        Exitoso(await Send(mundo, new DesactivarUsuario(usuario.Valor, mundo.Usuario)), "desactivar después del cierre");
        Assert.False(await Db(mundo, db => db.Usuarios.Where(u => u.Id == usuario.Valor).Select(u => u.Activo).SingleAsync()));
    }

    [Fact]
    public async Task Caja_RevocacionEntreLaAutorizacionYElGuardadoConservaLosSaldos()
    {
        var mundo = await MundoLogueadoAsync("revocar-antes-del-guardado");
        var (cajaId, personalId) = await Db(mundo, async db =>
        {
            var agencia = await db.Sucursales.Select(s => s.Id).FirstAsync();
            var caja = Caja.Crear("Caja de prueba", agencia);
            var persona = Personal.Crear("Cajera", "Prueba", "1710034065", "0999999999", agencia, false);
            db.Cajas.Add(caja);
            db.Personal.Add(persona);
            await db.SaveChangesAsync();
            return (caja.Id, persona.Id);
        });
        using var alcance = mundo.Boot.Services.CreateScope();
        var servicios = alcance.ServiceProvider;
        var auditoria = ActivatorUtilities.CreateInstance<AuditLoggingBehavior<AbrirTurno, Resultado<Guid>>>(servicios);
        var autorizacion = ActivatorUtilities.CreateInstance<AutorizacionBehavior<AbrirTurno, Resultado<Guid>>>(servicios);
        var handler = servicios.GetRequiredService<IRequestHandler<AbrirTurno, Resultado<Guid>>>();
        var comando = new AbrirTurno(cajaId, personalId, 500m, mundo.Usuario);

        var resultado = await Rejected(mundo.Boot, () => auditoria.Handle(comando, token =>
            autorizacion.Handle(comando, async ct =>
            {
                await Db(mundo, async db =>
                {
                    var operadora = await db.Usuarios.SingleAsync(u => u.Id == mundo.Sesion.UsuarioId, ct);
                    operadora.Bloquear();
                    return await db.SaveChangesAsync(ct);
                });
                return await handler.Handle(comando, ct);
            }, token), CancellationToken.None), "antes de guardar", "Usuarios");

        Assert.Equal("FORBIDDEN", Assert.Single(resultado.Errores).Codigo);
        Assert.False(servicios.GetRequiredService<SICAFIN.Desktop.Services.SesionActual>().Autenticado);
        Assert.True(await Db(mundo, db => db.AuditoriaComandos.AnyAsync(a => a.Accion == nameof(AbrirTurno) && !a.Exitoso)));
    }

    [Fact]
    public async Task Recuperacion_UsaLaAutenticacionRealYLaBaseCifradaDeDesktop()
    {
        var mundo = await MundoLogueadoAsync("revalidar-respaldo");
        var gestor = mundo.Boot.Services.GetRequiredService<GestorRespaldosLocales>();
        var respaldo = await gestor.CrearAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => gestor.ProgramarRecuperacionAsync(respaldo, "no-es-la-clave"));
        Assert.False(gestor.HayRecuperacionPendiente);

        await gestor.ProgramarRecuperacionAsync(respaldo, ClaveAdmin);
        Assert.True(gestor.HayRecuperacionPendiente);
        await gestor.CancelarRecuperacionAsync();
        Assert.False(gestor.HayRecuperacionPendiente);

        await Db(mundo, async db =>
        {
            var cuenta = await db.Usuarios.SingleAsync(u => u.Id == mundo.Sesion.UsuarioId);
            cuenta.Bloquear();
            return await db.SaveChangesAsync();
        });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => gestor.CrearAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => gestor.CancelarRecuperacionAsync());
    }

    [Fact]
    public async Task AdministradorDeUsuarios_PuedeAsignarRolPeroNoConsultarCatalogoDeRoles()
    {
        var mundo = await MundoLogueadoAsync("permisos-usuarios");
        var admin = mundo.Usuario;
        var rolUsuarios = await Send(mundo, new CrearRol("Gestor de usuarios prueba", "Prueba",
            [Permisos.AdminUsuarios, Permisos.ClientesConsultar], admin));
        Exitoso(rolUsuarios, "crear rol gestor");
        var rolDestino = await Send(mundo, new CrearRol("Consulta prueba", "Prueba",
            [Permisos.ClientesConsultar], admin));
        Exitoso(rolDestino, "crear rol destino");
        var rolInactivo = await Send(mundo, new CrearRol("Desactivado prueba", "Prueba", [Permisos.ClientesConsultar], admin));
        Exitoso(rolInactivo, "crear rol inactivo");
        Exitoso(await Send(mundo, new DesactivarRol(rolInactivo.Valor, admin)), "desactivar rol");
        var gestor = await Send(mundo, new RegistrarUsuario("gestorprueba", "Gestor Prueba", "Prueba123!", rolUsuarios.Valor, admin));
        Exitoso(gestor, "registrar gestor");
        var destino = await Send(mundo, new RegistrarUsuario("destinoprueba", "Destino Prueba", "Prueba123!", rolDestino.Valor, admin));
        Exitoso(destino, "registrar destinatario");
        var login = await Send(mundo, new AutenticarUsuario("gestorprueba", "Prueba123!"));
        Exitoso(login, "autenticar gestor");

        var catalogo = await Send(mundo, new ListarRoles(), login.Valor);
        Assert.False(catalogo.EsExitoso);
        var asignables = await Send(mundo, new ListarRolesAsignables(), login.Valor);
        Exitoso(asignables, "consultar roles asignables");
        Assert.Contains(asignables.Valor, r => r.Id == rolDestino.Valor);
        Assert.DoesNotContain(asignables.Valor, r => r.Id == rolInactivo.Valor);
        Assert.DoesNotContain(asignables.Valor, r => r.Id == mundo.Sesion.RolId);
        var loginDestino = await Send(mundo, new AutenticarUsuario("destinoprueba", "Prueba123!"));
        Exitoso(loginDestino, "autenticar usuario sin gestión de usuarios");
        var denegado = await Send(mundo, new ListarRolesAsignables(), loginDestino.Valor);
        Assert.False(denegado.EsExitoso);
        await Rejected(mundo.Boot, () => Send(mundo, new RegistrarUsuario(
            "fueradealcance", "Fuera de alcance", "Prueba123!", mundo.Sesion.RolId, login.Valor.Codigo), login.Valor),
            "permiso");
        await Rejected(mundo.Boot, () => Send(mundo, new AsignarRol(
            destino.Valor, mundo.Sesion.RolId, login.Valor.Codigo), login.Valor), "permiso");
        await Rejected(mundo.Boot, () => Send(mundo, new AsignarRol(
            mundo.Sesion.UsuarioId, rolDestino.Valor, login.Valor.Codigo), login.Valor), "administrador");
        await Rejected(mundo.Boot, () => Send(mundo, new BloquearUsuario(
            mundo.Sesion.UsuarioId, login.Valor.Codigo), login.Valor), "alcance");
        await Rejected(mundo.Boot, () => Send(mundo, new DesbloquearUsuario(
            mundo.Sesion.UsuarioId, login.Valor.Codigo), login.Valor), "alcance");
        await Rejected(mundo.Boot, () => Send(mundo, new DesactivarUsuario(
            mundo.Sesion.UsuarioId, login.Valor.Codigo), login.Valor), "alcance");
        var asignacion = await Send(mundo, new AsignarRol(destino.Valor, rolUsuarios.Valor, login.Valor.Codigo), login.Valor);
        Exitoso(asignacion, "asignar rol con permiso de usuarios");
    }

    [Fact]
    public async Task SesionAnterior_SigueRevocadaDespuesDeDesbloquearCuenta()
    {
        var mundo = await MundoLogueadoAsync("revocacion-sesion");
        var rol = await Send(mundo, new CrearRol("Operador de socios", null, [Permisos.ClientesConsultar], mundo.Usuario));
        Exitoso(rol, "crear rol");
        var usuario = await Send(mundo, new RegistrarUsuario("operador", "Operador Prueba", "Prueba123!", rol.Valor, mundo.Usuario));
        Exitoso(usuario, "registrar operador");
        var anterior = await Send(mundo, new AutenticarUsuario("operador", "Prueba123!"));
        Exitoso(anterior, "autenticar operador");
        Exitoso(await Send(mundo, new ListarClientes(), anterior.Valor), "consultar con sesión vigente");

        Exitoso(await Send(mundo, new BloquearUsuario(usuario.Valor, mundo.Usuario)), "bloquear operador");
        Assert.Equal("FORBIDDEN", Assert.Single((await Send(mundo, new ListarClientes(), anterior.Valor)).Errores).Codigo);
        Exitoso(await Send(mundo, new DesbloquearUsuario(usuario.Valor, mundo.Usuario)), "desbloquear operador");
        Assert.Equal("FORBIDDEN", Assert.Single((await Send(mundo, new ListarClientes(), anterior.Valor)).Errores).Codigo);

        var nueva = await Send(mundo, new AutenticarUsuario("operador", "Prueba123!"));
        Exitoso(nueva, "autenticar de nuevo");
        Assert.NotEqual(anterior.Valor.RevisionSeguridad, nueva.Valor.RevisionSeguridad);
        Exitoso(await Send(mundo, new ListarClientes(), nueva.Valor), "consultar con sesión nueva");
    }

    [Fact]
    public async Task SelectorSocios_EntregaIdentificacionConPermisoOperativoYReservaExpedientes()
    {
        var mundo = await MundoLogueadoAsync("privacidad-selector");
        const string documento = "1710034065";
        var socioId = await SocioActivoAsync(mundo, documento);
        var operaciones = mundo.Sesion with { Permisos = [Permisos.AhorrosOperar] };
        var contabilidad = mundo.Sesion with { Permisos = [Permisos.ContabilidadConsultar] };

        var buscar = new BuscarSociosOperativos(documento, Pagina: int.MaxValue, TamanoPagina: int.MaxValue);
        var encontrado = await Send(mundo, buscar, operaciones);
        Exitoso(encontrado, "buscar socio desde operaciones");
        Assert.Equal(1, encontrado.Valor.Pagina);
        Assert.Equal(20, encontrado.Valor.TamanoPagina);
        var socio = Assert.Single(encontrado.Valor.Items);
        Assert.Equal(socioId, socio.Id);
        Assert.Equal(documento, socio.NumeroDocumento);
        Assert.Equal("E2E Journey", socio.NombreCompleto);
        Assert.Equal("EJ", socio.Iniciales);
        Assert.True(socio.EstaActivo);
        var consulta = await Send(mundo, new ConsultarSocioOperativo(socioId), operaciones);
        Exitoso(consulta, "identificar titular desde operaciones");
        Assert.Equal(socio, consulta.Valor);
        Assert.Equal("FORBIDDEN", Assert.Single((await Send(mundo, buscar, contabilidad)).Errores).Codigo);
        Assert.Equal("FORBIDDEN", Assert.Single((await Send(mundo, new ListarClientes(), operaciones)).Errores).Codigo);
        Assert.Equal("FORBIDDEN", Assert.Single((await Send(mundo, new ConsultarCliente(socioId), operaciones)).Errores).Codigo);
        Exitoso(await Send(mundo, new ConsultarCliente(socioId)), "consultar expediente como administrador");
    }

    [Fact]
    public async Task CuentasContables_ConsultaYRegistroExigenSusPermisosPorSeparado()
    {
        var mundo = await MundoLogueadoAsync("permisos-cuentas");
        var producto = await Enviar(mundo, new SICAFIN.Application.Productos.Comandos.CrearProductoAhorro(
            "Ahorro permisos", "Vista", 2m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "PERM"));
        Exitoso(producto, "crear producto");
        var gestorCatalogos = mundo.Sesion with { Permisos = [Permisos.CatalogosConsultar, Permisos.CatalogosGestionar] };
        var consulta = mundo.Sesion with { Permisos = [Permisos.ContabilidadConsultar] };
        var registro = mundo.Sesion with { Permisos = [Permisos.ContabilidadRegistrar] };
        var listar = new SICAFIN.Application.Contabilidad.Consultas.ListarMapeosRolProducto(producto.Valor);
        var guardar = new SICAFIN.Application.Contabilidad.Comandos.GuardarMapeosContablesProducto(producto.Valor, "Ahorro",
            [new("ReferenciaFondos", "1.1.01.05.05")], mundo.Usuario);
        Assert.False((await Enviar(mundo, listar, gestorCatalogos)).EsExitoso);
        Assert.False((await Enviar(mundo, listar, registro)).EsExitoso);
        Exitoso(await Enviar(mundo, listar, consulta), "consultar cuentas");
        Assert.False((await Enviar(mundo, guardar, consulta)).EsExitoso);
        Exitoso(await Enviar(mundo, guardar, registro), "registrar cuenta");
    }

}
