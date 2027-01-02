using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ProteccionDatos;

[Trait("Categoria", "Integracion")]
public sealed class ListadoEvidenciasIncidentePruebas : BaseDePrueba
{
    [Fact]
    public void ListaSoloMetadatosMinimos()
    {
        var metodo = Assert.Single(ServicioSeguridadYAdministracion.Descriptor.Methods,
            m => m.Name == "ListarEvidenciasIncidente");
        var fila = metodo.OutputType.FindFieldByName("filas").MessageType;
        Assert.Equal(["archivo_id", "referencia", "registrado_en"], fila.Fields.InFieldNumberOrder().Select(c => c.Name));
    }

    [Fact]
    public async Task ListarAsync_AislaPropietarioClasificacionPermisoYBusquedaInsensible()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var actorId = Guid.CreateVersion7();
        var otroId = Guid.CreateVersion7();
        var sesionActor = Guid.CreateVersion7();
        var sesionOtro = Guid.CreateVersion7();
        var personaActor = Guid.CreateVersion7();
        var personaOtro = Guid.CreateVersion7();
        var rolId = Guid.CreateVersion7();
        var politicaId = "01920000-0000-7000-8000-0000000000b1";
        var evidenciaPropia = Guid.CreateVersion7();
        var evidenciaReservada = Guid.CreateVersion7();
        var evidenciaAjena = Guid.CreateVersion7();
        var documentoInforme = Guid.CreateVersion7();
        var fabrica = CrearFabricaOperativaConSesionActual();
        var huella = new string('a', 64);
        using (var cn = AbrirConexion())
        {
            cn.Execute("""
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES
                    (@personaActor, 'N', 'C', '0102030421', 'Actor', 'Uno', '1990-01-01', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'),
                    (@personaOtro, 'N', 'C', '0102030422', 'Otro', 'Dos', '1990-01-01', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z');
                INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
                VALUES
                    (@actorId, @personaActor, 'actor.evidencias', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA', 0, 'ACTIVO', '2026-01-01'),
                    (@otroId, @personaOtro, 'otro.evidencias', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA', 0, 'ACTIVO', '2026-01-01');
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES
                    (@sesionActor, @actorId, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Prueba', 'EXITO', @huellaActor),
                    (@sesionOtro, @otroId, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Prueba', 'EXITO', @huellaOtro);
                INSERT INTO aud_rol (rol_id, nombre) VALUES (@rolId, 'ROL_EVIDENCIAS_TEST');
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por) VALUES (@actorId, @rolId, '2026-01-01', @sistemaId);
                """, new
            {
                personaActor = personaActor.ToString("D"),
                personaOtro = personaOtro.ToString("D"),
                actorId = actorId.ToString("D"),
                otroId = otroId.ToString("D"),
                sesionActor = sesionActor.ToString("D"),
                sesionOtro = sesionOtro.ToString("D"),
                huellaActor = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                huellaOtro = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                rolId = rolId.ToString("D"),
            });
        }

        SesionDePrueba = sesionActor;
        using (var cn = AbrirConexion())
        {
            cn.Execute("""
                INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_en, registrado_por, politica_retencion_id)
                VALUES
                    (@evidenciaPropia, 'propia.pdf', 'EVIDENCIA', 'CONFIDENCIAL', @huella, 10, '2026-11-20T14:30:00.000Z', @actorId, @politicaId),
                    (@evidenciaReservada, 'pla.pdf', 'EVIDENCIA', 'RESERVADA_PLA', @huella, 10, '2026-11-21T14:30:00.000Z', @actorId, @politicaId),
                    (@documentoInforme, 'informe.pdf', 'INFORME', 'PUBLICA', @huella, 10, '2026-11-23T14:30:00.000Z', @actorId, @politicaId);
                """, new
            {
                politicaId,
                actorId = actorId.ToString("D"),
                evidenciaPropia = evidenciaPropia.ToString("D"),
                evidenciaReservada = evidenciaReservada.ToString("D"),
                documentoInforme = documentoInforme.ToString("D"),
                huella,
            });
        }

        SesionDePrueba = sesionOtro;
        using (var cn = AbrirConexion())
        {
            cn.Execute("""
                INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_en, registrado_por, politica_retencion_id)
                VALUES (@evidenciaAjena, 'ajena.pdf', 'EVIDENCIA', 'INTERNA', @huella, 10, '2026-11-22T14:30:00.000Z', @otroId, @politicaId);
                """, new
            {
                politicaId,
                otroId = otroId.ToString("D"),
                evidenciaAjena = evidenciaAjena.ToString("D"),
                huella,
            });
        }

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

        var sesion = new SesionActual();
        var sesionesRepo = new SesionUsuarioRepositorio(new ConsultaSql(fabrica));
        var ejecutor = new EjecutorConsultaAutorizada(sesion, sesionesRepo, new TraductorErroresRespaldo());
        var repo = new ListadoEvidenciasIncidenteRepositorio(fabrica);
        var servicio = new ServicioListarEvidenciasIncidente(ejecutor, repo);

        using (SesionActual.Establecer(actorId, "actor.evidencias", Guid.CreateVersion7(), ["ROL_EVIDENCIAS_TEST"]))
        {
            var denegada = await servicio.ListarAsync(new(string.Empty, 1, 8), ct);
            Assert.True(denegada.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error?.Codigo);

            using (var cn = AbrirConexion())
            {
                cn.Execute("INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                    new { rolId = rolId.ToString("D"), permiso = CatalogoPermisos.GestionarIncidenteDeSeguridad });
            }

            var todas = await servicio.ListarAsync(new(string.Empty, 1, 8), ct);
            Assert.True(todas.Exito);
            var fila = Assert.Single(todas.Datos!.Filas);
            Assert.Equal(evidenciaPropia.ToString("D"), fila.ArchivoId);
            Assert.DoesNotContain(evidenciaPropia.ToString("D"), fila.Referencia);

            var porFecha = await servicio.ListarAsync(new("2026-11-20t14:30:00.000z", 99, 8), ct);
            Assert.True(porFecha.Exito);
            Assert.Equal(1, porFecha.Datos!.Pagina);
            Assert.Single(porFecha.Datos.Filas);
        }
    }
}
