using Dapper;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Reportes;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Reportes;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Reportes;

public sealed class TableroIndicadoresIntegracionPruebas : BaseDePrueba
{
    [Fact]
    public async Task Consulta_RechazaSesionAnonimaSinAbrirConsultaInstitucional()
    {
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioTablero(new SesionActual(), reloj);

        var resultado = await servicio.Consultar(null, null, "30D", null, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-SESION", resultado.Error.Codigo);
    }

    [Fact]
    public async Task AdaptadorGrpc_DevuelveErrorTecnicoCuandoServicioEsNulo()
    {
        var grpc = new TableroIndicadoresGrpc(null);
        var respuesta = await grpc.ObtenerResumenTableroPorRol(
            new ResumenTableroSolicitud(),
            new ContextoLlamadaGrpcFake());

        Assert.False(respuesta.Exito);
        Assert.Equal("E-REP-TABLERO-SERVICIO", respuesta.Error.Codigo);
        Assert.Equal(TipoError.Tecnico, respuesta.Error.Tipo);
    }

    [Fact]
    public async Task Repositorio_ConsultaAgregadosDeLosDoceBloquesSobreEsquemaReal()
    {
        var repositorio = new TableroIndicadoresRepositorio(CrearFabricaOperativaConSesionActual());
        Assert.True(await repositorio.UsuarioActivo(SesionActual.UsuarioSistemaId, TestContext.Current.CancellationToken));
        string[] claves =
        [
            "TURNO_Y_PROYECCION", "SUPERVISION_CAJA", "SOCIOS", "RESUMEN_AHORROS", "RESUMEN_CARTERA",
            "FLUJO_FINANCIERO", "MORA_Y_VENCIMIENTOS", "RANKING_AHORROS", "CONTABILIDAD_Y_TESORERIA",
            "CUMPLIMIENTO_PLA", "GOBIERNO_Y_DERECHOS", "AUDITORIA_Y_SEGURIDAD",
        ];
        foreach (var clave in claves)
        {
            var datos = await repositorio.ConsultarBloque(
                clave,
                SesionActual.UsuarioSistemaId,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 22),
                TestContext.Current.CancellationToken);
            Assert.NotNull(datos);
            Assert.All(datos.Indicadores, dato => Assert.True(dato.Valor >= 0 || dato.Clave is "FLUJO_NETO" or "PROYECCION_7_DIAS"));
            Assert.InRange(datos.Ranking.Count, 0, 5);
            Assert.InRange(datos.TramosMora.Count, 0, 4);
            if (clave == "SOCIOS")
            {
                Assert.DoesNotContain(datos.Indicadores, dato => dato.Clave == "SOCIOS_PENDIENTES");
                Assert.Contains(datos.Series, serie => serie.Clave == "COMPOSICION_SOCIOS");
            }

            if (clave == "RESUMEN_CARTERA")
            {
                Assert.DoesNotContain(datos.Indicadores, dato => dato.Clave == "AHORRO_ACTIVO");
                Assert.Contains(datos.Series, serie => serie.Clave == "CAPITAL_POR_PRODUCTO");
                Assert.Contains(datos.Series, serie => serie.Clave == "RECUPERACION_CRONOGRAMA");
                Assert.All(datos.Series.Where(serie => serie.Clave == "CAPITAL_POR_PRODUCTO"), serie => Assert.InRange(serie.Puntos.Count, 0, 6));
            }

            if (clave == "FLUJO_FINANCIERO")
            {
                var entradas = Assert.Single(datos.Indicadores, dato => dato.Clave == "ENTRADAS").Valor;
                var salidas = Assert.Single(datos.Indicadores, dato => dato.Clave == "SALIDAS").Valor;
                var neto = Assert.Single(datos.Indicadores, dato => dato.Clave == "FLUJO_NETO").Valor;
                Assert.Equal(entradas - salidas, neto);
            }
        }
    }

    [Fact]
    public async Task Servicio_AutorizaLosBloquesPorRolYAislaRbacEstrictamente()
    {
        using var ambitoSistema = new SesionActual().AmbitoSistema();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        const string sistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        var indice = 0;

        var rolesIds = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var cn = AbrirConexion())
        {
            var filas = await cn.QueryAsync<(string Nombre, string Id)>("SELECT nombre, rol_id FROM aud_rol;");
            foreach (var (nombre, id) in filas)
            {
                rolesIds[nombre] = id;
            }
        }

        async Task<HashSet<string>> ConsultarClaves(string rolNombre)
        {
            var seq = ++indice;
            var personaId = Guid.CreateVersion7();
            var usuarioId = Guid.CreateVersion7();
            var rolId = rolesIds[rolNombre];
            using (var conexion = AbrirConexion())
            {
                await conexion.ExecuteAsync("""
                    INSERT INTO per_persona (
                        persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                        fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                        actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                    ) VALUES (
                        @personaId, 'N', 'P', @ident, 'Prueba', @rolNombre,
                        '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                        'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
                    );
                    INSERT INTO aud_usuario (
                        usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                    ) VALUES (@usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 0, 'ACTIVO', '2026-01-01');
                    INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                    VALUES (@usuarioId, @rolId, '2026-11-26', NULL, @sistemaId);
                    """, new
                {
                    personaId = personaId.ToString("D"),
                    usuarioId = usuarioId.ToString("D"),
                    ident = $"TABR-{seq:D4}",
                    rolNombre,
                    nombreUsuario = $"tab.{seq:D2}",
                    rolId,
                    sistemaId,
                });
            }

            using (SesionActual.Establecer(usuarioId, $"tab.{seq:D2}", SesionActual.SesionTecnicaSistemaId, [rolNombre]))
            {
                var servicio = CrearServicioTablero(new SesionActual(), reloj);
                var respuesta = await servicio.Consultar(null, null, "30D", null, TestContext.Current.CancellationToken);
                Assert.False(respuesta.EsFallo, respuesta.EsFallo ? respuesta.Error?.Mensaje : null);
                return Assert.IsType<ResumenTableroPorRolDto>(respuesta.Datos).Bloques.Select(b => b.Clave).ToHashSet(StringComparer.Ordinal);
            }
        }

        var cajero = await ConsultarClaves("CAJERO");
        Assert.Contains("TURNO_Y_PROYECCION", cajero);
        Assert.DoesNotContain("FLUJO_FINANCIERO", cajero);
        Assert.DoesNotContain("SOCIOS", cajero);
        Assert.DoesNotContain("RANKING_AHORROS", cajero);
        Assert.DoesNotContain("RESUMEN_CARTERA", cajero);
        Assert.DoesNotContain("RESUMEN_AHORROS", cajero);
        Assert.DoesNotContain("CUMPLIMIENTO_PLA", cajero);

        var secretario = await ConsultarClaves("SECRETARIO");
        Assert.Contains("GOBIERNO_Y_DERECHOS", secretario);
        Assert.DoesNotContain("CUMPLIMIENTO_PLA", secretario);
        Assert.DoesNotContain("AUDITORIA_Y_SEGURIDAD", secretario);

        var cumplimiento = await ConsultarClaves("OFICIAL_CUMPLIMIENTO");
        Assert.Contains("CUMPLIMIENTO_PLA", cumplimiento);
        Assert.DoesNotContain("AUDITORIA_Y_SEGURIDAD", cumplimiento);
        Assert.DoesNotContain("GOBIERNO_Y_DERECHOS", cumplimiento);

        var credito = await ConsultarClaves("OFICIAL_CREDITO");
        Assert.Contains("RESUMEN_CARTERA", credito);
        Assert.Contains("MORA_Y_VENCIMIENTOS", credito);
        Assert.DoesNotContain("RESUMEN_AHORROS", credito);
        Assert.DoesNotContain("RANKING_AHORROS", credito);

        var admin = await ConsultarClaves("ADMINISTRADOR_SISTEMA");
        Assert.Contains("AUDITORIA_Y_SEGURIDAD", admin);
        Assert.DoesNotContain("RANKING_AHORROS", admin);
        Assert.DoesNotContain("CUMPLIMIENTO_PLA", admin);

        var representante = await ConsultarClaves("REPRESENTANTE_LEGAL");
        Assert.Contains("RESUMEN_CARTERA", representante);
        Assert.Contains("RESUMEN_AHORROS", representante);
        Assert.Contains("RANKING_AHORROS", representante);
        Assert.DoesNotContain("CUMPLIMIENTO_PLA", representante);
    }

    private ServicioObtenerResumenTableroPorRol CrearServicioTablero(ISesion sesion, TimeProvider reloj)
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        return new ServicioObtenerResumenTableroPorRol(
            sesion,
            new SesionUsuarioRepositorio(new ConsultaSql(fabrica)),
            new TableroIndicadoresRepositorio(fabrica),
            new TraductorErrores(),
            reloj);
    }
}
