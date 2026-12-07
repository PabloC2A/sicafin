// Prepara un entorno desechable de desarrollo: CA y certificado TLS, copia cifrada de
// caja-inicial.db y un usuario de prueba. Lo compila y ejecuta driver.ps1 fuera del repositorio.
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Servicio.Host;

var carpeta = args[0];
var baseEntregada = args[1];
var puerto = args[2];

static string Secreto() => "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

var claveBase = Secreto();
var claveCertificado = Secreto();
var contrasenia = Secreto();
const string Usuario = "demo.admin";
var ahora = DateTimeOffset.UtcNow;

// CA interna y certificado del servidor con SAN DNS + IP (ADR-032).
using var rsaCa = RSA.Create(2048);
var solicitudCa = new CertificateRequest("CN=SICAFIN CA Local", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
solicitudCa.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
solicitudCa.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
using var ca = solicitudCa.CreateSelfSigned(ahora.AddDays(-1), ahora.AddDays(120));

using var rsaServidor = RSA.Create(2048);
var solicitud = new CertificateRequest("CN=localhost", rsaServidor, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
solicitud.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
solicitud.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
solicitud.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
var san = new SubjectAlternativeNameBuilder();
san.AddDnsName("localhost");
san.AddIpAddress(IPAddress.Loopback);
solicitud.CertificateExtensions.Add(san.Build());
using var publico = solicitud.Create(ca, ahora.AddMinutes(-5), ahora.AddDays(90), RandomNumberGenerator.GetBytes(8));
using var servidor = publico.CopyWithPrivateKey(rsaServidor);

var rutaServidor = Path.Combine(carpeta, "servidor.p12");
File.WriteAllBytes(rutaServidor, servidor.Export(X509ContentType.Pkcs12, claveCertificado));
File.WriteAllBytes(Path.Combine(carpeta, "ca.cer"), ca.Export(X509ContentType.Cert));
var huella = Convert.ToHexStringLower(SHA256.HashData(ca.PublicKey.ExportSubjectPublicKeyInfo()));

// Copia cifrada de la base entregada; la original no se toca.
var rutaBase = Path.Combine(carpeta, "caja.db");
File.Copy(baseEntregada, rutaBase, overwrite: true);
using (var cifrado = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = rutaBase, Pooling = false }.ToString()))
{
    cifrado.Open();
    foreach (var pragma in new[]
    {
        "PRAGMA journal_mode = DELETE;", "PRAGMA cipher = 'sqlcipher';", "PRAGMA legacy = 4;",
        $"PRAGMA rekey = '{claveBase}';",
    })
    {
        using var comando = cifrado.CreateCommand();
        comando.CommandText = pragma;
        comando.ExecuteNonQuery();
    }
}

// Usuario de prueba con ADMINISTRADOR_SISTEMA y los permisos de las pantallas.
var sesionTecnica = Guid.Parse("01920000-0000-7000-8000-000000000001");
const string UsuarioSistema = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
const string RolAdministrador = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
string[] permisos =
[
    "d13.iniciar_sesion", "d13.administrar_usuarios_y_roles", "d13.mantener_catalogos_externos",
    "d3.registrar_persona", "d3.registrar_consentimiento_de_datos",
    "d8.mantener_plan_de_cuentas_y_matriz_contable", "d12.definir_producto_de_ahorro",
];

var fabrica = new FabricaConexiones(
    new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
    () => sesionTecnica);
var arranque = fabrica.VerificarArranque();
if (arranque.Estado != EstadoArranque.Operativo)
{
    Console.Error.WriteLine("La base no quedó operativa: " + string.Join(" | ", arranque.Fallas));
    return 1;
}

using (var conexion = fabrica.Abrir())
using (var transaccion = conexion.BeginTransaction(deferred: false))
{
    void Ejecutar(string sql, params (string Nombre, object Valor)[] parametros)
    {
        using var comando = conexion.CreateCommand();
        comando.Transaction = transaccion;
        comando.CommandText = sql;
        foreach (var (nombre, valor) in parametros)
        {
            comando.Parameters.AddWithValue(nombre, valor);
        }

        comando.ExecuteNonQuery();
    }

    var personaId = Guid.CreateVersion7().ToString("D");
    var usuarioId = Guid.CreateVersion7().ToString("D");
    Ejecutar(
        """
        INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
            fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
            actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
        VALUES ($persona, 'N', 'C', '1710034065', 'Usuario', 'Demo', '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU',
            'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, $ahora);
        """,
        ("$persona", personaId), ("$ahora", ahora.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")));
    Ejecutar(
        """
        INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
        VALUES ($usuario, $persona, $nombre, $hash, 0, 'ACTIVO', $fecha);
        """,
        ("$usuario", usuarioId), ("$persona", personaId), ("$nombre", Usuario),
        ("$hash", new DerivadorClaves().Derivar(contrasenia)), ("$fecha", ahora.ToString("yyyy-MM-dd")));
    Ejecutar(
        "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por) VALUES ($usuario, $rol, $fecha, NULL, $por);",
        ("$usuario", usuarioId), ("$rol", RolAdministrador), ("$fecha", "2026-01-01"), ("$por", UsuarioSistema));
    foreach (var permiso in permisos)
    {
        Ejecutar(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ($rol, $permiso, 0);",
            ("$rol", RolAdministrador), ("$permiso", permiso));
    }

    transaccion.Commit();
}

File.WriteAllText(Path.Combine(carpeta, "entorno.json"), JsonSerializer.Serialize(new Dictionary<string, string>
{
    ["ASPNETCORE_ENVIRONMENT"] = "Development",
    ["DOTNET_ENVIRONMENT"] = "Development",
    ["Kestrel__Endpoints__Lan__Url"] = $"https://127.0.0.1:{puerto}",
    ["Datos__RutaBase"] = rutaBase,
    ["Datos__ClaveBase"] = claveBase,
    ["Datos__Proteccion"] = "Ninguna",
    ["Servidor__Certificado__Ruta"] = rutaServidor,
    ["Servidor__Certificado__Contrasenia"] = ServidorGrpc.ProtegerContraseniaCertificado(claveCertificado),
    ["AlmacenArchivos__Directorio"] = Path.Combine(carpeta, "archivos"),
}));
File.WriteAllText(Path.Combine(carpeta, "escritorio.json"), JsonSerializer.Serialize(new
{
    DireccionServidor = $"https://localhost:{puerto}",
    RutaCertificadoCaInterna = Path.Combine(carpeta, "ca.cer"),
    HuellaSpkiCaSha256 = huella,
}));
File.WriteAllText(Path.Combine(carpeta, "credencial.json"), JsonSerializer.Serialize(new { usuario = Usuario, contrasenia }));
return 0;
