using Dapper;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Integracion.Ahorro;

[Trait("Categoria", "Integracion")]
public sealed class ListarCuentasAhorroIntegracionPruebas : BaseDePrueba
{
    public ListarCuentasAhorroIntegracionPruebas() => SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

    [Fact]
    public async Task ConsultaAutorizaFiltraEnmascaraYPagina()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = Guid.CreateVersion7();
        var personaActor = Guid.CreateVersion7();
        var persona = Guid.CreateVersion7();
        var socio = Guid.CreateVersion7();
        var cuenta = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
              fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
              actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@personaActor, 'N', 'C', '1700000091', 'Operador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z'),
              (@persona, 'N', 'C', '1700000092', 'Ana', 'Perez', '1990-01-01', 'F', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @personaActor, 'cuentas.prueba', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @persona, 'SOC-LIST-0092', '2026-01-01', 'ACTIVO', 0);
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'CUENTAS_PRUEBA');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@actor, @rol, '2020-01-01', @sistema);
            """, new { personaActor, persona, actor, socio, rol, sistema = SesionActual.UsuarioSistemaId }, cancellationToken: ct));
        var fabrica = CrearFabricaOperativaConSesionActual();
        var consulta = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var servicio = new ServicioListarCuentasAhorro(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System),
            new ListadoCuentasAhorroRepositorio(), new UsuarioRepositorio(consulta), new SesionUsuarioRepositorio(consulta),
            new SesionActual(), traductor);
        using var ambito = SesionActual.Establecer(actor, "cuentas.prueba", Guid.CreateVersion7(), []);
        var filtro = new FiltroListadoCuentasAhorro("CTA-LIST-0092", "", 1, 8);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", (await servicio.ListarAsync(filtro, ct)).CodigoError);
        string[] permisos = ["d3.abrir_cuenta_de_ahorro", "d1.depositar_ahorro", "d1.retirar_ahorro",
            "d1.transferir_entre_cuentas", "d3.aplicar_orden_judicial_a_una_cuenta"];
        for (var i = 0; i < permisos.Length; i++)
        {
            var permiso = permisos[i];
            var rolPermiso = Guid.CreateVersion7();
            var personaPermiso = Guid.CreateVersion7();
            var usuarioPermiso = Guid.CreateVersion7();
            await cn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                  fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                  actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
                VALUES (@personaPermiso, 'N', 'C', @identificacion, 'Operador', 'Permiso', '1990-01-01', 'M', 'SOLTERO',
                  'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
                INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
                VALUES (@usuarioPermiso, @personaPermiso, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
                INSERT INTO aud_rol (rol_id, nombre) VALUES (@rolPermiso, @nombreRol);
                INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolPermiso, @permiso, 0);
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                VALUES (@usuarioPermiso, @rolPermiso, '2020-01-01', @sistema);
                """, new
            {
                personaPermiso,
                identificacion = $"170000010{i}",
                usuarioPermiso,
                nombreUsuario = $"cuentas.permiso.{i}",
                rolPermiso,
                nombreRol = $"CUENTAS_PERMISO_{i}",
                permiso,
                sistema = SesionActual.UsuarioSistemaId,
            }, cancellationToken: ct));
            using var ambitoPermiso = SesionActual.Establecer(usuarioPermiso, $"cuentas.permiso.{i}", Guid.CreateVersion7(), []);
            var vacia = await servicio.ListarAsync(filtro, ct);
            Assert.NotNull(vacia.Pagina);
            Assert.Empty(vacia.Pagina.Cuentas);
        }
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, 'd3.abrir_cuenta_de_ahorro', 0);
            INSERT INTO aho_cuenta_ahorro (cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
              fecha_apertura, saldo_contable, saldo_bloqueado, estado)
            VALUES (@cuenta, @socio, 'CTA-LIST-0092', 'V', 'DA', '2026-01-15', 5000, 1000, 'ACTIVA');
            """, new { rol, cuenta, socio }, cancellationToken: ct));
        foreach (var busqueda in new[] { "CTA-LIST-0092", "Ana Perez", "Perez Ana", "1700000092" })
        {
            var resultado = await servicio.ListarAsync(filtro with { Busqueda = busqueda, Estado = "ACTIVA" }, ct);
            Assert.NotNull(resultado.Pagina);
            var fila = Assert.Single(resultado.Pagina.Cuentas);
            Assert.Equal("****0092", fila.IdentificacionEnmascarada);
            Assert.Equal(4000L, fila.SaldoDisponibleCentavos);
            Assert.Equal(1, resultado.Pagina.TotalRegistros);
        }
        var parcial = await servicio.ListarAsync(filtro with { Busqueda = "170000009" }, ct);
        Assert.NotNull(parcial.Pagina);
        Assert.Empty(parcial.Pagina.Cuentas);
        var otroEstado = await servicio.ListarAsync(filtro with { Estado = "BLOQUEADA" }, ct);
        Assert.NotNull(otroEstado.Pagina);
        Assert.Empty(otroEstado.Pagina.Cuentas);
        Assert.Equal("E-AHO-LISTADO-FILTRO", (await servicio.ListarAsync(filtro with { Estado = "INVALIDO" }, ct)).CodigoError);
        var fuera = await servicio.ListarAsync(filtro with { Pagina = 99 }, ct);
        Assert.NotNull(fuera.Pagina);
        Assert.Equal(1, fuera.Pagina.TotalRegistros);
        Assert.Empty(fuera.Pagina.Cuentas);

        var personaAuditor = Guid.CreateVersion7();
        var usuarioAuditor = Guid.CreateVersion7();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
              fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
              actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@personaAuditor, 'N', 'C', '1700000199', 'Auditor', 'Prueba', '1990-01-01', 'F', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@usuarioAuditor, @personaAuditor, 'cuentas.auditor', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            SELECT @usuarioAuditor, rol_id, '2020-01-01', @sistema FROM aud_rol WHERE nombre = 'AUDITOR';
            """, new { personaAuditor, usuarioAuditor, sistema = SesionActual.UsuarioSistemaId }, cancellationToken: ct));
        using var ambitoAuditor = SesionActual.Establecer(usuarioAuditor, "cuentas.auditor", Guid.CreateVersion7(), []);
        var auditor = await servicio.ListarAsync(filtro, ct);
        Assert.NotNull(auditor.Pagina);
        Assert.Single(auditor.Pagina.Cuentas);
    }
}
