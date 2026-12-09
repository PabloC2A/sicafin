using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Territorio;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D13;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-34")]
public sealed class ConfigurarInstitucionIntegracionPruebas : BaseDePrueba
{
    private const string RucCajaValido = "1190001233001";
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-1")]
    [Trait("Criterio", "SCRUM-34/CA-8")]
    [Trait("Criterio", "SCRUM-34/CA-9")]
    public async Task ConfigurarInstitucion_AdministradorYComandoRepetido_PersisteUnaSolaCajaEsIdempotenteYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararBaseTerritorialYUsuarios(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConfiguracion = CrearServicioConfiguracion(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.institucion", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var sinConfigurar = await servicioConfiguracion.ObtenerConfiguracionInstitucional(ct);
            Assert.True(sinConfigurar.EsExito);
            Assert.False(sinConfigurar.Valor.Configurada);

            var comandoId = Guid.CreateVersion7();
            var comando = CrearComandoAhorroValido(comandoId);

            var primero = await servicioConfiguracion.ConfigurarInstitucion(comando, ct);
            Assert.True(primero.EsExito, primero.EsFallo ? primero.Error.Mensaje : string.Empty);
            Assert.Equal(RucCajaValido, primero.Valor.Institucion.Ruc);
            Assert.Equal("AHORRO", primero.Valor.Institucion.TipoEntidad);
            Assert.False(primero.Valor.Institucion.SeguroDepositos);
            Assert.Equal("110150", primero.Valor.Oficina.ParroquiaId);
            Assert.Equal("GREMIO", primero.Valor.VinculoComun.Tipo);
            Assert.Null(primero.Valor.VinculoComun.VigenteHasta);

            var idempotente = await servicioConfiguracion.ConfigurarInstitucion(comando, ct);
            Assert.True(idempotente.EsExito);
            Assert.Equal(primero.Valor.Institucion.InstitucionId, idempotente.Valor.Institucion.InstitucionId);
            Assert.Equal(primero.Valor.Oficina.OficinaId, idempotente.Valor.Oficina.OficinaId);

            var consulta = await servicioConfiguracion.ObtenerConfiguracionInstitucional(ct);
            Assert.True(consulta.EsExito);
            Assert.True(consulta.Valor.Configurada);
            Assert.Equal(primero.Valor.Institucion.InstitucionId, consulta.Valor.Institucion!.InstitucionId);
            Assert.Equal(primero.Valor.Oficina.OficinaId, consulta.Valor.Oficina!.OficinaId);
            Assert.Single(consulta.Valor.HistorialVinculos);
        }

        Assert.Equal(1L, ContarFilas("reg_institucion"));
        Assert.Equal(1L, ContarFilas("reg_oficina"));
        Assert.Equal(1L, ContarFilas("reg_vinculo_comun"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-2")]
    [Trait("Criterio", "SCRUM-34/CA-8")]
    [Trait("Criterio", "SCRUM-34/CA-9")]
    public async Task ActualizarOficina_AdministradorCambiaDireccionYParroquia_ActualizaYEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 15, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararBaseTerritorialYUsuarios(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConfiguracion = CrearServicioConfiguracion(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.institucion", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var configurada = await servicioConfiguracion.ConfigurarInstitucion(CrearComandoAhorroValido(Guid.CreateVersion7()), ct);
            Assert.True(configurada.EsExito);

            var cmdAct = new ActualizarOficinaComando(
                Guid.CreateVersion7(),
                configurada.Valor.Oficina.OficinaId,
                "Av. Emiliano Ortega y Lourdes 15-80",
                "Edificio Matriz, planta baja",
                "110151",
                ExhibeAutorizacion: true);

            var actualizada = await servicioConfiguracion.ActualizarOficina(cmdAct, ct);
            Assert.True(actualizada.EsExito, actualizada.EsFallo ? actualizada.Error.Mensaje : string.Empty);
            Assert.Equal("Av. Emiliano Ortega y Lourdes 15-80", actualizada.Valor.Direccion);
            Assert.Equal("110151", actualizada.Valor.ParroquiaId);
            Assert.True(actualizada.Valor.ExhibeAutorizacion);

            var repetida = await servicioConfiguracion.ActualizarOficina(cmdAct, ct);
            Assert.True(repetida.EsExito);
            Assert.Equal(actualizada.Valor.Direccion, repetida.Valor.Direccion);
        }

        Assert.Equal(1L, ContarFilas("reg_oficina"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-3")]
    [Trait("Criterio", "SCRUM-34/CA-4")]
    [Trait("Criterio", "SCRUM-34/CA-9")]
    public async Task CambiarVinculoComun_CompatibleCierraAnterior_IncompatibleRechazaConReg002()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 30, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararBaseTerritorialYUsuarios(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConfiguracion = CrearServicioConfiguracion(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.institucion", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var configurada = await servicioConfiguracion.ConfigurarInstitucion(CrearComandoAhorroValido(Guid.CreateVersion7()), ct);
            Assert.True(configurada.EsExito);
            var institucionId = configurada.Valor.Institucion.InstitucionId;

            var incompatible = await servicioConfiguracion.CambiarVinculoComun(
                new CambiarVinculoComunComando(
                    Guid.CreateVersion7(),
                    institucionId,
                    new DateOnly(2026, 6, 30),
                    new DatosVinculoComunSolicitud("GEOGRAFICO", "Parroquia El Sagrario", "ACTA-02", new DateOnly(2026, 6, 30))),
                ct);
            Assert.True(incompatible.EsFallo);
            Assert.Equal(CodigosError.Reg002, incompatible.Error.Codigo);

            var cambioValido = await servicioConfiguracion.CambiarVinculoComun(
                new CambiarVinculoComunComando(
                    Guid.CreateVersion7(),
                    institucionId,
                    new DateOnly(2026, 6, 30),
                    new DatosVinculoComunSolicitud("BARRIAL", "Barrio San Sebastián", "ACTA-ASAMBLEA-002", new DateOnly(2026, 6, 30))),
                ct);
            Assert.True(cambioValido.EsExito, cambioValido.EsFallo ? cambioValido.Error.Mensaje : string.Empty);
            Assert.Equal(new DateOnly(2026, 6, 30), cambioValido.Valor.VinculoCerrado.VigenteHasta);
            Assert.Equal("BARRIAL", cambioValido.Valor.VinculoVigente.Tipo);
            Assert.Null(cambioValido.Valor.VinculoVigente.VigenteHasta);

            var consulta = await servicioConfiguracion.ObtenerConfiguracionInstitucional(ct);
            Assert.True(consulta.EsExito);
            Assert.Equal(2, consulta.Valor.HistorialVinculos.Count);
            Assert.Equal("BARRIAL", consulta.Valor.VinculoVigente!.Tipo);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-5")]
    [Trait("Criterio", "SCRUM-34/CA-6")]
    [Trait("Criterio", "SCRUM-34/CA-7")]
    public async Task SegundaInstitucionRucInvalidoYDisparadores_SeRechazanConCodigosCatalogadosYSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 11, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararBaseTerritorialYUsuarios(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConfiguracion = CrearServicioConfiguracion(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.institucion", "Clave!Admin#2026", ct);
        Guid institucionId;
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var comandoRucInvalido = CrearComandoAhorroValido(Guid.CreateVersion7(), ruc: "1190001234001");
            var rechazoRuc = await servicioConfiguracion.ConfigurarInstitucion(comandoRucInvalido, ct);
            Assert.True(rechazoRuc.EsFallo);
            Assert.Equal("E-REG-RUC-INVALIDO", rechazoRuc.Error.Codigo);
            Assert.Equal(0L, ContarFilas("reg_institucion"));

            var alta = await servicioConfiguracion.ConfigurarInstitucion(CrearComandoAhorroValido(Guid.CreateVersion7()), ct);
            Assert.True(alta.EsExito);
            institucionId = alta.Valor.Institucion.InstitucionId;

            var segunda = await servicioConfiguracion.ConfigurarInstitucion(
                CrearComandoAhorroValido(Guid.CreateVersion7(), ruc: "1102030887001"),
                ct);
            Assert.True(segunda.EsFallo);
            Assert.Equal(CodigosError.Reg001, segunda.Error.Codigo);
        }

        // Provoca directamente los disparadores físicos y valida su traducción vía TraductorErrores (SCRUM-81, CA-7).
        SesionDePrueba = sesionAdmin.SesionUsuarioId;
        var traductor = new TraductorErrores();
        using var cn = AbrirConexion();

        var exUnica = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                    telefono, correo_electronico, regla_socio_garante
                ) VALUES (
                    @id, '1102030887001', 'Segunda Caja', 'COMUNAL', 'SEPS-2', '2026-01-15',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', 0, '072570123', 'dos@caja.fin.ec', 'RECHAZAR_BAJA'
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D") }));
        var errorUnica = traductor.Traducir(exUnica);
        Assert.Equal(CodigosError.Reg001, errorUnica.Codigo);
        Assert.DoesNotContain("CREATE TRIGGER", errorUnica.Mensaje, StringComparison.OrdinalIgnoreCase);

        var exOficinaUnica = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO reg_oficina (
                    oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion
                ) VALUES (
                    @id, @institucionId, '110150', 'OF-2', 'Otra dirección', 1
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D"), institucionId = institucionId.ToString("D") }));
        var errorOficinaUnica = traductor.Traducir(exOficinaUnica);
        Assert.Equal(CodigosError.PersistenciaDuplicado, errorOficinaUnica.Codigo);

        var exVinculo = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO reg_vinculo_comun (
                    vinculo_id, institucion_id, tipo, entidad_referencia, documento_legal, vigente_desde
                ) VALUES (
                    @id, @institucionId, 'GEOGRAFICO', 'Parroquia', 'ACTA-X', '2026-07-01'
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D"), institucionId = institucionId.ToString("D") }));
        var errorVinculo = traductor.Traducir(exVinculo);
        Assert.Equal(CodigosError.Reg002, errorVinculo.Codigo);

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-1")]
    public async Task ConfigurarInstitucion_SinPermisoOSoloAuditor_RechazaSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 11, 30, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararBaseTerritorialYUsuarios(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConfiguracion = CrearServicioConfiguracion(reloj);

        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.institucion", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var rechazo = await servicioConfiguracion.ConfigurarInstitucion(CrearComandoAhorroValido(Guid.CreateVersion7()), ct);
            Assert.True(rechazo.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.Error.Codigo);
        }

        var sesionAuditor = await IniciarSesionAsync(servicioLogin, "auditor.institucion", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAuditor.UsuarioId, sesionAuditor.NombreUsuario, sesionAuditor.SesionUsuarioId, sesionAuditor.Roles))
        {
            var rechazoAuditor = await servicioConfiguracion.ConfigurarInstitucion(CrearComandoAhorroValido(Guid.CreateVersion7()), ct);
            Assert.True(rechazoAuditor.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoAuditor.Error.Codigo);
        }

        Assert.Equal(0L, ContarFilas("reg_institucion"));
        VerificarCadenaBitacoraIntegra();
    }

    private static ConfigurarInstitucionComando CrearComandoAhorroValido(
        Guid comandoId,
        string ruc = RucCajaValido) =>
        new(
            comandoId,
            new DatosInstitucionSolicitud(
                ruc,
                "Caja de Ahorro Productores de Loja",
                "AHORRO",
                "SEPS-ROEPS-2026-0148",
                new DateOnly(2026, 1, 15),
                "CAT-LOJA-01",
                "UAFE-LOJA-01",
                new DateOnly(2026, 2, 1),
                "ACTIVA",
                "REGULARIZADA",
                new DateOnly(2026, 12, 31),
                SeguroDepositos: false,
                "072570123",
                "gerencia@cajaloja.fin.ec",
                "RECHAZAR_BAJA",
                ExigeAprobacionAsiento: true,
                ExigeTestigoArqueo: true),
            new DatosOficinaSolicitud(
                "110150",
                "OF-LOJA-MATRIZ",
                "Calle Bernardo Valdivieso 08-45 y José Antonio Eguiguren",
                "A dos cuadras del Parque Central",
                ExhibeAutorizacion: true),
            new DatosVinculoComunSolicitud(
                "GREMIO",
                "Gremio Agrícola del Cantón Loja",
                "ACTA-CONSTITUCION-001",
                new DateOnly(2026, 1, 20)));

    private void PrepararBaseTerritorialYUsuarios(string hashClave)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO reg_provincia (provincia_id, nombre) VALUES ('11', 'Loja');
            INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1101', '11', 'Loja');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES
                ('110150', '1101', 'El Sagrario', 'URBANA'),
                ('110151', '1101', 'San Sebastián', 'URBANA');
            """,
            transaction: tx);
        tx.Commit();

        _ = SembrarUsuario(cn, "admin.institucion", hashClave, "0102030911", Rol.AdministradorSistemaId);
        _ = SembrarUsuario(cn, "cajero.institucion", hashClave, "0102030912", RolCajeroId);
        _ = SembrarUsuario(cn, "auditor.institucion", hashClave, "0102030913", Rol.AuditorId);
    }

    private static Guid SembrarUsuario(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();

        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Usuario', 'Institucion', NULL,
                '1989-03-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId = rolId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);
        tx.Commit();

        return usuarioId;
    }

    private long ContarFilas(string tabla)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>($"SELECT COUNT(*) FROM {tabla};");
    }

    private void VerificarCadenaBitacoraIntegra()
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private static async Task<SesionIniciada> IniciarSesionAsync(
        ServicioIniciarSesion servicioLogin,
        string nombreUsuario,
        string contrasenia,
        CancellationToken ct)
    {
        var login = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Consola-Admin"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : string.Empty);
        return login.Valor;
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        return new ServicioIniciarSesion(
            new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioConfigurarInstitucionYOficinas CrearServicioConfiguracion(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        return new ServicioConfigurarInstitucionYOficinas(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new InstitucionRepositorio(),
            new OficinaRepositorio(),
            new VinculoComunRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor);
    }
}
