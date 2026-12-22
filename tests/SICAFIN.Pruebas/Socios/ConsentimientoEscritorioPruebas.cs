using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Dapper;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Socios;

// Estos flujos ejecutan autenticación real con un plazo de cliente y no deben competir con el resto de la suite.
[CollectionDefinition(Nombre, DisableParallelization = true)]
[Trait("Categoria", "Escritorio")]
public sealed class ColeccionAccesoEscritorioConServidor
{
    public const string Nombre = "Acceso de escritorio con servidor real";
}

[Collection(ColeccionAccesoEscritorioConServidor.Nombre)]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-40")]
public sealed class ConsentimientoEscritorioPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    [Trait("Criterio", "SCRUM-40/CA-2")]
    public async Task ConsentimientoEscritorio_ConSesionAutorizada_ConservaHistorialYRespaldoTrasRevocar()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "Clave!Socios#2026";
        const string finalidad = "Evaluación crediticia y ahorro";
        const string nombreArchivo = "consentimiento-titular.pdf";
        const string politica = "fb769658-1589-5c5f-bd83-02cc332c02f8";
        var contenido = Encoding.UTF8.GetBytes("%PDF-1.4\n% Consentimiento sintético\n%%EOF\n");
        var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaBase, usuarioId) = CrearBaseCifradaConUsuario(
            "consentimiento-escritorio.db", claveBase, "secretario.datos",
            new DerivadorClaves().Derivar(clave), "0102030882", "SECRETARIO",
            ["d3.registrar_consentimiento_de_datos"]);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        Guid personaId;
        Guid testigoId;
        using (var cn = fabrica.Abrir())
        {
            personaId = Guid.Parse(cn.ExecuteScalar<string>("SELECT persona_id FROM aud_usuario WHERE usuario_id = @id", new { id = usuarioId.ToString("D") })!);
            var usuarioTestigo = SembrarUsuarioEnConexion(cn, "testigo.datos", new DerivadorClaves().Derivar(clave), "0102030883", "N", "ACTIVO", null, null);
            testigoId = Guid.Parse(cn.ExecuteScalar<string>("SELECT persona_id FROM aud_usuario WHERE usuario_id = @id", new { id = usuarioTestigo.ToString("D") })!);
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "consentimiento-escritorio.pfx");
        const string clavePfx = "pfx-consentimiento";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));
        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
            $"--Datos:RutaBase={rutaBase}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
            $"--AlmacenArchivos:Directorio={Path.Combine(CarpetaTemporal, "archivos-consentimiento")}",
        ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var manejador = new ManejadorConsultaConsentimientoInterrumpida(certCa, certSrv);
            using var canal = new CanalServicio(manejador, new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            var login = new PantallaAdministracionViewModel(canal) { NombreUsuario = "secretario.datos", Contrasenia = clave };
            ResultadoInicioSesionCliente? sesion = null;
            login.SesionIniciada += s => sesion = s;
            await login.IniciarSesionCommand.ExecuteAsync(null);
            Assert.Null(login.MensajeError);
            Assert.NotNull(sesion);
            Assert.Contains("d3.registrar_consentimiento_de_datos", sesion.Permisos);
            canal.EstablecerSesion(sesion.TokenSesion);

            await SesionAvalonia.EjecutarAsync(async () =>
            {
                using var vm = new PantallaConsentimientoViewModel(canal);
                vm.CambiarUsuario(usuarioId);
                var vista = new PantallaConsentimiento { DataContext = vm };
                var ventana = new Window { Content = vista };
                try
                {
                    ventana.Show();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Single(vista.GetLogicalDescendants().OfType<PaginacionControl>());
                    var buscador = Assert.IsType<BuscadorSocioPredictivo>(vista.FindControl<BuscadorSocioPredictivo>("BuscadorTitular"));
                    await buscador.Modelo!.BuscarTextoAsync(personaId.ToString("D").ToUpperInvariant());
                    Dispatcher.UIThread.RunJobs();
                    vm.Finalidad = finalidad;
                    vm.PoliticaRetencionId = politica;
                    await vm.ConsultarCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Historial);
                    using var entrada = new MemoryStream(contenido);
                    await vm.CargarArchivoAsync(nombreArchivo, entrada, ct);
                    vm.Finalidad = new string('f', 2001);
                    await vm.OtorgarCommand.ExecuteAsync(null);
                    await vm.ConsultarCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Historial);
                    using (var antes = fabrica.Abrir())
                    {
                        Assert.Equal(0L, antes.ExecuteScalar<long>("SELECT COUNT(*) FROM per_consentimiento_datos WHERE persona_id = @id", new { id = personaId.ToString("D") }));
                        Assert.Equal(0L, antes.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital WHERE huella = @huella", new { huella }));
                    }
                    vm.Finalidad = finalidad;
                    await vm.OtorgarCommand.ExecuteAsync(null);
                    await vm.ConsultarCommand.ExecuteAsync(null);
                    var otorgado = Assert.Single(vm.Historial);
                    Assert.True(otorgado.Otorgado);
                    Assert.True(otorgado.Vigente);
                    Assert.Equal(finalidad, otorgado.Finalidad);
                    Assert.Equal(nombreArchivo, otorgado.NombreArchivo);
                    Assert.True(otorgado.TieneRespaldo);
                    vm.Seleccionado = otorgado;
                    var descargado = await vm.DescargarAsync(ct);
                    Assert.NotNull(descargado);
                    Assert.Equal(nombreArchivo, descargado.Nombre);
                    Assert.Equal(contenido, descargado.Contenido);
                    Assert.Equal(huella, descargado.Huella);
                    vm.Finalidad = finalidad;
                    manejador.InterrumpirSiguienteConsulta = true;
                    await vm.RevocarCommand.ExecuteAsync(null);
                    Assert.True(manejador.ConsultaInterrumpida);
                    Assert.Empty(vm.Historial);
                    Assert.Null(vm.Seleccionado);
                    Assert.Contains("Revocatoria registrada. El historial se conserva.", vm.Mensaje, StringComparison.Ordinal);
                    await vm.ConsultarCommand.ExecuteAsync(null);
                    Assert.Equal(2, vm.Historial.Count);
                    Assert.Single(vm.Historial, x => x.Otorgado && !x.Vigente && x.ConsentimientoId == otorgado.ConsentimientoId);
                    Assert.Single(vm.Historial, x => !x.Otorgado && x.Finalidad == finalidad);
                    vm.Seleccionado = vm.Historial.Single(x => x.ConsentimientoId == otorgado.ConsentimientoId);
                    var conservado = await vm.DescargarAsync(ct);
                    Assert.NotNull(conservado);
                    Assert.Equal(contenido, conservado.Contenido);
                    vm.PersonaId = testigoId.ToString("D");
                    Assert.Null(vm.Seleccionado);
                    await vm.ConsultarCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Historial);
                }
                finally
                {
                    ventana.Close();
                }
            });

            using var verificacion = fabrica.Abrir();
            Assert.Equal(2L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM per_consentimiento_datos WHERE persona_id = @id", new { id = personaId.ToString("D") }));
            Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM per_consentimiento_datos WHERE persona_id = @id", new { id = testigoId.ToString("D") }));
            Assert.Equal(1L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital WHERE huella = @huella", new { huella }));
            Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }
    private sealed class ManejadorConsultaConsentimientoInterrumpida : DelegatingHandler
    {
        public ManejadorConsultaConsentimientoInterrumpida(X509Certificate2 ca, X509Certificate2 servidor)
        {
            var huella = CanalServicio.CalcularHuellaSpki(servidor);
            InnerHandler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, certificado, _, errores) =>
                {
                    if (certificado is null || (errores & ~SslPolicyErrors.RemoteCertificateChainErrors) != SslPolicyErrors.None)
                    {
                        return false;
                    }

                    using var cadena = new X509Chain();
                    cadena.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                    cadena.ChainPolicy.CustomTrustStore.Add(ca);
                    cadena.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                    return cadena.Build(certificado)
                        && CanalServicio.ValidarPinningSpki(certificado, cadena, SslPolicyErrors.None, huella);
                },
            };
        }

        public bool InterrumpirSiguienteConsulta { get; set; }

        public bool ConsultaInterrumpida { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken cancellationToken)
        {
            if (!InterrumpirSiguienteConsulta || !solicitud.RequestUri!.AbsolutePath.EndsWith("/ConsultarConsentimientos", StringComparison.Ordinal))
            {
                return await base.SendAsync(solicitud, cancellationToken);
            }

            InterrumpirSiguienteConsulta = false;
            ConsultaInterrumpida = true;
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent([]),
            };
            respuesta.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
            respuesta.Headers.TryAddWithoutValidation("grpc-status", "14");
            return respuesta;
        }
    }
    private (string RutaBase, Guid UsuarioId) CrearBaseCifradaConUsuario(
        string nombreArchivo,
        string claveCifrado,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string nombreRol,
        IReadOnlyList<string>? permisosRol = null)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        File.Move(RutaBase, destino);
        using (var copia = new SqliteConnection(FabricaConexiones.CadenaConexion(destino, clave: null, cifrada: false)))
        {
            copia.Open();
            EjecutarSqlDirecto(copia, "PRAGMA journal_mode = DELETE;");
            EjecutarSqlDirecto(copia, "PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4;");
            var claveSql = claveCifrado.Replace("'", "''", StringComparison.Ordinal);
            EjecutarSqlDirecto(copia, $"PRAGMA rekey = '{claveSql}';");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        var rolId = cn.QuerySingle<string>("SELECT rol_id FROM aud_rol WHERE nombre = @nombre;", new { nombre = nombreRol });
        var usuarioId = SembrarUsuarioEnConexion(cn, nombreUsuario, hashClave, cedula, "N", "ACTIVO", rolId, permisosRol);
        return (destino, usuarioId);
    }

    private static Guid SembrarUsuarioEnConexion(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string tipoPersona,
        string estado,
        string? rolId,
        IReadOnlyList<string>? permisosRol)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var tipoId = tipoPersona == "J" ? "R" : "C";

        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, @tipoPersona, @tipoId, @cedula, 'Usuario', @apellidos, @razonSocial,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, @estado, '2026-01-01'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                tipoPersona,
                tipoId,
                cedula,
                apellidos = tipoPersona == "N" ? "Prueba" : null,
                razonSocial = tipoPersona == "J" ? "Entidad Prueba" : null,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                estado,
            },
            tx);

        if (rolId is not null)
        {
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
                """,
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId,
                    asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);

            if (permisosRol is not null)
            {
                foreach (var permiso in permisosRol)
                {
                    cn.Execute(
                        """
                        INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                        VALUES (@rolId, @permiso, 0);
                        """,
                        new { rolId, permiso },
                        tx);
                }
            }
        }

        tx.Commit();
        return usuarioId;
    }

    private static void EjecutarSqlDirecto(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string ProtegerParaPrueba(string contrasenia) =>
        OperatingSystem.IsWindows()
            ? ServidorGrpc.ProtegerContraseniaCertificado(contrasenia)
            : throw new PlatformNotSupportedException("DPAPI solo se prueba en Windows.");

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Prueba", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());

        using var soloPublico = req.Create(
            certCa,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(30),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

}
