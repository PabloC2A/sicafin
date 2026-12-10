using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ClosedXML.Excel;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Comun;

[CollectionDefinition("Aislamiento de latencia de reportes", DisableParallelization = true)]
public sealed class ColeccionAislamientoLatenciaReportes { }

[Collection("Aislamiento de latencia de reportes")]
[Trait("Historia", "SCRUM-147")]
public sealed class PresentarReportePruebas : BaseDePrueba
{
    private static readonly DateOnly FechaCortePrueba = new(2026, 11, 26);

    public PresentarReportePruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task ConsultasContablesYGrpc_ProducenMismasFilasYTotalesQuePdfYExcel()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ejercicioId = SembrarAsientoYPresupuesto(conexion);

        var consultasSql = CrearConsultasSql();
        var relojPrueba = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        var repo = new ConsultasContables(consultasSql, reloj: relojPrueba);
        using var exportador = new ExportadorReporte(nombreCaja: "Caja Comunal Andina", reloj: relojPrueba);
        var presentar = CrearPresentarAutorizadoParaPrueba(repo, exportador, relojPrueba);
        var grpc = new ReportesGrpc(presentar, relojPrueba);

        var balance = await repo.BalanceGeneral(FechaCortePrueba, nivel: 6, ct);
        Assert.True(balance.EsExito);
        Assert.True(balance.Valor.EsPreliminar);
        Assert.Contains(balance.Valor.Filas, f => Equals(f["codigo"], "110105") && Equals(f["saldo"], Dinero.DeCentavos(25_000L)));
        Assert.Contains(balance.Valor.Filas, f => Equals(f["codigo"], "210135") && Equals(f["saldo"], Dinero.DeCentavos(15_000L)));
        Assert.Contains(balance.Valor.Filas, f => Equals(f["codigo"], "RESULTADO") && Equals(f["saldo"], Dinero.DeCentavos(10_000L)));

        var resultados = await repo.EstadoResultados(FechaCortePrueba, nivel: 6, ct);
        Assert.True(resultados.EsExito);
        Assert.Contains(resultados.Valor.Filas, f => Equals(f["codigo"], "510410") && Equals(f["saldo"], Dinero.DeCentavos(10_000L)));

        var comprobacion = await repo.BalanceComprobacion(FechaCortePrueba, nivel: null, ct);
        Assert.True(comprobacion.EsExito);
        Assert.NotEmpty(comprobacion.Valor.Filas);

        var mayor = await repo.MayorGeneral(SemillaContablePrueba.CuentaEfectivo110105, new DateOnly(2026, 11, 1), FechaCortePrueba, ct);
        Assert.True(mayor.EsExito);
        Assert.Contains(mayor.Valor.Filas, f => Equals(f["codigo"], "110105") && Equals(f["debe"], Dinero.DeCentavos(25_000L)));

        var diario = await repo.DiarioGeneral(new DateOnly(2026, 11, 1), FechaCortePrueba, ct);
        Assert.True(diario.EsExito);
        Assert.Equal(3, diario.Valor.Filas.Count);

        var saldos = await repo.SaldosAlCorte(FechaCortePrueba, ["1", "2"], ct);
        Assert.True(saldos.EsExito);
        Assert.NotEmpty(saldos.Valor.Filas);

        var flujo = await repo.FlujoEfectivo(FechaCortePrueba, ct);
        Assert.True(flujo.EsExito);

        var presupuesto = await repo.PresupuestoContraReal(ejercicioId, ct);
        Assert.True(presupuesto.EsExito);
        var filaPresupuesto = Assert.Single(presupuesto.Valor.Filas);
        Assert.Equal(Dinero.DeCentavos(50_000L), filaPresupuesto["presupuestado"]);
        Assert.Equal(Dinero.DeCentavos(10_000L), filaPresupuesto["ejecutado"]);
        Assert.Equal(Dinero.DeCentavos(40_000L), filaPresupuesto["diferencia"]);

        var plan = await repo.PlanDeCuentas(ct);
        Assert.True(plan.EsExito);
        Assert.NotEmpty(plan.Valor.Filas);

        // Vista previa gRPC para Balance de Comprobación
        var contratoSolicitud = CrearSolicitudProto(tipo: 3, fechaCorte: "2026-11-26");
        var respPreview = await InvocarConsultarGrpc(grpc, contratoSolicitud, new ContextoGrpcPrueba(ct));
        Assert.Null(ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(respPreview, "error"));
        Assert.Equal("Balance de Comprobación", ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respPreview, "titulo"));
        Assert.True(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(respPreview, "es_preliminar"));

        var filasProto = ((System.Collections.IList)respPreview.Descriptor.FindFieldByName("filas").Accessor.GetValue(respPreview))
            .Cast<IMessage>()
            .ToArray();
        Assert.Equal(comprobacion.Valor.Filas.Count, filasProto.Length);

        var primeraFilaProto = LeerCeldasComoDiccionario(filasProto[0]);
        Assert.Equal(
            PresentarReporte.FormatearCeldaTexto(comprobacion.Valor.Filas[0]["codigo"]),
            primeraFilaProto["codigo"]);
        Assert.Equal(
            PresentarReporte.FormatearCeldaTexto(comprobacion.Valor.Filas[0]["suma_debe"]),
            primeraFilaProto["suma_debe"]);

        // Exportación PDF y Excel por gRPC streaming
        var (metaPdf, bytesPdf) = await InvocarExportarGrpc(grpc, tipo: 3, formato: 1, fechaCorte: "2026-11-26", ct);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(bytesPdf, 0, 5), StringComparison.Ordinal);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytesPdf)), metaPdf.HuellaSha256);

        var (metaExcel, bytesExcel) = await InvocarExportarGrpc(grpc, tipo: 3, formato: 2, fechaCorte: "2026-11-26", ct);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytesExcel)), metaExcel.HuellaSha256);

        using var msExcel = new MemoryStream(bytesExcel);
        using var libro = new XLWorkbook(msExcel);
        var hoja = libro.Worksheets.First();
        var sumaDebeExcel = hoja.RowsUsed()
            .Skip(5)
            .Select(r => r.Cell(4))
            .Where(c => c.DataType == XLDataType.Number)
            .Sum(c => c.GetValue<decimal>());
        var sumaDebeEsperada = comprobacion.Valor.Filas.Sum(f => ((Dinero)f["suma_debe"]!).ADolares());
        Assert.Equal(sumaDebeEsperada, sumaDebeExcel);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task PresentarReporte_FailClosedSinAutorizacionYRechazaFechaCorteFutura()
    {
        var ct = TestContext.Current.CancellationToken;
        var relojFijo = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        using var exportador = new ExportadorReporte(reloj: relojFijo);
        var stubConsultas = new ConsultasTablaFijaStub(CrearTablaSimple());

        // 1. Fail-closed: *ParaServicio sin dependencias de autorización jamás responde éxito
        var sinAuth = new PresentarReporte(stubConsultas, exportador, reloj: relojFijo);
        var respSinAuth = await sinAuth.ConsultarParaServicio(
            new SolicitudReporteContable(TipoReporteContable.BalanceGeneral, new DateOnly(2026, 11, 26)),
            ct);
        Assert.True(respSinAuth.EsFallo);
        Assert.Equal("E-SEG-CONFIGURACION", respSinAuth.Error?.Codigo);

        using var ms = new MemoryStream();
        var expSinAuth = await sinAuth.ExportarEnFlujoParaServicio(
            new SolicitudReporteContable(TipoReporteContable.BalanceGeneral, new DateOnly(2026, 11, 26)),
            FormatoSalida.Pdf,
            ms,
            ct);
        Assert.True(expSinAuth.EsFallo);
        Assert.Equal("E-SEG-CONFIGURACION", expSinAuth.Error?.Codigo);

        // 2. Fecha de corte futura rechazada con E-REP-FECHA-FUTURA usando TimeProvider
        var autorizado = CrearPresentarAutorizadoParaPrueba(stubConsultas, exportador, relojFijo);
        var fechaFutura = await autorizado.ConsultarParaServicio(
            new SolicitudReporteContable(TipoReporteContable.BalanceGeneral, new DateOnly(2026, 11, 27)),
            ct);
        Assert.True(fechaFutura.EsFallo);
        Assert.Equal("E-REP-FECHA-FUTURA", fechaFutura.Error?.Codigo);
    }

    private PresentarReporte CrearPresentarAutorizadoParaPrueba(
        IConsultasContables consultas,
        IExportadorReporte exportador,
        TimeProvider reloj)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj);
        return new PresentarReporte(
            consultas,
            exportador,
            uow,
            new SesionAutorizadaPruebaStub(),
            new SesionPermisosReportesPruebaStub(),
            reloj);
    }

    private sealed class SesionAutorizadaPruebaStub : ISesion
    {
        public bool Autenticada => true;
        public Guid? UsuarioId => Guid.Parse("01920000-0000-7000-8000-000000000147");
        public string? NombreUsuario => "contador.reportes";
        public Guid? SesionId => Guid.Parse("01920000-0000-7000-8000-000000000148");
        public IReadOnlyList<string> Roles { get; } = ["CONTADOR"];
        public bool EsSistema => false;

        public IDisposable AmbitoSistema()
        {
            throw new NotImplementedException();
        }
    }

    private sealed class SesionPermisosReportesPruebaStub : ISesionUsuarioRepositorio
    {
        public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, SesionUsuario sesion, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<int> ContarIntentosFallidosRecientes(ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, CancellationToken ct = default) =>
            ObtenerRolesYPermisos(usuarioId, ct);

        public Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult(new RolesYPermisosUsuario(
                ["CONTADOR"],
                [
                    "d10.consultar_reportes_contables_basicos",
                    "d10.consultar_otros_reportes_contables",
                    "d10.emitir_estados_financieros",
                    "d8.mantener_plan_de_cuentas_y_matriz_contable",
                ]));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task ExportarReporteGrpc_Supera4MbEnFragmentosDe64KbYReconstruyeSha256()
    {
        var ct = TestContext.Current.CancellationToken;
        var tablaGrande = CrearTablaMasiva(cantidadFilas: 40_000, columnasExtra: 4);

        using var exportador = new ExportadorReporte(nombreCaja: "Caja Comunal Sierra");
        var archivoDirecto = await exportador.GenerarArchivo(tablaGrande, FormatoSalida.Excel, ct);
        Assert.True(archivoDirecto.EsExito);
        Assert.True(archivoDirecto.Valor.Contenido.Length > 4 * 1024 * 1024,
            $"Se esperaba archivo > 4 MB para validar streaming; tamaño real: {archivoDirecto.Valor.Contenido.Length} bytes.");

        var stubConsultas = new ConsultasTablaFijaStub(tablaGrande);
        var relojPrueba = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        var grpc = new ReportesGrpc(CrearPresentarAutorizadoParaPrueba(stubConsultas, exportador, relojPrueba), relojPrueba);

        var (meta, reconstruido, fragmentos) = await InvocarExportarGrpcDetallado(
            grpc,
            tipo: 1,
            formato: 2,
            fechaCorte: "2026-11-26",
            ct);

        Assert.True(fragmentos.Count > 64, $"Se esperaban más de 64 fragmentos de 64 KB; recibidos: {fragmentos.Count}.");
        for (var i = 0; i < fragmentos.Count - 1; i++)
        {
            var datos = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<ByteString>(fragmentos[i], "datos");
            Assert.Equal(ReportesGrpc.TamanoFragmentoBytes, datos.Length);
            Assert.False(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(fragmentos[i], "es_ultimo"));
            Assert.Equal(i, ServicioDefinirProductoDeAhorroPruebas.LeerCampo<int>(fragmentos[i], "indice"));
        }

        Assert.True(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(fragmentos[^1], "es_ultimo"));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(reconstruido)), meta.HuellaSha256);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task HostRealKestrel_ReportesGrpc_ConsultaExportaMasDe4MbYRechazaSinPermiso()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaBaseCifrada = Path.Combine(CarpetaTemporal, "reportes-host.db");
        const string claveBase = "clave-host-reportes-scrum-147";
        await using (var cnOrigen = AbrirConexion())
        {
            _ = SembrarAsientoYPresupuesto(cnOrigen);
            var usuarioAutorizado = Guid.CreateVersion7();
            var usuarioSinPermiso = Guid.CreateVersion7();
            var rolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
            var rolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");

            var hashClavePrueba = new DerivadorClaves().Derivar("ClavePrueba#2026");
            SembrarUsuarioHost(cnOrigen, usuarioAutorizado, "1719000001", "contador.rep", hashClavePrueba, rolContador);
            SembrarUsuarioHost(cnOrigen, usuarioSinPermiso, "1719000002", "cajero.sinrep", hashClavePrueba, rolCajero);
            cnOrigen.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso(rol_id, permiso, monto_limite) VALUES(@rol, 'd10.consultar_reportes_contables_basicos', 0);",
                new { rol = rolContador.ToString("D") });
            cnOrigen.Execute("PRAGMA wal_checkpoint(TRUNCATE);");
        }

        File.Copy(RutaBase, rutaBaseCifrada, overwrite: true);
        using (var cnCifrado = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = rutaBaseCifrada,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
        }.ToString()))
        {
            cnCifrado.Open();
            using var cmd = cnCifrado.CreateCommand();
            cmd.CommandText = $"PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = '{claveBase}';";
            cmd.ExecuteNonQuery();
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaHost(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoHost("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "reportes-host.pfx");
        const string clavePfx = "pfx-reportes-host";
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);

        // 1. Composición 100 % de producción (Program.CrearAplicacion): consulta real + rechazo sin permiso
        await using (var appProd = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
            $"--Datos:RutaBase={rutaBaseCifrada}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
        ]))
        {
            await appProd.StartAsync(ct);
            try
            {
                var direccion = appProd.Services.GetRequiredService<IServer>()
                    .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
                using var canal = new CanalServicio(new OpcionesCanalServicio
                {
                    DireccionServidor = direccion,
                    CertificadoCaInterna = certCa,
                    HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
                });
                var contratos = Assembly.Load("SICAFIN.Contratos");
                var tipoReportesClient = contratos.GetType("SICAFIN.Contratos.Comun.ServicioReportes+ServicioReportesClient", throwOnError: true)!;
                var tipoAuthClient = contratos.GetType("SICAFIN.Contratos.ControlAcceso.ServicioSeguridadYAdministracion+ServicioSeguridadYAdministracionClient", throwOnError: true)!;
                var metodoCliente = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!;
                dynamic cliente = metodoCliente.MakeGenericMethod(tipoReportesClient).Invoke(canal, null)!;
                dynamic authCliente = metodoCliente.MakeGenericMethod(tipoAuthClient).Invoke(canal, null)!;

                dynamic solicitud = CrearSolicitudProto(tipo: 3, fechaCorte: "2026-11-26");

                // Sin sesión -> E-SEG-SESION
                var exSinSesion = await Assert.ThrowsAsync<RpcException>(async () =>
                {
                    dynamic call = cliente.ConsultarReporteContableAsync(solicitud, (Metadata?)null, DateTime.UtcNow.AddSeconds(15), ct);
                    await call.ResponseAsync;
                });
                Assert.Equal(StatusCode.Unauthenticated, exSinSesion.StatusCode);

                // Usuario autenticado sin permiso -> E-SEG-PERMISO en consulta y exportación
                var loginSinPermiso = await IniciarSesionHostAsync(authCliente, "cajero.sinrep", "ClavePrueba#2026", ct);
                var cabecerasSinPermiso = new Metadata { { "sicafin-sesion", loginSinPermiso } };
                dynamic respSinPermiso = await cliente.ConsultarReporteContableAsync(solicitud, cabecerasSinPermiso, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
                Assert.NotNull(respSinPermiso.Error);
                Assert.Equal("E-SEG-PERMISO", (string)respSinPermiso.Error.Codigo);

                dynamic reqExportPdf = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                    "Comun.ExportarReporteSolicitud",
                    ("consulta", (object)solicitud),
                    ("formato", 1));
                using (var streamSinPermiso = (IDisposable)cliente.ExportarReporte(reqExportPdf, cabecerasSinPermiso, DateTime.UtcNow.AddSeconds(15), ct))
                {
                    dynamic s = streamSinPermiso;
                    Assert.True(await MoverSiguienteStreamAsync((object)s.ResponseStream, ct));
                    dynamic actual = ObtenerActualStream((object)s.ResponseStream);
                    Assert.Equal("E-SEG-PERMISO", (string)actual.Error.Codigo);
                }

                // Usuario autorizado -> consulta real desde SQLite
                var loginAutorizado = await IniciarSesionHostAsync(authCliente, "contador.rep", "ClavePrueba#2026", ct);
                var cabecerasAutorizado = new Metadata { { "sicafin-sesion", loginAutorizado } };
                dynamic respAutorizada = await cliente.ConsultarReporteContableAsync(solicitud, cabecerasAutorizado, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
                Assert.Null(respAutorizada.Error);
                Assert.Equal("Balance de Comprobación", (string)respAutorizada.Titulo);
                Assert.True(respAutorizada.Filas.Count > 0);
            }
            finally
            {
                await appProd.StopAsync(ct);
            }
        }

        // 2. Host Kestrel real con > 4 MiB en streaming (reemplazando solo IConsultasContables por tabla masiva)
        var tablaGrande = CrearTablaMasiva(cantidadFilas: 40_000, columnasExtra: 4);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args =
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
                $"--Datos:RutaBase={rutaBaseCifrada}",
                $"--Datos:ClaveBase={claveBase}",
                "--Datos:Proteccion=Ninguna",
            ],
            ContentRootPath = AppContext.BaseDirectory,
        });
        _ = ServidorGrpc.Configurar(builder);
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.Replace(ServiceDescriptor.Scoped<IConsultasContables>(_ => new ConsultasTablaFijaStub(tablaGrande)));

        await using var appGrande = builder.Build();
        appGrande.UseRateLimiter();
        RegistroServicios.Mapear(appGrande, modulos);
        await appGrande.StartAsync(ct);
        try
        {
            var direccion = appGrande.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            var contratosGrande = Assembly.Load("SICAFIN.Contratos");
            var tipoReportesClientG = contratosGrande.GetType("SICAFIN.Contratos.Comun.ServicioReportes+ServicioReportesClient", throwOnError: true)!;
            var tipoAuthClientG = contratosGrande.GetType("SICAFIN.Contratos.ControlAcceso.ServicioSeguridadYAdministracion+ServicioSeguridadYAdministracionClient", throwOnError: true)!;
            var metodoClienteG = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!;
            dynamic authClienteGrande = metodoClienteG.MakeGenericMethod(tipoAuthClientG).Invoke(canal, null)!;
            var tokenGrande = await IniciarSesionHostAsync(authClienteGrande, "contador.rep", "ClavePrueba#2026", ct);

            dynamic cliente = metodoClienteG.MakeGenericMethod(tipoReportesClientG).Invoke(canal, null)!;
            dynamic reqExportExcel = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "Comun.ExportarReporteSolicitud",
                ("consulta", CrearSolicitudProto(tipo: 1, fechaCorte: "2026-11-26")),
                ("formato", 2));

            using var llamada = (IDisposable)cliente.ExportarReporte(
                reqExportExcel,
                new Metadata { { "sicafin-sesion", tokenGrande } },
                DateTime.UtcNow.AddSeconds(60),
                ct);

            using var buffer = new MemoryStream();
            var fragmentosRecibidos = 0;
            string? huellaRecibida = null;
            dynamic llamadaDyn = llamada;
            var responseStream = (object)llamadaDyn.ResponseStream;
            while (await MoverSiguienteStreamAsync(responseStream, ct))
            {
                dynamic frag = ObtenerActualStream(responseStream);
                Assert.Null(frag.Error);
                huellaRecibida = (string)frag.HuellaSha256;
                ((ByteString)frag.Datos).WriteTo(buffer);
                fragmentosRecibidos++;
            }

            Assert.True(fragmentosRecibidos > 64, $"Se esperaban > 64 fragmentos de 64 KB; recibidos: {fragmentosRecibidos}.");
            Assert.True(buffer.Length > 4 * 1024 * 1024, $"Se esperaba archivo > 4 MiB; tamaño: {buffer.Length} bytes.");
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray())), huellaRecibida);
        }
        finally
        {
            await appGrande.StopAsync(ct);
        }
    }

    private static Task<bool> MoverSiguienteStreamAsync(object responseStream, CancellationToken ct)
    {
        var interfaz = responseStream.GetType().GetInterfaces()
            .First(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAsyncStreamReader<>));
        return (Task<bool>)interfaz.GetMethod("MoveNext")!.Invoke(responseStream, [ct])!;
    }

    private static object ObtenerActualStream(object responseStream)
    {
        var interfaz = responseStream.GetType().GetInterfaces()
            .First(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAsyncStreamReader<>));
        return interfaz.GetProperty("Current")!.GetValue(responseStream)!;
    }

    private static async Task<string> IniciarSesionHostAsync(dynamic authCliente, string usuario, string clave, CancellationToken ct)
    {
        var cmdId = ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")));
        dynamic req = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
            "ControlAcceso.IniciarSesionSolicitud",
            ("comando_id", cmdId),
            ("nombre_usuario", usuario),
            ("contrasenia", clave),
            ("dispositivo", "Caja-Host"));
        dynamic resp = await authCliente.IniciarSesionAsync(req, (Metadata?)null, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
        Assert.True((bool)resp.Exito, (string?)resp.Error?.Mensaje);
        return (string)resp.TokenSesion;
    }

    private static void SembrarUsuarioHost(
        SqliteConnection cn,
        Guid usuarioId,
        string identificacion,
        string nombreUsuario,
        string hashClave,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@personaId,'N','C',@identificacion,'Reporte','Host','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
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
    }

    private static X509Certificate2 CrearCaHost(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Reportes Test", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CrearCertificadoHost(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(System.Net.IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var emitido = req.Create(certCa, DateTimeOffset.UtcNow.AddMinutes(-5), new DateTimeOffset(certCa.NotAfter.ToUniversalTime()).AddMinutes(-1), Guid.NewGuid().ToByteArray());
        return emitido.CopyWithPrivateKey(rsaSrv);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-2")]
    public async Task ExportacionPdfYExcel_IncluyenNombreCajaTituloCortePreliminarFechaUtcYFirmas()
    {
        var ct = TestContext.Current.CancellationToken;
        using var exportador = new ExportadorReporte(nombreCaja: "Caja Comunal Cotopaxi");

        var tablaPreliminar = new TablaReporte(
            "Balance General",
            FechaCortePrueba,
            EsPreliminar: true,
            [new("codigo", "Código"), new("nombre", "Cuenta"), new("saldo", "Saldo ($)")],
            [
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = "110105",
                    ["nombre"] = "Efectivo",
                    ["saldo"] = Dinero.DeCentavos(125_50L),
                },
            ]);

        var excelPreliminar = await exportador.GenerarArchivo(tablaPreliminar, FormatoSalida.Excel, ct);
        Assert.True(excelPreliminar.EsExito);

        using (var ms = new MemoryStream(excelPreliminar.Valor.Contenido))
        using (var libro = new XLWorkbook(ms))
        {
            var textos = libro.Worksheets.First().CellsUsed()
                .Select(c => c.GetFormattedString())
                .ToArray();

            Assert.Contains("Caja Comunal Cotopaxi", textos);
            Assert.Contains("Balance General", textos);
            Assert.Contains(textos, t => t.Contains("2026-11-26", StringComparison.Ordinal));
            Assert.Contains("PRELIMINAR", textos);
            Assert.Contains(textos, t => t.StartsWith("Generado (UTC):", StringComparison.Ordinal) && t.EndsWith('Z'));
            Assert.Contains("Representante Legal", textos);
            Assert.Contains("Contador", textos);
        }

        var tablaDefinitiva = tablaPreliminar with { EsPreliminar = false };
        var excelDefinitivo = await exportador.GenerarArchivo(tablaDefinitiva, FormatoSalida.Excel, ct);
        Assert.True(excelDefinitivo.EsExito);

        using (var ms = new MemoryStream(excelDefinitivo.Valor.Contenido))
        using (var libro = new XLWorkbook(ms))
        {
            var textos = libro.Worksheets.First().CellsUsed()
                .Select(c => c.GetFormattedString())
                .ToArray();
            Assert.DoesNotContain("PRELIMINAR", textos);
        }

        var pdfPreliminar = await exportador.GenerarArchivo(tablaPreliminar, FormatoSalida.Pdf, ct);
        Assert.True(pdfPreliminar.EsExito);
        Assert.True(pdfPreliminar.Valor.Contenido.Length > 1000);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdfPreliminar.Valor.Contenido, 0, 5), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-3")]
    public async Task ExportarExcel_ConservaImportesComoNumerosYPermiteRecalcularSumas()
    {
        var ct = TestContext.Current.CancellationToken;
        using var exportador = new ExportadorReporte();

        var tabla = new TablaReporte(
            "Balance de Comprobación",
            FechaCortePrueba,
            EsPreliminar: false,
            [new("codigo", "Código"), new("monto", "Monto ($)"), new("nivel", "Nivel")],
            [
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = "110105",
                    ["monto"] = Dinero.DeCentavos(100_25L),
                    ["nivel"] = 4,
                },
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = "110310",
                    ["monto"] = Dinero.DeCentavos(250_75L),
                    ["nivel"] = 4,
                },
            ]);

        var resultado = await exportador.GenerarArchivo(tabla, FormatoSalida.Excel, ct);
        Assert.True(resultado.EsExito);

        using var ms = new MemoryStream(resultado.Valor.Contenido);
        using var libro = new XLWorkbook(ms);
        var hoja = libro.Worksheets.First();

        Assert.Equal(XLDataType.Number, hoja.Cell(8, 2).DataType);
        Assert.Equal(XLDataType.Number, hoja.Cell(9, 2).DataType);
        Assert.Equal(100.25m, hoja.Cell(8, 2).GetValue<decimal>());
        Assert.Equal(250.75m, hoja.Cell(9, 2).GetValue<decimal>());

        hoja.Cell(10, 2).FormulaA1 = "SUM(B8:B9)";
        var recalculado = Convert.ToDecimal(hoja.Cell(10, 2).Value.GetNumber(), CultureInfo.InvariantCulture);
        Assert.Equal(351.00m, recalculado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-4")]
    public async Task ImprimirEnServidor_DevuelveSiempreRechazoFuncionalImpresionCliente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var exportador = new ExportadorReporte();
        var presentar = new PresentarReporte(new ConsultasTablaFijaStub(CrearTablaSimple()), exportador);

        var resExportador = await exportador.Imprimir(CrearTablaSimple(), "EPSON-USB", ct);
        Assert.True(resExportador.EsFallo);
        Assert.Equal(TipoError.Funcional, resExportador.Error.Tipo);
        Assert.Equal("E-REP-IMPRESION-CLIENTE", resExportador.Error.Codigo);

        var resCasoUso = await presentar.Imprimir(CrearTablaSimple(), "EPSON-USB", ct);
        Assert.True(resCasoUso.EsFallo);
        Assert.Equal("E-REP-IMPRESION-CLIENTE", resCasoUso.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-5")]
    public async Task ConcurrenciaSemaforo_RechazaExcesoConOcupadoYNoBloqueaVentanilla()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), TimeProvider.System);

        using var exportador = new ExportadorReporte(
            maxExportacionesSimultaneas: 1,
            timeoutEspera: TimeSpan.FromMilliseconds(40));

        var tablaPesada = CrearTablaMasiva(cantidadFilas: 6_000);
        var exportacionActiva = exportador.GenerarArchivo(tablaPesada, FormatoSalida.Excel, ct);
        await Task.Delay(5, ct);
        var exportacionExcedente = exportador.GenerarArchivo(CrearTablaSimple(), FormatoSalida.Pdf, ct);

        // Operación concurrente de ventanilla sobre SQLite mientras la exportación está en curso
        var cronometro = Stopwatch.StartNew();
        using (var ambito = SesionActual.Establecer(
                   SesionActual.UsuarioSistemaId,
                   "sistema",
                   SesionActual.SesionTecnicaSistemaId,
                   []))
        {
            await using var tx = await uow.Iniciar(ct);
            var conteo = await tx.Conexion.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(*) FROM con_plan_cuenta;", transaction: tx.Transaccion, cancellationToken: ct));
            Assert.True(conteo > 0);
            await tx.Deshacer(ct);
        }
        cronometro.Stop();

        var resultados = await Task.WhenAll(exportacionActiva, exportacionExcedente);
        Assert.True(resultados[0].EsExito);
        Assert.True(resultados[1].EsFallo);
        Assert.Equal("E-REP-OCUPADO", resultados[1].Error.Codigo);
        Assert.True(cronometro.ElapsedMilliseconds < 500,
            $"La operación de ventanilla tardó {cronometro.ElapsedMilliseconds} ms (>= 500 ms).");
    }

    private ConsultaSql CrearConsultasSql()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return new ConsultaSql(fabrica);
    }

    private static Guid SembrarAsientoYPresupuesto(SqliteConnection conexion)
    {
        var ejercicioId = Guid.CreateVersion7().ToString("D");
        var periodoId = Guid.CreateVersion7().ToString("D");
        var asientoId = Guid.CreateVersion7().ToString("D");
        var presupuestoId = Guid.CreateVersion7().ToString("D");
        var usuarioSistema = SesionActual.UsuarioSistemaId.ToString("D");

        using var ambito = SesionActual.Establecer(
            SesionActual.UsuarioSistemaId,
            "sistema",
            SesionActual.SesionTecnicaSistemaId,
            []);
        using var tx = conexion.BeginTransaction(deferred: false);

        conexion.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, 2026, 'ABIERTO');

            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');

            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso,
                elaborado_por, aprobado_por, hash_registro
            ) VALUES (
                @asientoId, 'ASI-202611-0001', @periodoId, '2026-11-26', 'DIARIO', 'AUTOMATICO',
                'Registro operativo de prueba SD-C4',
                25000, 25000, 'BORRADOR', NULL, NULL,
                @usuarioSistema, NULL, @hashRegistro
            );

            INSERT INTO con_asiento_detalle (
                detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
            ) VALUES
            (@det1, @asientoId, @ctaEfectivo, NULL, 25000, 0, 'DEP-001'),
            (@det2, @asientoId, @ctaAhorro, NULL, 0, 15000, 'AHO-001'),
            (@det3, @asientoId, @ctaIngreso, NULL, 0, 10000, 'INT-001');

            UPDATE con_asiento_contable
            SET estado = 'APROBADO', aprobado_por = @usuarioSistema
            WHERE asiento_id = @asientoId;

            INSERT INTO con_presupuesto (
                presupuesto_id, ejercicio_id, cuenta_contable_id, mes, valor, resolucion_id
            ) VALUES (
                @presupuestoId, @ejercicioId, @ctaIngreso, 11, 50000, NULL
            );
            """,
            new
            {
                ejercicioId,
                periodoId,
                asientoId,
                presupuestoId,
                usuarioSistema,
                hashRegistro = new string('a', 64),
                det1 = Guid.CreateVersion7().ToString("D"),
                det2 = Guid.CreateVersion7().ToString("D"),
                det3 = Guid.CreateVersion7().ToString("D"),
                ctaEfectivo = SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                ctaAhorro = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
                ctaIngreso = SemillaContablePrueba.CuentaInteresesGanadosConsumo510410.ToString("D"),
            },
            tx);

        tx.Commit();
        return Guid.Parse(ejercicioId);
    }

    private static TablaReporte CrearTablaSimple() =>
        new(
            "Plan de Cuentas",
            FechaCortePrueba,
            EsPreliminar: false,
            [new("codigo", "Código"), new("nombre", "Cuenta")],
            [new Dictionary<string, object?>(StringComparer.Ordinal) { ["codigo"] = "110105", ["nombre"] = "Efectivo" }]);

    private static TablaReporte CrearTablaMasiva(int cantidadFilas, int columnasExtra = 0)
    {
        var columnas = new List<ColumnaReporte>
        {
            new("c1", "Código"),
            new("c2", "Referencia"),
            new("c3", "Glosa"),
            new("c4", "Detalle"),
            new("c5", "Saldo ($)"),
        };
        for (var k = 0; k < columnasExtra; k++)
        {
            columnas.Add(new($"extra_{k}", $"Traza {k + 1}"));
        }

        var filas = new List<IReadOnlyDictionary<string, object?>>(cantidadFilas);
        for (var i = 0; i < cantidadFilas; i++)
        {
            var fila = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["c1"] = $"{i:D6}",
                ["c2"] = Guid.CreateVersion7().ToString("N"),
                ["c3"] = Guid.CreateVersion7().ToString("N"),
                ["c4"] = Guid.CreateVersion7().ToString("N"),
                ["c5"] = Dinero.DeCentavos((i + 1) * 100L),
            };
            for (var k = 0; k < columnasExtra; k++)
            {
                fila[$"extra_{k}"] = Guid.CreateVersion7().ToString("N");
            }

            filas.Add(fila);
        }

        return new TablaReporte("Balance Masivo", FechaCortePrueba, EsPreliminar: false, columnas, filas);
    }

    private static IMessage CrearSolicitudProto(int tipo, string fechaCorte)
    {
        var solicitud = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
            "Comun.ConsultaReporteContableSolicitud",
            ("fecha_corte", fechaCorte));
        var descriptor = solicitud.Descriptor.FindFieldByName("tipo");
        descriptor.Accessor.SetValue(solicitud, Enum.ToObject(descriptor.EnumType.ClrType, tipo));
        return solicitud;
    }

    private static IMessage CrearExportarSolicitudProto(int tipo, int formato, string fechaCorte)
    {
        var consulta = CrearSolicitudProto(tipo, fechaCorte);
        var solicitud = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
            "Comun.ExportarReporteSolicitud",
            ("consulta", consulta));
        var descriptor = solicitud.Descriptor.FindFieldByName("formato");
        descriptor.Accessor.SetValue(solicitud, Enum.ToObject(descriptor.EnumType.ClrType, formato));
        return solicitud;
    }

    private static async Task<IMessage> InvocarConsultarGrpc(
        ReportesGrpc grpc,
        IMessage solicitud,
        ServerCallContext contexto)
    {
        var metodo = typeof(ReportesGrpc).GetMethod(
            nameof(ReportesGrpc.ConsultarReporteContable),
            [solicitud.GetType(), typeof(ServerCallContext)])!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return (IMessage)await tarea;
    }

    private static async Task<(MetadatosArchivoSalida Metadatos, byte[] Bytes)> InvocarExportarGrpc(
        ReportesGrpc grpc,
        int tipo,
        int formato,
        string fechaCorte,
        CancellationToken ct)
    {
        var (meta, bytes, _) = await InvocarExportarGrpcDetallado(grpc, tipo, formato, fechaCorte, ct);
        return (meta, bytes);
    }

    private static async Task<(MetadatosArchivoSalida Metadatos, byte[] Bytes, IReadOnlyList<IMessage> Fragmentos)> InvocarExportarGrpcDetallado(
        ReportesGrpc grpc,
        int tipo,
        int formato,
        string fechaCorte,
        CancellationToken ct)
    {
        var solicitud = CrearExportarSolicitudProto(tipo, formato, fechaCorte);
        var contratos = typeof(ReportesGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .First(a => a.GetName().Name == "SICAFIN.Contratos");
        var tipoFragmento = contratos.GetType("SICAFIN.Contratos.Comun.FragmentoArchivoReporte", throwOnError: true)!;
        var tipoEscritor = typeof(EscritorFlujoPrueba<>).MakeGenericType(tipoFragmento);
        var escritor = Activator.CreateInstance(tipoEscritor)!;
        var tipoInterfazEscritor = typeof(IServerStreamWriter<>).MakeGenericType(tipoFragmento);

        var metodo = typeof(ReportesGrpc).GetMethod(
            nameof(ReportesGrpc.ExportarReporte),
            [solicitud.GetType(), tipoInterfazEscritor, typeof(ServerCallContext)])!;

        var tarea = (Task)metodo.Invoke(grpc, [solicitud, escritor, new ContextoGrpcPrueba(ct)])!;
        await tarea;

        var fragmentos = ((IEscritorFragmentosCaptura)escritor).Fragmentos;
        Assert.NotEmpty(fragmentos);

        using var ms = new MemoryStream();
        foreach (var frag in fragmentos)
        {
            Assert.Null(ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(frag, "error"));
            var bytes = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<ByteString>(frag, "datos");
            ms.Write(bytes.Span);
        }

        var primero = fragmentos[0];
        var meta = new MetadatosArchivoSalida(
            ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(primero, "nombre_archivo"),
            ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(primero, "tipo_contenido"),
            ms.Length,
            ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(primero, "huella_sha256"));

        return (meta, ms.ToArray(), fragmentos);
    }

    private static Dictionary<string, string> LeerCeldasComoDiccionario(IMessage filaProto)
    {
        var celdas = ((System.Collections.IList)filaProto.Descriptor.FindFieldByName("celdas").Accessor.GetValue(filaProto))
            .Cast<IMessage>();
        var dic = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var celda in celdas)
        {
            dic[ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(celda, "columna")] =
                ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(celda, "valor");
        }

        return dic;
    }

    private interface IEscritorFragmentosCaptura
    {
        IReadOnlyList<IMessage> Fragmentos { get; }
    }

    private sealed class EscritorFlujoPrueba<T> : IServerStreamWriter<T>, IEscritorFragmentosCaptura
        where T : IMessage
    {
        private readonly List<IMessage> _fragmentos = [];

        public WriteOptions? WriteOptions { get; set; }

        public IReadOnlyList<IMessage> Fragmentos => _fragmentos;

        public Task WriteAsync(T message)
        {
            _fragmentos.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class ConsultasTablaFijaStub(TablaReporte tabla) : IConsultasContables
    {
        public Task<Resultado<TablaReporte>> BalanceGeneral(DateOnly corte, int? nivel = null, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> EstadoResultados(DateOnly corte, int? nivel = null, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> BalanceComprobacion(DateOnly corte, int? nivel = null, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> MayorGeneral(Guid? cuentaContableId, DateOnly desde, DateOnly corte, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> DiarioGeneral(DateOnly desde, DateOnly hasta, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> SaldosAlCorte(DateOnly corte, IReadOnlyList<string> grupos, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> FlujoEfectivo(DateOnly corte, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> PresupuestoContraReal(Guid ejercicioId, CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));

        public Task<Resultado<TablaReporte>> PlanDeCuentas(CancellationToken ct = default) =>
            Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.comun.v1.ServicioReportes/Prueba";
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

[Trait("Historia", "SCRUM-147")]
public sealed class RecepcionReportePruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task RecibeArchivoMayorDeCuatroMiBConHuellaValida()
    {
        var datos = new byte[65536 * 65 + 1];
        Random.Shared.NextBytes(datos);
        var destino = Path.Combine(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".pdf");
        try
        {
            await RecibirArchivo(datos, huellaInvalida: false, destino);
            Assert.Equal(datos, await File.ReadAllBytesAsync(destino, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(destino);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-4")]
    public async Task RechazaHuellaInvalidaSinReemplazarElDestino()
    {
        var destino = Path.Combine(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".pdf");
        var ct = TestContext.Current.CancellationToken;
        try
        {
            await File.WriteAllBytesAsync(destino, new byte[] { 3, 4 }, ct);
            await Assert.ThrowsAsync<InvalidDataException>(() => RecibirArchivo([1, 2], huellaInvalida: true, destino));
            Assert.Equal(new byte[] { 3, 4 }, await File.ReadAllBytesAsync(destino, ct));
        }
        finally
        {
            File.Delete(destino);
        }
    }

    [Fact]
    public async Task RechazaExtensionNoPermitidaYUncEnRecepcionDeReporte()
    {
        var destinoEjecutable = Path.Combine(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".exe");
        await Assert.ThrowsAsync<InvalidDataException>(() => RecibirArchivo([1, 2], huellaInvalida: false, destinoEjecutable));
        Assert.False(File.Exists(destinoEjecutable));

        await Assert.ThrowsAsync<InvalidDataException>(() => RecibirArchivo([1, 2], huellaInvalida: false, @"\\servidor\compartido\reporte.pdf"));
    }

    private static Task RecibirArchivo(byte[] datos, bool huellaInvalida, string destino)
    {
        var recibir = typeof(SICAFIN.Escritorio.Pantallas.VistaPreviaReporteViewModel)
            .GetMethod(nameof(SICAFIN.Escritorio.Pantallas.VistaPreviaReporteViewModel.RecibirArchivoAsync))!;
        var tipoFragmento = recibir.GetParameters()[0].ParameterType.GetGenericArguments()[0];
        var fragmentos = typeof(RecepcionReportePruebas).GetMethod(nameof(Fragmentos), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(tipoFragmento).Invoke(null, [datos, huellaInvalida]);
        return (Task)recibir.Invoke(null, [fragmentos, destino, TestContext.Current.CancellationToken])!;
    }

    private static async IAsyncEnumerable<T> Fragmentos<T>(byte[] datos, bool huellaInvalida)
    {
        var huella = huellaInvalida ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(datos)).ToLowerInvariant();
        const int tamanoFragmento = ReportesGrpc.TamanoFragmentoBytes;

        for (var pos = 0; pos < datos.Length; pos += tamanoFragmento)
        {
            var longitud = Math.Min(tamanoFragmento, datos.Length - pos);
            yield return (T)ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "Comun.FragmentoArchivoReporte",
                ("indice", pos / tamanoFragmento),
                ("datos", ByteString.CopyFrom(datos, pos, longitud)),
                ("huella_sha256", huella),
                ("nombre_archivo", "reporte.pdf"),
                ("tipo_contenido", "application/pdf"),
                ("es_ultimo", pos + longitud == datos.Length));
            await Task.Yield();
        }
    }
}
