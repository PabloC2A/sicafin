using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.ControlAcceso;
#if !SOLO_BACKEND
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
#endif
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

/// <summary>
/// Validación integral (Fase 4 y Fase 5): verifica que una caja con un único operador integral
/// puede autenticarse, recibir únicamente pantallas de capacidades habilitadas en el Escritorio,
/// admitir socios sin Gobierno corporativo, consultar el historial funcional de auditoría sin rol AUDITOR
/// y generar/verificar un respaldo cifrado íntegro.
/// </summary>
public sealed class JornadaUnipersonalValidacionIntegralPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 17, 0, 0, TimeSpan.Zero);

    public JornadaUnipersonalValidacionIntegralPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

#if !SOLO_BACKEND
    [Fact]
    public async Task NavegacionEscritorioOperadorIntegralOcultaModulosDeshabilitadosYExponeNucleoYHistorial()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var derivador = new DerivadorClavesRapidoPrueba();
        var repoCap = new CapacidadInstitucionalRepositorio(consultas);

        await CrearOperadorUnicoAsync("contadora.unica", derivador.Derivar("CajaUnica#2026!"), ct);

        var servicioLogin = new ServicioIniciarSesion(
            uow,
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5,
            capacidadesInstitucionales: repoCap);

        var login = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), "contadora.unica", "CajaUnica#2026!", "127.0.0.1", "PC-Caja-01"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : null);

        var sesionCliente = new ContextoSesionCliente(new ResultadoInicioSesionCliente(
            login.Valor.SesionUsuarioId,
            login.Valor.UsuarioId,
            login.Valor.NombreUsuario,
            login.Valor.TokenSesion ?? "token-prueba",
            login.Valor.Roles,
            login.Valor.Permisos,
            login.Valor.Capacidades));

        // Módulos del núcleo financiero + historial de auditoría visibles para 1 sola persona
        var descriptorIntegridad = RegistroDescriptoresPantallas.Obtener(typeof(PantallaIntegridadAuditoriaViewModel))!;
        var descriptorAsientos = RegistroDescriptoresPantallas.Obtener(typeof(PantallaAsientosContablesViewModel))!;
        var descriptorPresupuesto = RegistroDescriptoresPantallas.Obtener(typeof(PantallaPresupuestoViewModel))!;
        var descriptorNomina = RegistroDescriptoresPantallas.Obtener(typeof(PantallaNominaViewModel))!;
        var descriptorAuditoriaInterna = RegistroDescriptoresPantallas.Obtener(typeof(PantallaAuditoriasYHallazgosViewModel))!;

        Assert.Equal("Historial de auditoría", descriptorIntegridad.Seccion);
        Assert.True(descriptorIntegridad.PuedeAcceder(sesionCliente, new PantallaPrueba(["d14.verificar_bitacora_y_documentos"])));
        Assert.True(descriptorAsientos.PuedeAcceder(sesionCliente, new PantallaPrueba(["d8.registrar_asiento_manual"])));

        // Módulos deshabilitados por defecto ocultos automáticamente en el escritorio
        Assert.False(descriptorPresupuesto.PuedeAcceder(sesionCliente, new PantallaPrueba(["d8.elaborar_presupuesto_y_seguir_su_ejecucion"])));
        Assert.False(descriptorNomina.PuedeAcceder(sesionCliente, new PantallaPrueba(["d8.liquidar_rol_de_pagos"])));
        Assert.False(descriptorAuditoriaInterna.PuedeAcceder(sesionCliente, new PantallaPrueba(["d14.planificar_y_ejecutar_auditoria"])));
    }

#endif

    [Fact]
    public async Task RespaldoCifradoYVerificacionArranqueEnBaseV13SonIntegros()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaCifrada = Path.Combine(CarpetaTemporal, "caja-v13-produccion.db");
        const string clave = "ClaveRespaldoIntegral#2026!";
        FabricaConexiones.CrearBaseCifradaParaPruebas(rutaCifrada, clave);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaCifrada,
                ClaveBase = clave,
                Proteccion = ProteccionClave.Ninguna,
            },
            SesionActual.ObtenerSesionSql);

        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var respaldo = new RespaldoBase(fabrica, new RelojPrueba(Instante));
        var rutaCopia = Path.Combine(CarpetaTemporal, "respaldo-v13.db");
        var copia = await respaldo.GenerarCopia(rutaCopia, ct);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : null);
        Assert.True(File.Exists(rutaCopia));

        // La copia cifrada arranca en estado Operativo v13 con todas las capacidades y 0 rupturas de bitácora
        var fabricaCopia = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaCopia,
                ClaveBase = clave,
                Proteccion = ProteccionClave.Ninguna,
            },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabricaCopia.VerificarArranque().Estado);

        var consultasCopia = new ConsultaSql(fabricaCopia);
        var capacidades = await new CapacidadInstitucionalRepositorio(consultasCopia).ListarTodas(ct);
        Assert.Equal(23, capacidades.Count);
        Assert.Equal(0L, await new EventoOperacionRepositorio(consultasCopia).ContarRupturasCadenaTecnica(ct));
    }

    private async Task CrearOperadorUnicoAsync(string nombreUsuario, string hashClave, CancellationToken ct)
    {
        using var conn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var rolId = await conn.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = PermisosSistema.RolOperadorIntegral },
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1710034065', 'Contadora', 'Unica', NULL,
                '1988-08-12', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-12-14T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 'ACTIVO', 0, '2026-12-14'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sys);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId,
                sys = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            cancellationToken: ct));
    }

#if !SOLO_BACKEND
    private sealed class PantallaPrueba(IReadOnlyList<string> permisos) : IPantalla
    {
        public string Modulo => "Prueba";
        public string Titulo => "Prueba";
        public IReadOnlyList<string> Permisos => permisos;
    }

#endif

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
