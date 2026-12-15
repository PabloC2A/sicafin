using System.Collections;
using System.Globalization;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Contabilidad;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Gobierno;
using SICAFIN.Servicio.Modulos.PrevencionLavado;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Servicio;

[Trait("Categoria", "Servicio")]
[Trait("Historia", "W6")]
public sealed class ConsultasLecturaGrpcPruebas : BaseDePrueba
{
    public ConsultasLecturaGrpcPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task Contabilidad_ConsultarPlanCuentasYMatrizContable_RetornaProyeccionesDesdeBase()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();

        var tipoId = conexion.ExecuteScalar<string>(
            "SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEPOSITO_AHORRO' LIMIT 1;")
            ?? conexion.ExecuteScalar<string>("SELECT tipo_id FROM tes_tipo_transaccion LIMIT 1;")!;
        var cuentaDebeId = conexion.ExecuteScalar<string>(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105' LIMIT 1;")!;
        var cuentaHaberId = conexion.ExecuteScalar<string>(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '210135' LIMIT 1;")!;

        var matrizId = Guid.CreateVersion7().ToString("D");
        EstablecerSesionSistema(conexion, () =>
        {
            conexion.Execute(
                """
                INSERT INTO con_matriz_contable (
                    matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                    cuenta_debe_id, cuenta_haber_id, vigente_desde
                ) VALUES (
                    @matrizId, @tipoId, 'CAPITAL', NULL, NULL, NULL,
                    @cuentaDebeId, @cuentaHaberId, '2026-11-26'
                );
                """,
                new { matrizId, tipoId, cuentaDebeId, cuentaHaberId });
        });

        await using var alcance = ConstruirAlcanceDi();
        var grpc = ActivatorUtilities.CreateInstance<ContabilidadYCierreGrpc>(alcance.ServiceProvider);
        var contexto = CrearContextoGrpc(ct);

        var cajeroId = CrearUsuarioConRol(conexion, "CAJERO");
        using (SesionActual.Establecer(cajeroId, "cajero.d8", Guid.CreateVersion7(), ["CAJERO"]))
        {
            var planDenegado = await InvocarGrpcAsync(
                grpc, nameof(ContabilidadYCierreGrpc.ConsultarPlanCuentas), Contrato("Contabilidad.ConsultarPlanCuentasSolicitud"), contexto);
            Assert.False(Leer<bool>(planDenegado, "exito"));
            Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(planDenegado, "error")!, "codigo"));

            var matrizDenegada = await InvocarGrpcAsync(
                grpc, nameof(ContabilidadYCierreGrpc.ConsultarMatrizContable), Contrato("Contabilidad.ConsultarMatrizContableSolicitud"), contexto);
            Assert.False(Leer<bool>(matrizDenegada, "exito"));
            Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(matrizDenegada, "error")!, "codigo"));
        }

        var contadorId = CrearUsuarioConRol(conexion, "CONTADOR");
        using var sesionContador = SesionActual.Establecer(contadorId, "contador.d8", Guid.CreateVersion7(), ["CONTADOR"]);

        var respPlan = await InvocarGrpcAsync(
            grpc,
            nameof(ContabilidadYCierreGrpc.ConsultarPlanCuentas),
            Contrato(
                "Contabilidad.ConsultarPlanCuentasSolicitud",
                ("filtro_texto", "Efectivo"),
                ("solo_vigentes", true),
                ("solo_movimiento", true)),
            contexto);

        Assert.True(Leer<bool>(respPlan, "exito"));
        Assert.Null(LeerOpcional(respPlan, "error"));
        var cuentas = Lista(respPlan, "cuentas");
        var efectivo = Assert.Single(cuentas, c => Leer<string>(c, "codigo") == "110105");
        Assert.Equal(cuentaDebeId, Leer<string>(efectivo, "cuenta_contable_id"));
        Assert.Equal("1101", Leer<string>(efectivo, "codigo_padre"));
        Assert.True(Leer<bool>(efectivo, "movimiento"));

        var respMatriz = await InvocarGrpcAsync(
            grpc,
            nameof(ContabilidadYCierreGrpc.ConsultarMatrizContable),
            Contrato("Contabilidad.ConsultarMatrizContableSolicitud", ("filtro_texto", "110105")),
            contexto);

        Assert.True(Leer<bool>(respMatriz, "exito"));
        Assert.Null(LeerOpcional(respMatriz, "error"));
        var regla = Assert.Single(Lista(respMatriz, "reglas"), r => Leer<string>(r, "matriz_id") == matrizId);
        Assert.Equal("110105", Leer<string>(regla, "cuenta_debe_codigo"));
        Assert.Equal("210135", Leer<string>(regla, "cuenta_haber_codigo"));
        Assert.Equal("CAPITAL", Leer<string>(regla, "componente"));

        var respTipos = await InvocarGrpcAsync(
            grpc,
            nameof(ContabilidadYCierreGrpc.ConsultarMatrizContable),
            Contrato("Contabilidad.ConsultarMatrizContableSolicitud", ("modulo", "AHO")),
            contexto);

        Assert.True(Leer<bool>(respTipos, "exito"));
        var tipos = Lista(respTipos, "tipos_transaccion");
        Assert.NotEmpty(tipos);
        Assert.All(tipos, t => Assert.Equal("AHO", Leer<string>(t, "modulo")));

        var errorModulo = await InvocarGrpcAsync(
            grpc,
            nameof(ContabilidadYCierreGrpc.ConsultarMatrizContable),
            Contrato("Contabilidad.ConsultarMatrizContableSolicitud", ("modulo", "INVALIDO")),
            contexto);
        Assert.False(Leer<bool>(errorModulo, "exito"));
        Assert.Equal("E-CON-SOLICITUD", Leer<string>(LeerOpcional(errorModulo, "error")!, "codigo"));
    }

    [Fact]
    public async Task Gobierno_ConsultarOrganosYSesionesYResoluciones_RetornaProyeccionesYFiltra()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();

        var organoDirectivoId = Guid.CreateVersion7().ToString("D");
        var organoControlId = Guid.CreateVersion7().ToString("D");
        var sesionQuorumId = Guid.CreateVersion7().ToString("D");
        var sesionSinQuorumId = Guid.CreateVersion7().ToString("D");
        var archivoId = Guid.CreateVersion7().ToString("D");
        var resolucionId = Guid.CreateVersion7().ToString("D");

        EstablecerSesionSistema(conexion, () =>
        {
            conexion.Execute(
                """
                INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
                VALUES (@organoDirectivoId, 'DIRECTIVO', 0, 'SOCIOS'),
                       (@organoControlId, 'CONTROL', 0, 'REPRESENTANTES');

                INSERT INTO gob_sesion (
                    sesion_id, organo_id, clase, modalidad, inicio, fin,
                    socios_habilitados, presentes, quorum, convocatoria_numero
                ) VALUES (
                    @sesionQuorumId, @organoDirectivoId, 'ORDINARIA', 'PRESENCIAL',
                    '2026-11-26T14:00:00.000Z', '2026-11-26T16:00:00.000Z',
                    5, 4, 1, 1
                ), (
                    @sesionSinQuorumId, @organoControlId, 'EXTRAORDINARIA', 'VIRTUAL',
                    '2026-11-25T10:00:00.000Z', NULL,
                    5, 1, 0, 1
                );

                INSERT INTO cmp_archivo_digital (
                    archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                    registrado_por, politica_retencion_id
                ) VALUES (
                    @archivoId, 'acta-dir-001.pdf', 'ACTA', 'INTERNA',
                    @huella, 512, @sistemaId,
                    (SELECT politica_retencion_id FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL' LIMIT 1)
                );

                INSERT INTO gob_resolucion_organo (
                    resolucion_id, sesion_id, numero, materia, texto,
                    votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id
                ) VALUES (
                    @resolucionId, @sesionQuorumId, 'RES-DIR-2026-01', 'TASAS',
                    'Aprobar ajuste de tasas de ahorro.', 4, 0, 0, 0, @archivoId
                );
                """,
                new
                {
                    organoDirectivoId,
                    organoControlId,
                    sesionQuorumId,
                    sesionSinQuorumId,
                    archivoId,
                    huella = new string('a', 64),
                    sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                    resolucionId,
                });
        });

        await using var alcance = ConstruirAlcanceDi();
        var grpc = ActivatorUtilities.CreateInstance<GobiernoGrpc>(alcance.ServiceProvider);
        var contexto = CrearContextoGrpc(ct);

        var cajeroId = CrearUsuarioConRol(conexion, "CAJERO");
        using (SesionActual.Establecer(cajeroId, "cajero.d4", Guid.CreateVersion7(), ["CAJERO"]))
        {
            var orgDenegado = await InvocarGrpcAsync(
                grpc, nameof(GobiernoGrpc.ConsultarOrganos), Contrato("Gobierno.ConsultarOrganosSolicitud"), contexto);
            Assert.False(Leer<bool>(orgDenegado, "exito"));
            Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(orgDenegado, "error")!, "codigo"));

            var sesDenegado = await InvocarGrpcAsync(
                grpc, nameof(GobiernoGrpc.ConsultarSesionesYResoluciones), Contrato("Gobierno.ConsultarSesionesYResolucionesSolicitud"), contexto);
            Assert.False(Leer<bool>(sesDenegado, "exito"));
            Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(sesDenegado, "error")!, "codigo"));
        }

        var repLegalId = CrearUsuarioConRol(conexion, "REPRESENTANTE_LEGAL");
        using var sesionRepLegal = SesionActual.Establecer(repLegalId, "replegal.d4", Guid.CreateVersion7(), ["REPRESENTANTE_LEGAL"]);

        var solOrganos = Contrato("Gobierno.ConsultarOrganosSolicitud");
        EstablecerEnum(solOrganos, "tipo", 2);
        var respOrganos = await InvocarGrpcAsync(
            grpc,
            nameof(GobiernoGrpc.ConsultarOrganos),
            solOrganos,
            contexto);

        Assert.True(Leer<bool>(respOrganos, "exito"));
        var dir = Assert.Single(Lista(respOrganos, "organos"));
        Assert.Equal(organoDirectivoId, Leer<string>(dir, "organo_id"));
        Assert.Equal(1, LeerEnum(dir, "modalidad_asamblea"));

        var respSesiones = await InvocarGrpcAsync(
            grpc,
            nameof(GobiernoGrpc.ConsultarSesionesYResoluciones),
            Contrato(
                "Gobierno.ConsultarSesionesYResolucionesSolicitud",
                ("organo_id", organoDirectivoId),
                ("solo_con_quorum", true),
                ("fecha_desde", "2026-11-26"),
                ("fecha_hasta", "2026-11-26")),
            contexto);

        Assert.True(Leer<bool>(respSesiones, "exito"));
        var sesion = Assert.Single(Lista(respSesiones, "sesiones"));
        Assert.Equal(sesionQuorumId, Leer<string>(sesion, "sesion_id"));
        Assert.Equal(2, LeerEnum(sesion, "tipo_organo"));
        Assert.True(Leer<bool>(sesion, "quorum"));

        var resolucion = Assert.Single(Lista(respSesiones, "resoluciones"));
        Assert.Equal(resolucionId, Leer<string>(resolucion, "resolucion_id"));
        Assert.Equal("RES-DIR-2026-01", Leer<string>(resolucion, "numero"));
        Assert.Equal(3, LeerEnum(resolucion, "materia"));
        Assert.Equal(archivoId, Leer<string>(resolucion, "archivo_id"));
        Assert.Equal("acta-dir-001.pdf", Leer<string>(resolucion, "nombre_archivo"));
        Assert.Equal(512L, Leer<long>(resolucion, "tamano_acta_bytes"));

        var errorOrgano = await InvocarGrpcAsync(
            grpc,
            nameof(GobiernoGrpc.ConsultarSesionesYResoluciones),
            Contrato("Gobierno.ConsultarSesionesYResolucionesSolicitud", ("organo_id", "uuid-invalido")),
            contexto);
        Assert.False(Leer<bool>(errorOrgano, "exito"));
        Assert.Equal("E-GOB-ORGANO-REQUERIDO", Leer<string>(LeerOpcional(errorOrgano, "error")!, "codigo"));
    }

    [Fact]
    public async Task PrevencionLavado_ConsultarElementosDeLavado_RetornaListasFactoresYSenales()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();

        var listaId = Guid.CreateVersion7().ToString("D");
        var factorId = Guid.CreateVersion7().ToString("D");

        EstablecerSesionSistema(conexion, () =>
        {
            conexion.Execute(
                """
                INSERT INTO pla_lista_control (lista_id, fuente, fecha_version)
                VALUES (@listaId, 'OFAC Consolidada', '2026-11-20');

                INSERT INTO pla_factor_riesgo (factor_id, dimension, descripcion, peso, metodologia_version)
                VALUES (@factorId, 'GEOGRAFIA', 'Zona fronteriza de alto flujo', 350000, 1);
                """,
                new { listaId, factorId });
        });

        await using var alcance = ConstruirAlcanceDi();
        var grpc = ActivatorUtilities.CreateInstance<PrevencionDeLavadoGrpc>(alcance.ServiceProvider);
        var contexto = CrearContextoGrpc(ct);

        var cajeroId = CrearUsuarioConRol(conexion, "CAJERO");
        using (SesionActual.Establecer(cajeroId, "cajero.d11", Guid.CreateVersion7(), ["CAJERO"]))
        {
            var plaDenegado = await InvocarGrpcAsync(
                grpc, nameof(PrevencionDeLavadoGrpc.ConsultarElementosDeLavado), Contrato("PrevencionLavado.ConsultarElementosDeLavadoSolicitud"), contexto);
            Assert.False(Leer<bool>(plaDenegado, "exito"));
            Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(plaDenegado, "error")!, "codigo"));
        }

        var oficialId = CrearUsuarioConRol(conexion, "OFICIAL_CUMPLIMIENTO");
        using var sesionOficial = SesionActual.Establecer(oficialId, "oficial.d11", Guid.CreateVersion7(), ["OFICIAL_CUMPLIMIENTO"]);

        var respTodos = await InvocarGrpcAsync(
            grpc,
            nameof(PrevencionDeLavadoGrpc.ConsultarElementosDeLavado),
            Contrato("PrevencionLavado.ConsultarElementosDeLavadoSolicitud"),
            contexto);

        Assert.True(Leer<bool>(respTodos, "exito"));
        Assert.Contains(
            Lista(respTodos, "listas_control"),
            l => Leer<string>(l, "lista_id") == listaId && Leer<string>(l, "fuente") == "OFAC Consolidada");
        Assert.Contains(
            Lista(respTodos, "factores_riesgo"),
            f => Leer<string>(f, "factor_id") == factorId
                && LeerEnum(f, "dimension") == 4
                && Leer<long>(LeerOpcional(f, "peso")!, "millonesimas") == 350_000L);
        Assert.True(Lista(respTodos, "senales_alerta").Length >= 3);

        var solFiltrada = Contrato("PrevencionLavado.ConsultarElementosDeLavadoSolicitud", ("fecha_version_desde", "2026-11-20"));
        EstablecerEnum(solFiltrada, "dimension", 4);
        var respFiltrado = await InvocarGrpcAsync(
            grpc,
            nameof(PrevencionDeLavadoGrpc.ConsultarElementosDeLavado),
            solFiltrada,
            contexto);

        Assert.True(Leer<bool>(respFiltrado, "exito"));
        Assert.Single(Lista(respFiltrado, "listas_control"), l => Leer<string>(l, "lista_id") == listaId);
        Assert.Single(Lista(respFiltrado, "factores_riesgo"), f => Leer<string>(f, "factor_id") == factorId);

        var respErrorFecha = await InvocarGrpcAsync(
            grpc,
            nameof(PrevencionDeLavadoGrpc.ConsultarElementosDeLavado),
            Contrato("PrevencionLavado.ConsultarElementosDeLavadoSolicitud", ("fecha_version_desde", "20/11/2026")),
            contexto);
        Assert.False(Leer<bool>(respErrorFecha, "exito"));
        Assert.Equal("E-PLA-LISTA-VERSION", Leer<string>(LeerOpcional(respErrorFecha, "error")!, "codigo"));
    }

    [Fact]
    public async Task ControlAcceso_ConsultarUsuariosRolesYSuplencias_RetornaProyeccionesSinSecretos()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();

        var personaId = Guid.CreateVersion7().ToString("D");
        var usuarioId = Guid.CreateVersion7().ToString("D");
        var rolNuevoId = Guid.CreateVersion7().ToString("D");
        var rolRepLegalId = conexion.ExecuteScalar<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'REPRESENTANTE_LEGAL' LIMIT 1;")!;
        var rolOficialId = conexion.ExecuteScalar<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'OFICIAL_CUMPLIMIENTO' LIMIT 1;")!;
        var suplenciaId = Guid.CreateVersion7().ToString("D");

        var sesionUsuarioId = Guid.CreateVersion7();
        EstablecerSesionSistema(conexion, () =>
        {
            conexion.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', '1799001122', 'Lucia', 'Mendoza', NULL,
                    '1988-05-10', 'F', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 180000, 0, '2026-11-26T08:00:00.000Z'
                );

                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaId, 'lucia.mendoza',
                    '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    1, 'ACTIVO', '2026-01-01'
                );

                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolRepLegalId, '2026-01-01', NULL, @sistemaId);

                INSERT INTO aud_rol (rol_id, nombre)
                VALUES (@rolNuevoId, 'AUXILIAR_CUMPLIMIENTO_CONSULTA');

                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolNuevoId, 'd11.consultar', 250000);

                INSERT INTO aud_incompatibilidad_rol (rol_id, rol_incompatible_id, motivo)
                VALUES (@rolNuevoId, @rolRepLegalId, 'Segregación de funciones');

                INSERT INTO aud_sesion_usuario (
                    sesion_usuario_id, usuario_id, inicio, huella_token, ip, dispositivo, resultado, fin
                ) VALUES (
                    @sesionUsuarioId, @usuarioId, '2026-11-26T08:05:00.000Z', @huellaToken, '127.0.0.1', 'pruebas', 'EXITO', NULL
                );
                """,
                new
                {
                    personaId,
                    usuarioId,
                    rolRepLegalId,
                    rolNuevoId,
                    sesionUsuarioId = sesionUsuarioId.ToString("D"),
                    huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                    sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                });
        });

        SesionDePrueba = sesionUsuarioId;
        using var conexionUsuario = AbrirConexion();
        using (var ambitoUsuario = SesionActual.Establecer(Guid.Parse(usuarioId), "lucia.mendoza", sesionUsuarioId, []))
        using (var txSuplencia = conexionUsuario.BeginTransaction(deferred: false))
        {
            conexionUsuario.Execute(
                """
                INSERT INTO aud_suplencia_rol (
                    suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                    resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
                ) VALUES (
                    @suplenciaId, @usuarioId, @rolRepLegalId, @rolOficialId,
                    NULL, '2026-11-20', '2026-11-28', 'Vacaciones del titular', 'VIGENTE', @usuarioId
                );
                """,
                new
                {
                    suplenciaId,
                    usuarioId,
                    rolRepLegalId,
                    rolOficialId,
                },
                txSuplencia);
            txSuplencia.Commit();
        }

        await using var alcance = ConstruirAlcanceDi();
        var grpc = ActivatorUtilities.CreateInstance<SeguridadYAdministracionGrpc>(alcance.ServiceProvider);
        var contexto = CrearContextoGrpc(ct, alcance.ServiceProvider);

        var solicitudUsuarios = Contrato(
            "ControlAcceso.ConsultarUsuariosSolicitud",
            ("filtro_texto", "lucia"),
            ("estado", "ACTIVO"),
            ("solo_vigentes", true));
        using var sesionLectura = SesionActual.Establecer(Guid.Parse(usuarioId), "lucia.mendoza", sesionUsuarioId, []);
        var denegado = await InvocarGrpcAsync(
            grpc, nameof(SeguridadYAdministracionGrpc.ConsultarUsuarios), solicitudUsuarios, contexto);
        Assert.False(Leer<bool>(denegado, "exito"));
        Assert.Empty(Lista(denegado, "usuarios"));
        Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(denegado, "error")!, "codigo"));

        var solicitudRoles = Contrato("ControlAcceso.ConsultarRolesSolicitud", ("filtro_texto", "AUXILIAR_CUMPLIMIENTO"));
        var rolesDenegados = await InvocarGrpcAsync(
            grpc, nameof(SeguridadYAdministracionGrpc.ConsultarRoles), solicitudRoles, contexto);
        Assert.False(Leer<bool>(rolesDenegados, "exito"));
        Assert.Empty(Lista(rolesDenegados, "roles"));
        Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(rolesDenegados, "error")!, "codigo"));

        using (SesionActual.Establecer(Guid.CreateVersion7(), "auditor.lectura", Guid.CreateVersion7(), ["AUDITOR"]))
        {
            var suplenciasDenegadas = await InvocarGrpcAsync(
                grpc,
                nameof(SeguridadYAdministracionGrpc.ConsultarSuplencias),
                Contrato("ControlAcceso.ConsultarSuplenciasSolicitud"),
                contexto);
            Assert.False(Leer<bool>(suplenciasDenegadas, "exito"));
            Assert.Empty(Lista(suplenciasDenegadas, "suplencias"));
            Assert.Equal("E-SEG-PERMISO-DENEGADO", Leer<string>(LeerOpcional(suplenciasDenegadas, "error")!, "codigo"));
        }

        EstablecerSesionSistema(conexion, () =>
            conexion.Execute(
                """
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolRepLegalId, 'd13.administrar_usuarios_y_roles', 0);
                """,
                new { rolRepLegalId }));
        var respUsuarios = await InvocarGrpcAsync(
            grpc, nameof(SeguridadYAdministracionGrpc.ConsultarUsuarios), solicitudUsuarios, contexto);

        Assert.True(Leer<bool>(respUsuarios, "exito"));
        var usuario = Assert.Single(Lista(respUsuarios, "usuarios"));
        Assert.Equal(usuarioId, Leer<string>(usuario, "usuario_id"));
        Assert.Equal("1799001122", Leer<string>(usuario, "identificacion_persona"));
        Assert.Equal("Lucia Mendoza", Leer<string>(usuario, "nombre_persona"));
        Assert.True(Leer<bool>(usuario, "segundo_factor_activo"));
        var rolAsignado = Assert.Single(Lista(usuario, "roles"));
        Assert.Equal(rolRepLegalId, Leer<string>(rolAsignado, "rol_id"));
        Assert.Equal("REPRESENTANTE_LEGAL", Leer<string>(rolAsignado, "nombre_rol"));

        var respRoles = await InvocarGrpcAsync(
            grpc,
            nameof(SeguridadYAdministracionGrpc.ConsultarRoles),
            solicitudRoles,
            contexto);

        Assert.True(Leer<bool>(respRoles, "exito"));
        var rol = Assert.Single(Lista(respRoles, "roles"));
        Assert.Equal(rolNuevoId, Leer<string>(rol, "rol_id"));
        var permiso = Assert.Single(Lista(rol, "permisos"));
        Assert.Equal("d11.consultar", Leer<string>(permiso, "permiso"));
        Assert.Equal(250_000L, Leer<long>(LeerOpcional(permiso, "monto_limite")!, "centavos"));
        var incompatibles = ((IList)rol.Descriptor.FindFieldByName("roles_incompatibles_id").Accessor.GetValue(rol))
            .Cast<string>()
            .ToArray();
        Assert.Contains(rolRepLegalId, incompatibles);

        var respSuplencias = await InvocarGrpcAsync(
            grpc,
            nameof(SeguridadYAdministracionGrpc.ConsultarSuplencias),
            Contrato(
                "ControlAcceso.ConsultarSuplenciasSolicitud",
                ("usuario_suplente_id", usuarioId),
                ("solo_vigentes", true)),
            contexto);

        Assert.True(Leer<bool>(respSuplencias, "exito"));
        var suplencia = Assert.Single(Lista(respSuplencias, "suplencias"));
        Assert.Equal(suplenciaId, Leer<string>(suplencia, "suplencia_rol_id"));
        Assert.Equal("lucia.mendoza", Leer<string>(suplencia, "nombre_usuario_suplente"));
        Assert.Equal("REPRESENTANTE_LEGAL", Leer<string>(suplencia, "nombre_rol_titular"));
        Assert.Equal("OFICIAL_CUMPLIMIENTO", Leer<string>(suplencia, "nombre_rol_suplido"));
        Assert.Equal(1, LeerEnum(suplencia, "estado"));

        var errorUsuario = await InvocarGrpcAsync(
            grpc,
            nameof(SeguridadYAdministracionGrpc.ConsultarSuplencias),
            Contrato("ControlAcceso.ConsultarSuplenciasSolicitud", ("usuario_suplente_id", "no-uuid")),
            contexto);
        Assert.False(Leer<bool>(errorUsuario, "exito"));
        Assert.Equal("E-AUD-017", Leer<string>(LeerOpcional(errorUsuario, "error")!, "codigo"));
    }

    [Fact]
    public async Task ConstructoresSinConsultaSql_DevuelvenListasVaciasControladas()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var alcance = ConstruirAlcanceDi();

        var d8 = new ContabilidadYCierreGrpc(
            alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>());
        var d4 = new GobiernoGrpc(
            alcance.ServiceProvider.GetRequiredService<ServicioRegistrarSesionYResoluciones>());
        var d11 = new PrevencionDeLavadoGrpc(
            alcance.ServiceProvider.GetRequiredService<ServicioMantenerListasFactoresYSenalesDeAlerta>());

        var contexto = CrearContextoGrpc(ct);

        var r8a = await InvocarGrpcAsync(d8, nameof(ContabilidadYCierreGrpc.ConsultarPlanCuentas), Contrato("Contabilidad.ConsultarPlanCuentasSolicitud"), contexto);
        var r8b = await InvocarGrpcAsync(d8, nameof(ContabilidadYCierreGrpc.ConsultarMatrizContable), Contrato("Contabilidad.ConsultarMatrizContableSolicitud"), contexto);
        var r4a = await InvocarGrpcAsync(d4, nameof(GobiernoGrpc.ConsultarOrganos), Contrato("Gobierno.ConsultarOrganosSolicitud"), contexto);
        var r4b = await InvocarGrpcAsync(d4, nameof(GobiernoGrpc.ConsultarSesionesYResoluciones), Contrato("Gobierno.ConsultarSesionesYResolucionesSolicitud"), contexto);
        var r11 = await InvocarGrpcAsync(d11, nameof(PrevencionDeLavadoGrpc.ConsultarElementosDeLavado), Contrato("PrevencionLavado.ConsultarElementosDeLavadoSolicitud"), contexto);

        Assert.True(Leer<bool>(r8a, "exito"));
        Assert.Empty(Lista(r8a, "cuentas"));
        Assert.True(Leer<bool>(r8b, "exito"));
        Assert.Empty(Lista(r8b, "reglas"));
        Assert.True(Leer<bool>(r4a, "exito"));
        Assert.Empty(Lista(r4a, "organos"));
        Assert.True(Leer<bool>(r4b, "exito"));
        Assert.Empty(Lista(r4b, "sesiones"));
        Assert.True(Leer<bool>(r11, "exito"));
        Assert.Empty(Lista(r11, "listas_control"));
    }

    private static Guid CrearUsuarioConRol(SqliteConnection conexion, string nombreRol)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var rolId = conexion.ExecuteScalar<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombreRol LIMIT 1;",
            new { nombreRol })!;
        var sufijo = usuarioId.ToString("N")[^16..];
        var identificacion = string.Create(CultureInfo.InvariantCulture, $"17{Math.Abs(usuarioId.GetHashCode()) % 100_000_000:D8}");

        EstablecerSesionSistema(conexion, () =>
        {
            conexion.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @identificacion, 'Usuario', @nombreRol, NULL,
                    '1990-01-01', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
                );

                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaId, @nombreUsuario, @hash, 0, 'ACTIVO', '2026-01-01'
                );

                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistemaId);
                """,
                new
                {
                    personaId = personaId.ToString("D"),
                    identificacion,
                    nombreRol,
                    usuarioId = usuarioId.ToString("D"),
                    nombreUsuario = $"usr.{sufijo}",
                    hash = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA",
                    rolId,
                    sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                });
        });

        return usuarioId;
    }

    private AsyncServiceScope ConstruirAlcanceDi()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        RegistroServicios.Registrar(servicios, configuracion);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        servicios.AddSingleton(fabrica);

        var proveedor = servicios.BuildServiceProvider();
        return proveedor.CreateAsyncScope();
    }

    private static IMessage Contrato(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato(nombre, valores);

    private static T Leer<T>(IMessage mensaje, string campo) =>
        ServicioDefinirProductoDeAhorroPruebas.LeerCampo<T>(mensaje, campo);

    private static IMessage? LeerOpcional(IMessage mensaje, string campo) =>
        ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(mensaje, campo);

    private static IMessage[] Lista(IMessage mensaje, string campo) =>
        ((IList)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje))
            .Cast<IMessage>()
            .ToArray();

    private static void EstablecerEnum(IMessage mensaje, string campo, int valor)
    {
        var descriptor = mensaje.Descriptor.FindFieldByName(campo);
        descriptor.Accessor.SetValue(mensaje, Enum.ToObject(descriptor.EnumType.ClrType, valor));
    }

    private static int LeerEnum(IMessage mensaje, string campo) =>
        Convert.ToInt32(mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje), CultureInfo.InvariantCulture);

    private static async Task<IMessage> InvocarGrpcAsync(
        object grpc,
        string nombreMetodo,
        IMessage solicitud,
        ServerCallContext contexto)
    {
        var metodo = grpc.GetType().GetMethod(nombreMetodo, [solicitud.GetType(), typeof(ServerCallContext)])!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return (IMessage)await tarea;
    }

    private static void EstablecerSesionSistema(SqliteConnection conexion, Action accion)
    {
        using var ambito = SesionActual.Establecer(
            SesionActual.UsuarioSistemaId,
            "sistema",
            SesionActual.SesionTecnicaSistemaId,
            []);
        using var tx = conexion.BeginTransaction(deferred: false);
        accion();
        tx.Commit();
    }

    private static ContextoGrpcPrueba CrearContextoGrpc(CancellationToken cancellationToken, IServiceProvider? proveedor = null)
    {
        var contexto = new ContextoGrpcPrueba(cancellationToken);
        if (proveedor is not null)
        {
            contexto.UserState["__HttpContext"] = new DefaultHttpContext { RequestServices = proveedor };
        }

        return contexto;
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.pruebas/Consulta";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => cancellationToken;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => _authContext;

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
