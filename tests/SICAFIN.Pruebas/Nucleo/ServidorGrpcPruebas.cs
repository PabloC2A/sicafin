using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Dapper;
using Grpc.AspNetCore.Server;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class ServidorGrpcPruebas : BaseDePrueba
{
    private static readonly Marshaller<string> MarshallerTexto = Marshallers.Create(
        s => Encoding.UTF8.GetBytes(s),
        bytes => Encoding.UTF8.GetString(bytes));

    private static readonly Method<string, string> MetodoConsultarEstado = new(
        MethodType.Unary,
        "sicafin.prueba.v1.ServicioEstadoPrueba",
        "ConsultarComando",
        MarshallerTexto,
        MarshallerTexto);

    public sealed class MarcadorModuloPrueba;

    [BindServiceMethod(typeof(ServicioEstadoPruebaBase), nameof(BindService))]
    public abstract class ServicioEstadoPruebaBase
    {
        public static void BindService(ServiceBinderBase binder, ServicioEstadoPruebaBase? servicio) =>
            binder.AddMethod(
                MetodoConsultarEstado,
                servicio is null ? null : new UnaryServerMethod<string, string>(servicio.ConsultarComando));

        public virtual Task<string> ConsultarComando(string comandoTexto, ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.Unimplemented, string.Empty));
    }

    public sealed class ServicioEstadoPruebaGrpc(IUnidadDeTrabajo unidadDeTrabajo) : ServicioEstadoPruebaBase
    {
        public override async Task<string> ConsultarComando(string comandoTexto, ServerCallContext context)
        {
            var comandoId = Guid.ParseExact(comandoTexto, "D");
            var procesado = await unidadDeTrabajo.YaProcesado(comandoId, context.CancellationToken).ConfigureAwait(false);
            return procesado is null ? "NO_ENCONTRADO" : procesado.Operacion;
        }
    }

    public sealed class ClienteEstadoPrueba : ClientBase<ClienteEstadoPrueba>
    {
        public ClienteEstadoPrueba(CallInvoker invocador) : base(invocador)
        {
        }

        private ClienteEstadoPrueba(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClienteEstadoPrueba NewInstance(ClientBaseConfiguration configuration) => new(configuration);

        public string ConsultarComando(string comandoId, CancellationToken ct = default) =>
            CallInvoker.BlockingUnaryCall(MetodoConsultarEstado, null, new CallOptions(cancellationToken: ct), comandoId);
    }

    public sealed class ModuloPruebaDescubrimiento : IModuloServicio
    {
        public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
        {
            servicios.AddSingleton<MarcadorModuloPrueba>();
            servicios.AddScoped<ServicioEstadoPruebaGrpc>();
        }

        public void MapearEndpoints(IEndpointRouteBuilder endpoints)
        {
            endpoints.MapGrpcService<ServicioEstadoPruebaGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-7")]
    public void TieneSanDnsEIpLan_ValidaExtensionSanEnCertificado()
    {
        using var rsa = RSA.Create(2048);
        var conSan = CrearCertificado("CN=sicafin-srv", rsa, incluirIp: true);
        var sinIp = CrearCertificado("CN=sicafin-srv", rsa, incluirIp: false);

        Assert.True(ServidorGrpc.TieneSanDnsEIpLan(conSan));
        Assert.False(ServidorGrpc.TieneSanDnsEIpLan(sinIp));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-11")]
    public async Task HostRealConTlsYBaseCifrada_DescubreModulosExigeSesionYRespondePorGrpc()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-host.db", claveCruda, out var tokenValido, out var comandoId);

        using var rsa = RSA.Create(2048);
        using var cert = CrearCertificado("CN=localhost", rsa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "servidor.pfx");
        const string clavePfx = "clave-temporal-prueba";
        File.WriteAllBytes(rutaPfx, cert.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={clavePfx}",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly);

        await aplicacion.StartAsync(ct);
        try
        {
            // Descubrimiento automático del módulo de prueba en ensamblado adicional (CA-11)
            Assert.NotNull(aplicacion.Services.GetRequiredService<MarcadorModuloPrueba>());

            // Configuración de límites >= 32 MB en servidor (CA-7)
            var opcionesGrpc = aplicacion.Services.GetRequiredService<IOptions<GrpcServiceOptions>>();
            Assert.True(opcionesGrpc.Value.MaxReceiveMessageSize >= 32 * 1024 * 1024);
            Assert.True(opcionesGrpc.Value.MaxSendMessageSize >= 32 * 1024 * 1024);

            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(cert),
            });

            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            // 1. Sin sesión -> E-SEG-SESION
            var sinSesion = Assert.Throws<RpcException>(() => cliente.ConsultarComando(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.Unauthenticated, sinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", sinSesion.Trailers.GetValue("codigo-error"));

            // 2. Con sesión técnica de sistema por red -> E-SEG-SESION
            canal.EstablecerSesion(SesionActual.SesionTecnicaSistemaId.ToString("D"));
            var conSistema = Assert.Throws<RpcException>(() => cliente.ConsultarComando(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.Unauthenticated, conSistema.StatusCode);
            Assert.Equal("E-SEG-SESION", conSistema.Trailers.GetValue("codigo-error"));

            // 3. Con token opaco válido -> consulta exitosa sobre la base cifrada
            canal.EstablecerSesion(tokenValido);
            var operacion = cliente.ConsultarComando(comandoId.ToString("D"), ct);
            Assert.Equal("OperacionPruebaGrpc", operacion);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    private static X509Certificate2 CrearCertificado(string sujeto, RSA rsa, bool incluirIp)
    {
        var req = new CertificateRequest(sujeto, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        if (incluirIp)
        {
            san.AddIpAddress(IPAddress.Loopback);
        }

        req.CertificateExtensions.Add(san.Build());
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(7));
    }

    private string CrearBaseCifradaConSesion(string nombre, string clave, out string tokenOpaco, out Guid comandoId)
    {
        var destino = Path.Combine(CarpetaTemporal, nombre);
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(destino, clave))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        using (var conexionCreacion = new SqliteConnection(cadena))
        {
            conexionCreacion.Open();
            FuncionesSql.Registrar(conexionCreacion, () => SesionActual.SesionTecnicaSistemaId);
            Ejecutar(conexionCreacion, "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
            Ejecutar(conexionCreacion, $"PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual.ToString(CultureInfo.InvariantCulture)};");

            using (var txSchema = conexionCreacion.BeginTransaction(deferred: false))
            using (var cmdSchema = conexionCreacion.CreateCommand())
            {
                cmdSchema.Transaction = txSchema;
                cmdSchema.CommandText = File.ReadAllText(RutasRepositorio.Ruta("03_datos", "modelo-fisico-sqlite", "schema_completo.sql"));
                cmdSchema.ExecuteNonQuery();
                txSchema.Commit();
            }

            Ejecutar(conexionCreacion, File.ReadAllText(RutasRepositorio.Ruta("03_datos", "modelo-fisico-sqlite", "05_semilla.sql")));

            Ejecutar(conexionCreacion, "PRAGMA auto_vacuum = INCREMENTAL;");
            Ejecutar(conexionCreacion, "VACUUM;");
            Ejecutar(conexionCreacion, "PRAGMA journal_mode = WAL;");
        }

        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        comandoId = Guid.CreateVersion7();
        tokenOpaco = SesionActual.GenerarTokenOpaco();
        var huella = SesionActual.CalcularHuellaToken(tokenOpaco);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var conexion = fabrica.Abrir();
        using var tx = conexion.BeginTransaction(deferred: false);
        conexion.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '0102030405', 'Luis', 'Gomez',
                '1991-03-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 90000, 0, '2026-11-25T10:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'luis.gomez', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Caja-1', 'EXITO', @huella
            );
            INSERT INTO aud_comando_procesado (
                comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, procesado_en
            ) VALUES (
                @comandoId, 'OperacionPruebaGrpc', 'reg_parametro_normativo', @personaId, '{"ok":true}', @sesionId, '2026-11-25T10:01:00.000Z'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
                comandoId = comandoId.ToString("D"),
            },
            tx);
        tx.Commit();
        return destino;
    }

    private static void Ejecutar(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
