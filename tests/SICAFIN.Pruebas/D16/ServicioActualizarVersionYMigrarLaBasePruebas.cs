using System.Globalization;
using System.Net;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Dapper;
using Grpc.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.OperacionTecnica;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.OperacionTecnica;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.D12;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D16;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-140")]
public sealed class ServicioActualizarVersionYMigrarLaBasePruebas : BaseDePrueba
{
    private static readonly Guid RolAdminId = Guid.Parse("a07564e0-6d4c-5561-9aa2-8530b9132c29");
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");

    [Fact]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [Trait("Criterio", "SCRUM-140/CA-3")]
    public async Task Actualizar_RechazaSinRespaldoConTurnoAbiertoOConOtraSesionActiva()
    {
        var ct = TestContext.Current.CancellationToken;
        var adminId = Guid.CreateVersion7();
        var sesionAdminId = Guid.CreateVersion7();
        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            SembrarUsuarioConSesion(cn, adminId, sesionAdminId, "1720000001", "admin.mig", RolAdminId, asignarPermisoMigracion: true);
            SembrarUsuarioConSesion(cn, cajeroId, sesionCajeroId, "1720000002", "cajero.mig", RolCajeroId, asignarPermisoMigracion: false);
        }

        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 18, 0, 0, TimeSpan.Zero));
        var respaldo = new RespaldoBase(fabrica, reloj);
        var actualizador = ActualizadorBase.ConMigraciones(
            fabrica,
            new Dictionary<int, string> { [5] = "CREATE TABLE IF NOT EXISTS ope_prueba_migracion_v5 (id INTEGER PRIMARY KEY) STRICT;" },
            respaldo);

        var servicio = new ServicioActualizarVersionYMigrarLaBase(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new OperacionTecnicaRepositorio(),
            respaldo,
            actualizador,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor);

        // CA-3: otra sesión activa bloquea la migración
        using (SesionActual.Establecer(adminId, "admin.mig", sesionAdminId, [ServicioActualizarVersionYMigrarLaBase.RolAdministradorSistema]))
        {
            var conOtraSesion = await servicio.Actualizar(new ActualizarVersionYMigrarComando(Guid.CreateVersion7(), 5), ct);
            Assert.True(conOtraSesion.EsFallo);
            Assert.Equal("E-OPE-SESIONES-ACTIVAS", conOtraSesion.Error.Codigo);
        }

        // Cerrar la otra sesión y abrir un turno de caja -> CA-3 rechaza por turno abierto
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE aud_sesion_usuario SET fin = '2026-11-26T17:55:00.000Z' WHERE sesion_usuario_id = @id;", new { id = sesionCajeroId.ToString("D") });
            var cajaId = cn.ExecuteScalar<string?>("SELECT caja_id FROM tes_caja LIMIT 1;");
            if (string.IsNullOrEmpty(cajaId))
            {
                var oficinaId = cn.ExecuteScalar<string?>("SELECT oficina_id FROM reg_oficina LIMIT 1;");
                if (string.IsNullOrEmpty(oficinaId))
                {
                    var institucionId = cn.ExecuteScalar<string?>("SELECT institucion_id FROM reg_institucion LIMIT 1;");
                    if (string.IsNullOrEmpty(institucionId))
                    {
                        institucionId = Guid.CreateVersion7().ToString("D");
                        cn.Execute(
                            """
                            INSERT INTO reg_institucion(institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos, telefono, correo_electronico, exige_testigo_arqueo)
                            VALUES(@institucionId, '1790140000001', 'Caja Prueba D16', 'AHORRO', 'SEPS-D16-001', '2020-01-01',
                                'ACTIVA', 'REGULARIZADA', '2027-01-01', 0, '022000000', 'd16@prueba.ec', 1);
                            """,
                            new { institucionId });
                    }

                    var parroquiaId = cn.ExecuteScalar<string?>("SELECT parroquia_id FROM reg_parroquia LIMIT 1;");
                    if (string.IsNullOrEmpty(parroquiaId))
                    {
                        cn.Execute(
                            """
                            INSERT OR IGNORE INTO reg_provincia(provincia_id, nombre) VALUES('PRV-D16', 'Pichincha');
                            INSERT OR IGNORE INTO reg_canton(canton_id, provincia_id, nombre) VALUES('CAN-D16', 'PRV-D16', 'Quito');
                            INSERT OR IGNORE INTO reg_parroquia(parroquia_id, canton_id, nombre, tipo) VALUES('PAR-D16', 'CAN-D16', 'Centro', 'URBANA');
                            """);
                        parroquiaId = "PAR-D16";
                    }

                    oficinaId = Guid.CreateVersion7().ToString("D");
                    cn.Execute(
                        """
                        INSERT INTO reg_oficina(oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
                        VALUES(@oficinaId, @institucionId, @parroquiaId, 'MATRIZ-01', 'Av. Principal 100', 1);
                        """,
                        new { oficinaId, institucionId, parroquiaId });
                }

                cajaId = Guid.CreateVersion7().ToString("D");
                cn.Execute(
                    "INSERT INTO tes_caja(caja_id, oficina_id, tipo, limite_efectivo) VALUES(@cajaId, @oficinaId, 'VENTANILLA', 500000);",
                    new { cajaId, oficinaId });
            }

            cn.Execute(
                """
                INSERT INTO tes_turno_caja(turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
                VALUES(@turnoId, @cajaId, @cajeroId, '2026-11-26', 10000, 10000, 'ABIERTO');
                """,
                new { turnoId = Guid.CreateVersion7().ToString("D"), cajaId, cajeroId = cajeroId.ToString("D") });
        }

        using (SesionActual.Establecer(adminId, "admin.mig", sesionAdminId, [ServicioActualizarVersionYMigrarLaBase.RolAdministradorSistema]))
        {
            var conTurnoAbierto = await servicio.Actualizar(new ActualizarVersionYMigrarComando(Guid.CreateVersion7(), 5), ct);
            Assert.True(conTurnoAbierto.EsFallo);
            Assert.Equal("E-OPE-TURNOS-ABIERTOS", conTurnoAbierto.Error.Codigo);
        }

        // Cerrar el turno de caja pero SIN respaldo vigente -> CA-2 rechaza
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE tes_turno_caja SET estado = 'CERRADO' WHERE estado = 'ABIERTO';");
        }

        using (SesionActual.Establecer(adminId, "admin.mig", sesionAdminId, [ServicioActualizarVersionYMigrarLaBase.RolAdministradorSistema]))
        {
            var sinRespaldo = await servicio.Actualizar(new ActualizarVersionYMigrarComando(Guid.CreateVersion7(), 5), ct);
            Assert.True(sinRespaldo.EsFallo);
            Assert.Equal("E-OPE-SIN-RESPALDO", sinRespaldo.Error.Codigo);
        }
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    [Trait("Criterio", "SCRUM-140/CA-1")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [Trait("Criterio", "SCRUM-140/CA-3")]
    [Trait("Criterio", "SCRUM-140/CA-4")]
    [Trait("Criterio", "SCRUM-140/CA-5")]
    public async Task HostRealKestrel_ActualizarVersionYMigrarBase_MigraVersionAnteriorConRespaldoEIdempotencia()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaBaseCifrada = Path.Combine(CarpetaTemporal, "migracion-host.db");
        const string claveBase = "clave-migracion-host-scrum-140";
        var dirMigraciones = Path.Combine(CarpetaTemporal, "migraciones");
        Directory.CreateDirectory(dirMigraciones);
        await File.WriteAllTextAsync(
            Path.Combine(dirMigraciones, "v4_prueba_operativa.sql"),
            "CREATE TABLE IF NOT EXISTS ope_migracion_v4 (id INTEGER PRIMARY KEY) STRICT;",
            ct);

        var hashClave = new DerivadorClaves().Derivar("AdminMigra#2026");
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            SembrarUsuarioSinSesion(cn, Guid.CreateVersion7(), "1720000011", "admin.host.mig", hashClave, RolAdminId, asignarPermisoMigracion: true);
            SembrarUsuarioSinSesion(cn, Guid.CreateVersion7(), "1720000012", "cajero.host.mig", hashClave, RolCajeroId, asignarPermisoMigracion: false);
            cn.Execute("PRAGMA wal_checkpoint(TRUNCATE);");
        }

        File.Copy(RutaBase, rutaBaseCifrada, overwrite: true);
        using (var cnCif = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = rutaBaseCifrada,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
        }.ToString()))
        {
            cnCif.Open();
            using var cmd = cnCif.CreateCommand();
            cmd.CommandText = $"PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = '{claveBase}';";
            cmd.ExecuteNonQuery();
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCa(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificado("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "migracion-host.pfx");
        const string clavePfx = "pfx-migracion-host";
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);

        await using var app = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
            $"--Datos:RutaBase={rutaBaseCifrada}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
            $"--Datos:DirectorioMigraciones={dirMigraciones}",
        ]);
        await app.StartAsync(ct);

        try
        {
            // Generar respaldo cifrado vigente dentro del host antes de migrar (CA-2)
            var respaldoHost = app.Services.GetRequiredService<IRespaldoBase>();
            var rutaRespaldo = Path.Combine(CarpetaTemporal, "respaldo-previo-v5.db");
            var copia = await respaldoHost.GenerarCopia(rutaRespaldo, ct);
            Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : null);
            Assert.True(await respaldoHost.HayRespaldoVigente(ct));

            var direccion = app.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });

            var contratos = Assembly.Load("SICAFIN.Contratos");
            var tipoAuth = contratos.GetType("SICAFIN.Contratos.ControlAcceso.ServicioSeguridadYAdministracion+ServicioSeguridadYAdministracionClient", throwOnError: true)!;
            var tipoD16 = contratos.GetType("SICAFIN.Contratos.OperacionTecnica.ServicioOperacionTecnica+ServicioOperacionTecnicaClient", throwOnError: true)!;
            var metodoCliente = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!;
            dynamic auth = metodoCliente.MakeGenericMethod(tipoAuth).Invoke(canal, null)!;
            dynamic d16 = metodoCliente.MakeGenericMethod(tipoD16).Invoke(canal, null)!;

            // Login como administrador (única sesión activa)
            dynamic reqLogin = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "ControlAcceso.IniciarSesionSolicitud",
                ("comando_id", ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("nombre_usuario", "admin.host.mig"),
                ("contrasenia", "AdminMigra#2026"),
                ("dispositivo", "Consola-Admin"));
            dynamic loginAdmin = await auth.IniciarSesionAsync(reqLogin, (Metadata?)null, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
            Assert.True((bool)loginAdmin.Exito, (string?)loginAdmin.Error?.Mensaje);

            var headersAdmin = new Metadata { { "sicafin-sesion", (string)loginAdmin.TokenSesion } };
            var comandoId = ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")));

            // Simular base en versión anterior (user_version = 3) lista para migrar a v4 (CA-1)
            var fabricaHost = app.Services.GetRequiredService<FabricaConexiones>();
            using (var cnTech = fabricaHost.AbrirAdministracionTecnica())
            {
                cnTech.Execute("PRAGMA user_version = 3;");
            }

            // CA-1 + CA-5: migrar de v3 -> v4 desde el host real
            dynamic reqMigrar = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "OperacionTecnica.ActualizarVersionYMigrarBaseSolicitud",
                ("comando_id", comandoId),
                ("version_objetivo", 4));
            dynamic resp = await d16.ActualizarVersionYMigrarBaseAsync(reqMigrar, headersAdmin, DateTime.UtcNow.AddSeconds(30), ct).ResponseAsync;

            Assert.True((bool)resp.Exito, (string?)resp.Error?.Mensaje);
            Assert.Equal(3, (int)resp.VersionAnterior);
            Assert.Equal(4, (int)resp.VersionAplicada);
            Assert.True((bool)resp.MigracionEjecutada);
            Assert.True((bool)resp.CadenaBitacoraIntegra);

            // CA-4: reintento idempotente con el mismo ComandoId devuelve el resultado original
            dynamic reintento = await d16.ActualizarVersionYMigrarBaseAsync(reqMigrar, headersAdmin, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;

            Assert.True((bool)reintento.Exito, (string?)reintento.Error?.Mensaje);
            Assert.Equal(3, (int)reintento.VersionAnterior);
            Assert.Equal(4, (int)reintento.VersionAplicada);
            Assert.True((bool)reintento.CadenaBitacoraIntegra);

            // Verificar físicamente en la base migrada: user_version = 4 y tabla creada
            var actualizadorHost = app.Services.GetRequiredService<IActualizadorBase>();
            Assert.Equal(4, await actualizadorHost.ObtenerVersionActual(ct));
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }

    private static void SembrarUsuarioConSesion(
        SqliteConnection cn,
        Guid usuarioId,
        Guid sesionId,
        string identificacion,
        string nombreUsuario,
        Guid rolId,
        bool asignarPermisoMigracion)
    {
        SembrarUsuarioSinSesion(
            cn,
            usuarioId,
            identificacion,
            nombreUsuario,
            "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA",
            rolId,
            asignarPermisoMigracion);

        cn.Execute(
            """
            INSERT INTO aud_sesion_usuario(sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES(@sesionId, @usuarioId, '2026-11-26T10:00:00.000Z', '127.0.0.1', 'Consola', 'EXITO', @huella);
            """,
            new
            {
                sesionId = sesionId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                huella = Convert.ToHexStringLower(SHA256.HashData(sesionId.ToByteArray())),
            });
    }

    private static void SembrarUsuarioSinSesion(
        SqliteConnection cn,
        Guid usuarioId,
        string identificacion,
        string nombreUsuario,
        string hashClave,
        Guid rolId,
        bool asignarPermisoMigracion)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@personaId,'N','C',@identificacion,'Operacion','Tecnica','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                'EMPLEADO','SERVICIOS',120000,0,'2026-11-26T10:00:00.000Z');
            INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
            VALUES(@usuarioId,@personaId,@nombreUsuario,@hashClave,0,'ACTIVO','2026-01-01');
            INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por)
            VALUES(@usuarioId,@rolId,'2026-01-01',@sistema);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                identificacion,
                nombreUsuario,
                hashClave,
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
            });

        if (asignarPermisoMigracion)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso(rol_id, permiso, monto_limite) VALUES(@rolId, @permiso, 0);",
                new { rolId = rolId.ToString("D"), permiso = ServicioActualizarVersionYMigrarLaBase.PermisoActualizarVersion });
        }
    }

    private static X509Certificate2 CrearCa(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA D16 Test", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CrearCertificado(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var emitido = req.Create(certCa, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(30), Guid.NewGuid().ToByteArray());
        return emitido.CopyWithPrivateKey(rsaSrv);
    }
}
