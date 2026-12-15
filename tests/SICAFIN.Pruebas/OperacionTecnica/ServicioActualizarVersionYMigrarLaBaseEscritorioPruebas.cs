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
using SICAFIN.Pruebas.Infraestructura;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.OperacionTecnica;

public sealed partial class ServicioActualizarVersionYMigrarLaBasePruebas
{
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
        const string claveBase = "clave-migracion-host-prueba";
        var hashClave = new DerivadorClaves().Derivar("AdminMigra#2026");
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var flujoEsq = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("SICAFIN.Esquema.schema.sql"))
        using (var flujoSem = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("SICAFIN.Esquema.semilla.sql"))
        using (var lectorEsq = new StreamReader(flujoEsq!))
        using (var lectorSem = new StreamReader(flujoSem!))
        {
            var esqV4 = RespaldoRestauracionPruebas.ConstruirEsquemaV4DesdeActual(lectorEsq.ReadToEnd());
            var semV16 = RespaldoRestauracionPruebas.ConstruirSemillaV16DesdeActual(lectorSem.ReadToEnd());
            FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(
                rutaBaseCifrada,
                claveBase,
                esqV4,
                semV16,
                versionEsquema: FabricaConexiones.VersionEsquemaActual);
        }

        using (var cn = new SqliteConnection(FabricaConexiones.CadenaConexion(rutaBaseCifrada, claveBase)))
        {
            cn.Open();
            FuncionesSql.Registrar(cn, () => SesionDePrueba);
            cn.Execute("PRAGMA foreign_keys = ON;");
            SembrarUsuarioSinSesion(cn, Guid.CreateVersion7(), "1720000011", "admin.host.mig", hashClave, RolAdminId, asignarPermisoMigracion: true);
            SembrarUsuarioSinSesion(cn, Guid.CreateVersion7(), "1720000012", "cajero.host.mig", hashClave, RolCajeroId, asignarPermisoMigracion: false);
            cn.Execute(File.ReadAllText(SICAFIN.Pruebas.Comun.RutasRepositorio.Ruta(
                "tests", "SICAFIN.Pruebas", "Infraestructura", "ContratosAhorroV4.sql")));
            cn.Execute("PRAGMA wal_checkpoint(TRUNCATE);");
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CertificadosHostPrueba.CrearAutoridad(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CertificadosHostPrueba.CrearServidorLocal(rsaSrv, certCa);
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
        ]);
        await app.StartAsync(ct);

        try
        {
            // Generar respaldo cifrado vigente dentro del host antes de migrar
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
            var tipoOperacionTecnica = contratos.GetType("SICAFIN.Contratos.OperacionTecnica.ServicioOperacionTecnica+ServicioOperacionTecnicaClient", throwOnError: true)!;
            var metodoCliente = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!;
            dynamic auth = metodoCliente.MakeGenericMethod(tipoAuth).Invoke(canal, null)!;
            dynamic d16 = metodoCliente.MakeGenericMethod(tipoOperacionTecnica).Invoke(canal, null)!;

            // Login como administrador (única sesión activa)
            dynamic reqLogin = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "ControlAcceso.IniciarSesionSolicitud",
                ("comando_id", ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("nombre_usuario", "admin.host.mig"),
                ("contrasenia", "AdminMigra#2026"),
                ("dispositivo", "Consola-Admin"));
            dynamic loginAdmin = await auth.IniciarSesionAsync(reqLogin, (Metadata?)null, DateTime.UtcNow.AddSeconds(60), ct).ResponseAsync;
            Assert.True((bool)loginAdmin.Exito, (string?)loginAdmin.Error?.Mensaje);

            var headersAdmin = new Metadata { { "sicafin-sesion", (string)loginAdmin.TokenSesion } };
            var comandoId = ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")));

            const int destino = FabricaConexiones.VersionEsquemaActual;
            var fabricaHost = app.Services.GetRequiredService<FabricaConexiones>();
            using (var cnTech = fabricaHost.AbrirAdministracionTecnica())
            {
                cnTech.Execute("PRAGMA user_version = 4;");
            }

            // El host debe poder volver a operar después de aplicar todas las migraciones.
            dynamic reqMigrar = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "OperacionTecnica.ActualizarVersionYMigrarBaseSolicitud",
                ("comando_id", comandoId),
                ("version_objetivo", destino));
            dynamic resp = await d16.ActualizarVersionYMigrarBaseAsync(reqMigrar, headersAdmin, DateTime.UtcNow.AddSeconds(180), ct).ResponseAsync;

            Assert.True((bool)resp.Exito, (string?)resp.Error?.Mensaje);
            Assert.Equal(4, (int)resp.VersionAnterior);
            Assert.Equal(destino, (int)resp.VersionAplicada);
            Assert.True((bool)resp.MigracionEjecutada);
            Assert.True((bool)resp.CadenaBitacoraIntegra);

            // reintento idempotente con el mismo ComandoId devuelve el resultado original
            dynamic reintento = await d16.ActualizarVersionYMigrarBaseAsync(reqMigrar, headersAdmin, DateTime.UtcNow.AddSeconds(60), ct).ResponseAsync;

            Assert.True((bool)reintento.Exito, (string?)reintento.Error?.Mensaje);
            Assert.Equal(4, (int)reintento.VersionAnterior);
            Assert.Equal(destino, (int)reintento.VersionAplicada);
            Assert.True((bool)reintento.CadenaBitacoraIntegra);

            // Verificar físicamente en la base migrada: versión actual y diario conciliado
            var actualizadorHost = app.Services.GetRequiredService<IActualizadorBase>();
            Assert.Equal(destino, await actualizadorHost.ObtenerVersionActual(ct));
            using var verificacion = fabricaHost.AbrirAdministracionTecnica();
            Assert.Equal(1L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_contrato_ahorro;"));
            Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aho_conciliacion_saldos;"));
        }
        finally
        {
            await app.StopAsync(ct);
        }
    }
}
