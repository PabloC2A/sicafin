using System.Collections;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[CollectionDefinition("Configuracion de cajas y tipos de transaccion", DisableParallelization = true)]
public sealed class ColeccionConfiguracionCajasYTiposTransaccion { }

[Collection("Configuracion de cajas y tipos de transaccion")]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-35")]
public sealed class ServicioConfigurarCajasYTiposDeTransaccionPruebas : BaseDePrueba
{
    private const string ServicioNombreGrpc = "sicafin.control_acceso.v1.ServicioSeguridadYAdministracion";
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private const string PermisoConfigurarInstitucion = "d13.configurar_institucion_y_oficinas";
    private const string PermisoConfigurarCajasYTipos = "d13.configurar_cajas_y_tipos_de_transaccion";
    private const string TipoRetAhoId = "b2b741e1-404d-5647-8ca0-f06f78a8189f";
    private const string TipoDesembolsoId = "ad587c0a-9859-5bee-bdda-c46d1804bea0";
    private const string TipoMultaId = "2a822da0-1da8-5880-b91d-82473a3949ee";
    private const string TipoPagoNominaId = "da908d70-8fa5-51f7-9fdf-9f71096a3038";
    private const string ContraseniaPrueba = "Clave!Cajas#2026";

    private const int TipoErrorFuncional = 1;
    private const int TipoCajaVentanilla = 1;
    private const int TipoCajaFondo = 2;
    private const int ModuloTransaccionAho = 1;
    private const int ModuloTransaccionCre = 2;
    private const int ModuloTransaccionPer = 3;
    private const int ModuloTransaccionTes = 4;
    private const int NaturalezaTransaccionIngreso = 1;
    private const int NaturalezaTransaccionEgreso = 2;
    private const int TipoEntidadAhorro = 2;
    private const int EstadoJuridicoActiva = 1;
    private const int EstadoRegularizacionRegularizada = 3;
    private const int ReglaGaranteRechazarBaja = 1;
    private const int TipoVinculoGremio = 2;

    private static readonly Lazy<string> HashClavePrueba = new(
        () => new DerivadorClaves().Derivar(ContraseniaPrueba));

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public async Task ConfigurarCajasYTiposTransaccion_FlujoPrincipalPorGrpc_PersisteListaYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var (rutaCifrada, claveBase) = PrepararBaseCifradaConTerritorioYUsuarios();
        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);

        long tiposIniciales;
        long eventosIniciales;
        using (var cnInicial = fabrica.Abrir())
        {
            tiposIniciales = await cnInicial.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;");
            eventosIniciales = await cnInicial.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");
        }

        await ConClienteGrpcAsync(
            rutaCifrada,
            claveBase,
            async (invocador, tokenAdmin, sesionAdminId) =>
            {
                var oficinaId = await ConfigurarInstitucionBaseAsync(invocador, tokenAdmin, ct);

                var solicitudAlta = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [
                        CrearCajaEntrada(string.Empty, oficinaId, TipoCajaVentanilla, 250_000L),
                        CrearCajaEntrada(string.Empty, oficinaId, TipoCajaFondo, 1_500_000L),
                    ],
                    [
                        CrearTipoTransaccionEntrada(
                            TipoDesembolsoId,
                            "DESEMB",
                            ModuloTransaccionCre,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: false,
                            permitidaNorma: true,
                            requiereDobleFirma: true,
                            montoDobleFirmaCentavos: 100_000L),
                        CrearTipoTransaccionEntrada(
                            TipoRetAhoId,
                            "RET_AHO",
                            ModuloTransaccionAho,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: true,
                            permitidaNorma: true,
                            requiereDobleFirma: true,
                            montoDobleFirmaCentavos: 50_000L),
                    ]);

                var respuestaAlta = await ConfigurarCajasAsync(invocador, solicitudAlta, tokenAdmin, ct);
                AssertExito(respuestaAlta);
                Assert.Null(LeerCampoOpcional(respuestaAlta, "error"));

                var cajasResp = LeerLista(respuestaAlta, "cajas");
                var ventanillaResp = Assert.Single(cajasResp, c => LeerInt(c, "tipo") == TipoCajaVentanilla);
                var fondoResp = Assert.Single(cajasResp, c => LeerInt(c, "tipo") == TipoCajaFondo);
                var ventanillaIdTexto = LeerTexto(ventanillaResp, "caja_id");
                var fondoIdTexto = LeerTexto(fondoResp, "caja_id");
                Assert.True(Guid.TryParseExact(ventanillaIdTexto, "D", out var ventanillaId) && ventanillaId != Guid.Empty);
                Assert.True(Guid.TryParseExact(fondoIdTexto, "D", out var fondoId) && fondoId != Guid.Empty);
                Assert.Equal(oficinaId, LeerTexto(ventanillaResp, "oficina_id"));
                Assert.Equal(250_000L, LeerCentavos(ventanillaResp, "limite_efectivo"));
                Assert.Equal(oficinaId, LeerTexto(fondoResp, "oficina_id"));
                Assert.Equal(1_500_000L, LeerCentavos(fondoResp, "limite_efectivo"));

                var tiposResp = LeerLista(respuestaAlta, "tipos_transaccion");
                var desembolsoResp = Assert.Single(tiposResp, t => LeerTexto(t, "codigo") == "DESEMB");
                Assert.Equal(TipoDesembolsoId, LeerTexto(desembolsoResp, "tipo_id"));
                Assert.Equal(ModuloTransaccionCre, LeerInt(desembolsoResp, "modulo"));
                Assert.Equal(NaturalezaTransaccionEgreso, LeerInt(desembolsoResp, "naturaleza"));
                Assert.False(LeerBool(desembolsoResp, "afecta_efectivo"));
                Assert.True(LeerBool(desembolsoResp, "permitida_norma"));
                Assert.True(LeerBool(desembolsoResp, "requiere_doble_firma"));
                Assert.Equal(100_000L, LeerCentavos(desembolsoResp, "monto_doble_firma"));

                var retAhoResp = Assert.Single(tiposResp, t => LeerTexto(t, "codigo") == "RET_AHO");
                Assert.Equal(TipoRetAhoId, LeerTexto(retAhoResp, "tipo_id"));
                Assert.True(LeerBool(retAhoResp, "requiere_doble_firma"));
                Assert.Equal(50_000L, LeerCentavos(retAhoResp, "monto_doble_firma"));

                // Actualiza el límite de efectivo de la ventanilla existente enviando su caja_id.
                var solicitudActualizacionCaja = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [CrearCajaEntrada(ventanillaIdTexto, oficinaId, TipoCajaVentanilla, 300_000L)],
                    []);

                var respuestaAct = await ConfigurarCajasAsync(invocador, solicitudActualizacionCaja, tokenAdmin, ct);
                AssertExito(respuestaAct);
                var ventanillaAct = Assert.Single(LeerLista(respuestaAct, "cajas"), c => LeerTexto(c, "caja_id") == ventanillaIdTexto);
                Assert.Equal(300_000L, LeerCentavos(ventanillaAct, "limite_efectivo"));

                // Verifica persistencia exacta en SQLite.
                using (var cn = fabrica.Abrir())
                {
                    Assert.Equal(2L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                    var cajasBd = (await cn.QueryAsync<(string CajaId, string OficinaId, string Tipo, long LimiteEfectivo)>(
                        "SELECT caja_id AS CajaId, oficina_id AS OficinaId, tipo AS Tipo, limite_efectivo AS LimiteEfectivo FROM tes_caja;"))
                        .ToDictionary(c => c.CajaId, StringComparer.Ordinal);
                    Assert.Equal((oficinaId, "VENTANILLA", 300_000L), (cajasBd[ventanillaIdTexto].OficinaId, cajasBd[ventanillaIdTexto].Tipo, cajasBd[ventanillaIdTexto].LimiteEfectivo));
                    Assert.Equal((oficinaId, "FONDO", 1_500_000L), (cajasBd[fondoIdTexto].OficinaId, cajasBd[fondoIdTexto].Tipo, cajasBd[fondoIdTexto].LimiteEfectivo));

                    Assert.Equal(tiposIniciales, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                    var desembolsoBd = await cn.QuerySingleAsync<(string Modulo, string Naturaleza, long AfectaEfectivo, long PermitidaNorma, long RequiereDobleFirma, long MontoDobleFirma)>(
                        """
                        SELECT modulo AS Modulo, naturaleza AS Naturaleza,
                               afecta_efectivo AS AfectaEfectivo, permitida_norma AS PermitidaNorma,
                               requiere_doble_firma AS RequiereDobleFirma, monto_doble_firma AS MontoDobleFirma
                        FROM tes_tipo_transaccion
                        WHERE tipo_id = @id;
                        """,
                        new { id = TipoDesembolsoId });
                    Assert.Equal(("CRE", "E", 0L, 1L, 1L, 100_000L), desembolsoBd);

                    var retAhoBd = await cn.QuerySingleAsync<(long RequiereDobleFirma, long MontoDobleFirma)>(
                        "SELECT requiere_doble_firma AS RequiereDobleFirma, monto_doble_firma AS MontoDobleFirma FROM tes_tipo_transaccion WHERE tipo_id = @id;",
                        new { id = TipoRetAhoId });
                    Assert.Equal((1L, 50_000L), retAhoBd);
                }

                // Consulta vía gRPC ListarCajasYTiposTransaccion con y sin filtro normativo / de oficina.
                var listadoCompleto = await ListarCajasAsync(
                    invocador,
                    MensajeContrato("ControlAcceso.ListarCajasYTiposTransaccionSolicitud", ("oficina_id", oficinaId), ("solo_permitidos_norma", false)),
                    tokenAdmin,
                    ct);
                AssertExito(listadoCompleto);
                var cajasListadas = LeerLista(listadoCompleto, "cajas");
                var tiposListados = LeerLista(listadoCompleto, "tipos_transaccion");
                Assert.Equal(2, cajasListadas.Length);
                Assert.Equal(300_000L, LeerCentavos(Assert.Single(cajasListadas, c => LeerTexto(c, "caja_id") == ventanillaIdTexto), "limite_efectivo"));
                Assert.Equal(1_500_000L, LeerCentavos(Assert.Single(cajasListadas, c => LeerTexto(c, "caja_id") == fondoIdTexto), "limite_efectivo"));
                Assert.Equal((int)tiposIniciales, tiposListados.Length);
                Assert.Contains(tiposListados, t => LeerTexto(t, "codigo") == "DESEMB" && LeerCentavos(t, "monto_doble_firma") == 100_000L);
                Assert.Contains(tiposListados, t => LeerTexto(t, "codigo") == "RET_AHO" && LeerCentavos(t, "monto_doble_firma") == 50_000L);
                Assert.Contains(tiposListados, t => LeerTexto(t, "codigo") == "MULTA" && !LeerBool(t, "permitida_norma"));

                var listadoSoloPermitidos = await ListarCajasAsync(
                    invocador,
                    MensajeContrato("ControlAcceso.ListarCajasYTiposTransaccionSolicitud", ("oficina_id", oficinaId), ("solo_permitidos_norma", true)),
                    tokenAdmin,
                    ct);
                AssertExito(listadoSoloPermitidos);
                Assert.Equal(2, LeerLista(listadoSoloPermitidos, "cajas").Length);
                var tiposPermitidos = LeerLista(listadoSoloPermitidos, "tipos_transaccion");
                Assert.All(tiposPermitidos, t => Assert.True(LeerBool(t, "permitida_norma")));
                Assert.DoesNotContain(tiposPermitidos, t => LeerTexto(t, "codigo") is "MULTA" or "PAGO_NOMINA");
                Assert.Contains(tiposPermitidos, t => LeerTexto(t, "codigo") == "DESEMB");

                var listadoOtraOficina = await ListarCajasAsync(
                    invocador,
                    MensajeContrato("ControlAcceso.ListarCajasYTiposTransaccionSolicitud", ("oficina_id", Guid.CreateVersion7().ToString("D")), ("solo_permitidos_norma", false)),
                    tokenAdmin,
                    ct);
                AssertExito(listadoOtraOficina);
                Assert.Empty(LeerLista(listadoOtraOficina, "cajas"));

                // Verifica: bitácora íntegra y eventos atribuidos a la sesión del administrador.
                using (var cnAud = fabrica.Abrir())
                {
                    Assert.Equal(0L, await cnAud.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
                    Assert.True(await cnAud.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;") > eventosIniciales);
                    Assert.Equal(2L, await cnAud.ExecuteScalarAsync<long>(
                        "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'tes_caja' AND accion = 'INSERT' AND sesion_usuario_id = @sid;",
                        new { sid = sesionAdminId }));
                    Assert.Equal(1L, await cnAud.ExecuteScalarAsync<long>(
                        "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'tes_caja' AND accion = 'UPDATE' AND sesion_usuario_id = @sid;",
                        new { sid = sesionAdminId }));
                    Assert.Equal(0L, await cnAud.ExecuteScalarAsync<long>(
                        "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'tes_tipo_transaccion' AND accion = 'INSERT' AND sesion_usuario_id = @sid;",
                        new { sid = sesionAdminId }));
                    Assert.Equal(2L, await cnAud.ExecuteScalarAsync<long>(
                        "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'tes_tipo_transaccion' AND accion = 'UPDATE' AND sesion_usuario_id = @sid;",
                        new { sid = sesionAdminId }));
                }
            },
            ct);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public async Task ConfigurarCajasYTiposTransaccion_SinInstitucionOOficinaInexistente_RechazaConErrorFuncionalYSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        var (rutaCifrada, claveBase) = PrepararBaseCifradaConTerritorioYUsuarios();
        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);

        long tiposIniciales;
        using (var cnInicial = fabrica.Abrir())
        {
            tiposIniciales = await cnInicial.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;");
        }

        await ConClienteGrpcAsync(
            rutaCifrada,
            claveBase,
            async (invocador, tokenAdmin, _) =>
            {
                // 1. Sin institución configurada: rechaza aunque solo se envíe un tipo de transacción válido.
                var sinInstitucionTipo = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [],
                    [
                        CrearTipoTransaccionEntrada(
                            TipoRetAhoId,
                            "RET_AHO",
                            ModuloTransaccionAho,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: true,
                            permitidaNorma: true,
                            requiereDobleFirma: false,
                            montoDobleFirmaCentavos: 0L),
                    ]);

                var respSinInstTipo = await ConfigurarCajasAsync(invocador, sinInstitucionTipo, tokenAdmin, ct);
                AssertErrorFuncional(respSinInstTipo);

                // 2. Sin institución configurada: rechaza también al intentar registrar una caja.
                var sinInstitucionCaja = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [CrearCajaEntrada(string.Empty, Guid.CreateVersion7().ToString("D"), TipoCajaVentanilla, 100_000L)],
                    []);

                var respSinInstCaja = await ConfigurarCajasAsync(invocador, sinInstitucionCaja, tokenAdmin, ct);
                AssertErrorFuncional(respSinInstCaja);

                using (var cnSinInst = fabrica.Abrir())
                {
                    Assert.Equal(0L, await cnSinInst.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM reg_institucion;"));
                    Assert.Equal(0L, await cnSinInst.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                    Assert.Equal(tiposIniciales, await cnSinInst.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                }

                // 3. Con institución configurada pero oficina_id inexistente: rechaza todo el lote atómicamente.
                _ = await ConfigurarInstitucionBaseAsync(invocador, tokenAdmin, ct);

                var oficinaInexistente = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [CrearCajaEntrada(string.Empty, Guid.CreateVersion7().ToString("D"), TipoCajaVentanilla, 100_000L)],
                    [
                        CrearTipoTransaccionEntrada(
                            TipoRetAhoId,
                            "RET_AHO",
                            ModuloTransaccionAho,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: false,
                            permitidaNorma: true,
                            requiereDobleFirma: false,
                            montoDobleFirmaCentavos: 0L),
                    ]);

                var respOficinaInexistente = await ConfigurarCajasAsync(invocador, oficinaInexistente, tokenAdmin, ct);
                AssertErrorFuncional(respOficinaInexistente);

                using var cnFinal = fabrica.Abrir();
                Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                Assert.Equal(tiposIniciales, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
            },
            ct);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public async Task ConfigurarCajasYTiposTransaccion_ReglaDobleFirmaYMontosNegativos_RechazaSinModificarBase()
    {
        var ct = TestContext.Current.CancellationToken;
        var (rutaCifrada, claveBase) = PrepararBaseCifradaConTerritorioYUsuarios();
        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);

        long tiposIniciales;
        using (var cnInicial = fabrica.Abrir())
        {
            tiposIniciales = await cnInicial.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;");
        }

        await ConClienteGrpcAsync(
            rutaCifrada,
            claveBase,
            async (invocador, tokenAdmin, _) =>
            {
                var oficinaId = await ConfigurarInstitucionBaseAsync(invocador, tokenAdmin, ct);

                // 1. R-03 (junto a una caja válida para comprobar atomicidad): requiere_doble_firma = false con monto_doble_firma > 0.
                var solDobleFirmaInconsistente = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [CrearCajaEntrada(string.Empty, oficinaId, TipoCajaFondo, 500_000L)],
                    [
                        CrearTipoTransaccionEntrada(
                            TipoRetAhoId,
                            "RET_AHO",
                            ModuloTransaccionAho,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: true,
                            permitidaNorma: true,
                            requiereDobleFirma: false,
                            montoDobleFirmaCentavos: 25_000L),
                    ]);

                var respDobleFirma = await ConfigurarCajasAsync(invocador, solDobleFirmaInconsistente, tokenAdmin, ct);
                AssertErrorFuncional(respDobleFirma, "E-TES-DOBLE-FIRMA-INCONSISTENTE");

                // 2. limite_efectivo < 0.
                var solLimiteNegativo = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [CrearCajaEntrada(string.Empty, oficinaId, TipoCajaVentanilla, -1L)],
                    []);

                var respLimiteNegativo = await ConfigurarCajasAsync(invocador, solLimiteNegativo, tokenAdmin, ct);
                AssertErrorFuncional(respLimiteNegativo);

                // 3. monto_doble_firma < 0.
                var solMontoNegativo = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [],
                    [
                        CrearTipoTransaccionEntrada(
                            TipoRetAhoId,
                            "RET_AHO",
                            ModuloTransaccionAho,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: true,
                            permitidaNorma: true,
                            requiereDobleFirma: true,
                            montoDobleFirmaCentavos: -100L),
                    ]);

                var respMontoNegativo = await ConfigurarCajasAsync(invocador, solMontoNegativo, tokenAdmin, ct);
                AssertErrorFuncional(respMontoNegativo, "E-TES-DOBLE-FIRMA-MONTO-INVALIDO");

                using var cn = fabrica.Abrir();
                Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                Assert.Equal(tiposIniciales, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                Assert.Equal((1L, 0L), await cn.QuerySingleAsync<(long, long)>(
                    "SELECT requiere_doble_firma, monto_doble_firma FROM tes_tipo_transaccion WHERE tipo_id = @id;",
                    new { id = TipoRetAhoId }));
                Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
            },
            ct);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public async Task ConfigurarCajasYTiposTransaccion_CategoriaNoPermitidaEnAltaOEdicion_RechazaSinCambiosNiAuditoriaDeExito()
    {
        var ct = TestContext.Current.CancellationToken;
        var (rutaCifrada, claveBase) = PrepararBaseCifradaConTerritorioYUsuarios();
        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);

        await ConClienteGrpcAsync(
            rutaCifrada,
            claveBase,
            async (invocador, tokenAdmin, _) =>
            {
                var oficinaId = await ConfigurarInstitucionBaseAsync(invocador, tokenAdmin, ct);
                var antes = LeerEstadoConfiguracion(fabrica);

                // El cliente declara permitida_norma = true: la elegibilidad la decide el catálogo del servidor.
                (string Caso, string TipoId, string Codigo, int Modulo, int Naturaleza, string CodigoError)[] intentos =
                [
                    ("alta fuera del catálogo", string.Empty, "REMESA_EXTERIOR", ModuloTransaccionTes, NaturalezaTransaccionIngreso, "E-TES-TIPO-NO-PERMITIDO"),
                    ("alta que repite una categoría no permitida", string.Empty, "MULTA", ModuloTransaccionPer, NaturalezaTransaccionIngreso, "E-TES-TIPO-NO-PERMITIDO"),
                    ("alta que repite un código permitido", string.Empty, "RET_AHO", ModuloTransaccionAho, NaturalezaTransaccionEgreso, "E-TES-TIPO-NO-PERMITIDO"),
                    ("edición de MULTA", TipoMultaId,"MULTA", ModuloTransaccionPer, NaturalezaTransaccionIngreso, "E-TES-TIPO-NO-PERMITIDO"),
                    ("edición de PAGO_NOMINA", TipoPagoNominaId, "PAGO_NOMINA", ModuloTransaccionTes, NaturalezaTransaccionEgreso, "E-TES-TIPO-NO-PERMITIDO"),
                    ("cambio de código de un tipo permitido", TipoRetAhoId, "REMESA_EXTERIOR", ModuloTransaccionAho, NaturalezaTransaccionEgreso, "E-TES-TIPO-CODIGO-INMUTABLE"),
                ];

                foreach (var intento in intentos)
                {
                    var solicitud = CrearSolicitudConfigurar(
                        NuevoComandoId(),
                        [CrearCajaEntrada(string.Empty, oficinaId, TipoCajaVentanilla, 200_000L)],
                        [
                            CrearTipoTransaccionEntrada(
                                intento.TipoId,
                                intento.Codigo,
                                intento.Modulo,
                                intento.Naturaleza,
                                afectaEfectivo: true,
                                permitidaNorma: true,
                                requiereDobleFirma: true,
                                montoDobleFirmaCentavos: 10_000L),
                        ]);

                    var respuesta = await ConfigurarCajasAsync(invocador, solicitud, tokenAdmin, ct);

                    Assert.False(LeerBool(respuesta, "exito"), intento.Caso);
                    AssertErrorFuncional(respuesta, intento.CodigoError);
                    Assert.Equal(antes, LeerEstadoConfiguracion(fabrica));
                }

                // un tipo permitido del catálogo se configura sin que el cliente declare la norma.
                var permitida = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [],
                    [
                        CrearTipoTransaccionEntrada(
                            TipoRetAhoId,
                            "RET_AHO",
                            ModuloTransaccionAho,
                            NaturalezaTransaccionEgreso,
                            afectaEfectivo: true,
                            permitidaNorma: false,
                            requiereDobleFirma: true,
                            montoDobleFirmaCentavos: 75_000L),
                    ]);

                var respuestaPermitida = await ConfigurarCajasAsync(invocador, permitida, tokenAdmin, ct);

                AssertExito(respuestaPermitida);
                var retAho = Assert.Single(LeerLista(respuestaPermitida, "tipos_transaccion"));
                Assert.True(LeerBool(retAho, "permitida_norma"));
                Assert.Equal(75_000L, LeerCentavos(retAho, "monto_doble_firma"));
            },
            ct);
    }

    private static string LeerEstadoConfiguracion(FabricaConexiones fabrica)
    {
        using var cn = fabrica.Abrir();
        return cn.ExecuteScalar<string>(
            """
            SELECT
                (SELECT group_concat(fila, ';') FROM (
                    SELECT concat_ws('|', tipo_id, codigo, modulo, naturaleza, afecta_efectivo,
                                     permitida_norma, requiere_doble_firma, monto_doble_firma) AS fila
                    FROM tes_tipo_transaccion ORDER BY tipo_id))
                || '#cajas=' || (SELECT COUNT(*) FROM tes_caja)
                || '#auditoria=' || (SELECT COUNT(*) FROM aud_bitacora_auditoria
                                     WHERE tabla IN ('tes_caja', 'tes_tipo_transaccion', 'aud_comando_procesado'))
                || '#comandos=' || (SELECT COUNT(*) FROM aud_comando_procesado
                                    WHERE operacion = 'D13.ConfigurarCajasYTiposTransaccion');
            """)!;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-2")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public async Task ConfigurarCajasYTiposTransaccion_ComandoRepetidoYConflicto_CumpleIdempotenciaSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        var (rutaCifrada, claveBase) = PrepararBaseCifradaConTerritorioYUsuarios();
        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);

        long tiposIniciales;
        using (var cnInicial = fabrica.Abrir())
        {
            tiposIniciales = await cnInicial.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;");
        }

        await ConClienteGrpcAsync(
            rutaCifrada,
            claveBase,
            async (invocador, tokenAdmin, _) =>
            {
                var oficinaId = await ConfigurarInstitucionBaseAsync(invocador, tokenAdmin, ct);
                var comandoIdTexto = Guid.CreateVersion7().ToString("D");

                IMessage ConstruirSolicitud(long limiteEfectivoCentavos, long montoDobleFirmaCentavos) =>
                    CrearSolicitudConfigurar(
                        MensajeContrato("Comun.ComandoId", ("valor", comandoIdTexto)),
                        [CrearCajaEntrada(string.Empty, oficinaId, TipoCajaVentanilla, limiteEfectivoCentavos)],
                        [
                            CrearTipoTransaccionEntrada(
                                TipoRetAhoId,
                                "RET_AHO",
                                ModuloTransaccionAho,
                                NaturalezaTransaccionEgreso,
                                afectaEfectivo: true,
                                permitidaNorma: true,
                                requiereDobleFirma: true,
                                montoDobleFirmaCentavos),
                        ]);

                var primera = await ConfigurarCajasAsync(invocador, ConstruirSolicitud(200_000L, 30_000L), tokenAdmin, ct);
                AssertExito(primera);

                long eventosDespuesPrimera;
                using (var cn = fabrica.Abrir())
                {
                    Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                    Assert.Equal(tiposIniciales, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                    eventosDespuesPrimera = await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");
                    Assert.Equal(1L, await cn.ExecuteScalarAsync<long>(
                        "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
                        new { id = comandoIdTexto }));
                }

                // Repetición idempotente: mismo ComandoId y mismo payload.
                var repeticion = await ConfigurarCajasAsync(invocador, ConstruirSolicitud(200_000L, 30_000L), tokenAdmin, ct);
                AssertExito(repeticion);
                Assert.True(primera.Equals(repeticion));
                Assert.Equal(
                    LeerLista(primera, "cajas").Select(static c => c.ToByteArray()),
                    LeerLista(repeticion, "cajas").Select(static c => c.ToByteArray()));
                Assert.Equal(
                    LeerLista(primera, "tipos_transaccion").Select(static t => t.ToByteArray()),
                    LeerLista(repeticion, "tipos_transaccion").Select(static t => t.ToByteArray()));

                using (var cnTrasRepeticion = fabrica.Abrir())
                {
                    Assert.Equal(1L, await cnTrasRepeticion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                    Assert.Equal(tiposIniciales, await cnTrasRepeticion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                    Assert.Equal(eventosDespuesPrimera, await cnTrasRepeticion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;"));
                    Assert.Equal(1L, await cnTrasRepeticion.ExecuteScalarAsync<long>(
                        "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
                        new { id = comandoIdTexto }));
                }

                // Conflicto de idempotencia: mismo ComandoId con distinto límite en caja.
                var respConflictoCaja = await ConfigurarCajasAsync(invocador, ConstruirSolicitud(250_000L, 30_000L), tokenAdmin, ct);
                AssertErrorFuncional(respConflictoCaja, "E-COM-IDEMPOTENCIA-CONFLICTO");

                // Conflicto de idempotencia: mismo ComandoId con distinto monto en tipo de transacción.
                var respConflictoTipo = await ConfigurarCajasAsync(invocador, ConstruirSolicitud(200_000L, 45_000L), tokenAdmin, ct);
                AssertErrorFuncional(respConflictoTipo, "E-COM-IDEMPOTENCIA-CONFLICTO");

                using var cnFinal = fabrica.Abrir();
                Assert.Equal(1L, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                Assert.Equal(tiposIniciales, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                Assert.Equal(eventosDespuesPrimera, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;"));
                Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
            },
            ct);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public async Task ConfigurarCajasYTiposTransaccionYListar_SinSesionOSinPermiso_RechazaConErrorEsperado()
    {
        var ct = TestContext.Current.CancellationToken;
        var (rutaCifrada, claveBase) = PrepararBaseCifradaConTerritorioYUsuarios(sembrarNoAutorizados: true);
        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);

        long tiposIniciales;
        using (var cnInicial = fabrica.Abrir())
        {
            tiposIniciales = await cnInicial.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;");
        }

        await ConClienteGrpcAsync(
            rutaCifrada,
            claveBase,
            async (invocador, tokenAdmin, _) =>
            {
                var oficinaId = await ConfigurarInstitucionBaseAsync(invocador, tokenAdmin, ct);

                var solicitudValida = CrearSolicitudConfigurar(
                    NuevoComandoId(),
                    [CrearCajaEntrada(string.Empty, oficinaId, TipoCajaVentanilla, 150_000L)],
                    []);

                var consultaValida = MensajeContrato(
                    "ControlAcceso.ListarCajasYTiposTransaccionSolicitud",
                    ("oficina_id", oficinaId),
                    ("solo_permitidos_norma", true));

                // 1. Llamadas sin encabezado sicafin-sesion -> E-SEG-SESION en ValidadorSesion.
                var exConfigSinSesion = await Assert.ThrowsAsync<RpcException>(() =>
                    ConfigurarCajasAsync(invocador, solicitudValida, tokenSesion: null, ct));
                Assert.Equal(StatusCode.Unauthenticated, exConfigSinSesion.StatusCode);
                Assert.Equal("E-SEG-SESION", exConfigSinSesion.Trailers.GetValue("codigo-error"));

                var exListarSinSesion = await Assert.ThrowsAsync<RpcException>(() =>
                    ListarCajasAsync(invocador, consultaValida, tokenSesion: null, ct));
                Assert.Equal(StatusCode.Unauthenticated, exListarSinSesion.StatusCode);
                Assert.Equal("E-SEG-SESION", exListarSinSesion.Trailers.GetValue("codigo-error"));

                // 2. Llamada usando la sesión técnica del sistema por red -> E-SEG-SESION.
                var tokenSistema = SesionActual.SesionTecnicaSistemaId.ToString("D");
                var exTokenSistema = await Assert.ThrowsAsync<RpcException>(() =>
                    ConfigurarCajasAsync(invocador, solicitudValida, tokenSistema, ct));
                Assert.Equal(StatusCode.Unauthenticated, exTokenSistema.StatusCode);
                Assert.Equal("E-SEG-SESION", exTokenSistema.Trailers.GetValue("codigo-error"));

                // 3. Usuario CAJERO sin permiso d13.configurar_cajas_y_tipos_de_transaccion -> E-SEG-PERMISO-DENEGADO.
                var (tokenCajero, _) = await IniciarSesionAsync(invocador, "cajero.cajas", ContraseniaPrueba, ct);
                var respCajeroConfig = await ConfigurarCajasAsync(invocador, solicitudValida, tokenCajero, ct);
                AssertErrorFuncional(respCajeroConfig, "E-SEG-PERMISO-DENEGADO");

                var respCajeroListar = await ListarCajasAsync(invocador, consultaValida, tokenCajero, ct);
                Assert.True((bool)respCajeroListar.Descriptor.FindFieldByName("exito").Accessor.GetValue(respCajeroListar)!);

                // 4. Usuario AUDITOR sin permiso de escritura -> configuración rechazada, lectura de catálogo permitida.
                var (tokenAuditor, _) = await IniciarSesionAsync(invocador, "auditor.cajas", ContraseniaPrueba, ct);
                var respAuditorConfig = await ConfigurarCajasAsync(invocador, solicitudValida, tokenAuditor, ct);
                AssertErrorFuncional(respAuditorConfig, "E-SEG-AUDITOR-SOLO-LECTURA");

                var respAuditorListar = await ListarCajasAsync(invocador, consultaValida, tokenAuditor, ct);
                Assert.True((bool)respAuditorListar.Descriptor.FindFieldByName("exito").Accessor.GetValue(respAuditorListar)!);

                using var cn = fabrica.Abrir();
                Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_caja;"));
                Assert.Equal(tiposIniciales, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM tes_tipo_transaccion;"));
                Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
            },
            ct);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-3")]
    public void DisparadorSqlite_EliminarTipoTransaccion_RechazaConCodigoTraducibleYMantieneBitacoraIntegra()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var traductor = new TraductorErrores();

        using var cn = AbrirConexion();
        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO';"));

        var error = traductor.Traducir(exDelete);
        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.Equal(CodigosError.Dat001, error.Codigo);
        Assert.StartsWith("E-", error.Codigo, StringComparison.Ordinal);
        Assert.DoesNotContain("CREATE TRIGGER", error.Mensaje, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO';"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private (string RutaCifrada, string ClaveBase) PrepararBaseCifradaConTerritorioYUsuarios(bool sembrarNoAutorizados = false)
    {
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = Path.Combine(CarpetaTemporal, "cajas-grpc.db");
        File.Copy(RutaBase, rutaCifrada, overwrite: true);

        using (var cnPlano = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = rutaCifrada, Pooling = false }.ConnectionString))
        {
            cnPlano.Open();
            EjecutarSqlDirecto(cnPlano, "PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4;");
            EjecutarSqlDirecto(cnPlano, $"PRAGMA rekey = '{claveBase.Replace("'", "''", StringComparison.Ordinal)}';");
        }

        var fabrica = AbrirFabricaCifrada(rutaCifrada, claveBase);
        using var cn = fabrica.Abrir();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('11', 'Loja');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1101', '11', 'Loja');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES
                ('110150', '1101', 'El Sagrario', 'URBANA');
            """,
            transaction: tx);

        SembrarUsuarioEnTx(
            cn,
            tx,
            "admin.cajas",
            HashClavePrueba.Value,
            "0102030951",
            RolAdminId,
            [PermisoConfigurarInstitucion, PermisoConfigurarCajasYTipos]);

        if (sembrarNoAutorizados)
        {
            SembrarUsuarioEnTx(
                cn,
                tx,
                "cajero.cajas",
                HashClavePrueba.Value,
                "0102030952",
                RolCajeroId,
                ["d1.depositar"]);

            SembrarUsuarioEnTx(
                cn,
                tx,
                "auditor.cajas",
                HashClavePrueba.Value,
                "0102030953",
                RolAuditorId,
                null);
        }

        tx.Commit();
        return (rutaCifrada, claveBase);
    }

    private static FabricaConexiones AbrirFabricaCifrada(string rutaCifrada, string claveBase)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaCifrada, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private static void SembrarUsuarioEnTx(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string rolId,
        IReadOnlyList<string>? permisos)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Usuario', 'Cajas', NULL,
                '1990-02-14', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);

        if (permisos is not null)
        {
            foreach (var permiso in permisos)
            {
                cn.Execute(
                    "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                    new { rolId, permiso },
                    tx);
            }
        }
    }

    private async Task ConClienteGrpcAsync(
        string rutaCifrada,
        string claveBase,
        Func<CallInvoker, string, string, Task> ejecutar,
        CancellationToken ct)
    {
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var huellaSpkiSrv = CalcularHuellaSpki(certSrv);
        var rutaPfx = Path.Combine(CarpetaTemporal, "cajas-grpc.pfx");
        const string clavePfx = "pfx-cajas-35";
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
            $"--Datos:RutaBase={rutaCifrada}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
        ]);
        await aplicacion.StartAsync(ct);

        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();

            using var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, cert, _, errores) =>
                    cert is not null
                    && (errores & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None
                    && ValidarCadenaYPinning(cert, certCa, huellaSpkiSrv),
            };
            using var canal = GrpcChannel.ForAddress(direccion, new GrpcChannelOptions { HttpHandler = handler });
            var invocador = canal.CreateCallInvoker();

            var (tokenAdmin, sesionAdminId) = await IniciarSesionAsync(invocador, "admin.cajas", ContraseniaPrueba, ct);
            await ejecutar(invocador, tokenAdmin, sesionAdminId);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    private static async Task<(string TokenSesion, string SesionUsuarioId)> IniciarSesionAsync(
        CallInvoker invocador,
        string nombreUsuario,
        string contrasenia,
        CancellationToken ct)
    {
        var solicitud = MensajeContrato(
            "ControlAcceso.IniciarSesionSolicitud",
            ("comando_id", NuevoComandoId()),
            ("nombre_usuario", nombreUsuario),
            ("contrasenia", contrasenia),
            ("ip", "127.0.0.1"),
            ("dispositivo", "consola-admin"));
        var respuesta = await InvocarUnaryAsync(
            invocador,
            "IniciarSesion",
            solicitud,
            "ControlAcceso.IniciarSesionRespuesta",
            tokenSesion: null,
            ct);
        AssertExito(respuesta);
        var token = LeerTexto(respuesta, "token_sesion");
        var sesionId = LeerTexto(respuesta, "sesion_usuario_id");
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.False(string.IsNullOrWhiteSpace(sesionId));
        return (token, sesionId);
    }

    private static async Task<string> ConfigurarInstitucionBaseAsync(
        CallInvoker invocador,
        string tokenAdmin,
        CancellationToken ct)
    {
        var institucion = MensajeContrato(
            "ControlAcceso.InstitucionDatosContrato",
            ("ruc", "1190001233001"),
            ("denominacion", "Caja de Ahorro Productores de Loja"),
            ("tipo_entidad", TipoEntidadAhorro),
            ("resolucion_seps", "SEPS-ROEPS-2026-0148"),
            ("fecha_resolucion", "2026-01-15"),
            ("codigo_catastro", "CAT-LOJA-01"),
            ("codigo_uafe", "UAFE-LOJA-01"),
            ("fecha_ultima_actualizacion_uafe", "2026-02-01"),
            ("estado_juridico", EstadoJuridicoActiva),
            ("estado_regularizacion", EstadoRegularizacionRegularizada),
            ("fecha_limite_regularizacion", "2026-12-31"),
            ("seguro_depositos", false),
            ("telefono", "072570123"),
            ("correo_electronico", "gerencia@cajaloja.fin.ec"),
            ("regla_socio_garante", ReglaGaranteRechazarBaja),
            ("exige_aprobacion_asiento", true),
            ("exige_testigo_arqueo", true));
        var oficina = MensajeContrato(
            "ControlAcceso.OficinaDatosContrato",
            ("parroquia_id", "110150"),
            ("codigo_seps", "OF-LOJA-MATRIZ"),
            ("direccion", "Calle Bernardo Valdivieso 08-45 y José Antonio Eguiguren"),
            ("referencia", "A dos cuadras del Parque Central"),
            ("exhibe_autorizacion", true));
        var vinculo = MensajeContrato(
            "ControlAcceso.VinculoComunDatosContrato",
            ("tipo", TipoVinculoGremio),
            ("entidad_referencia", "Gremio Agrícola del Cantón Loja"),
            ("documento_legal", "ACTA-CONSTITUCION-001"),
            ("vigente_desde", "2026-01-20"));
        var solicitud = MensajeContrato(
            "ControlAcceso.ConfigurarInstitucionSolicitud",
            ("comando_id", NuevoComandoId()),
            ("institucion", institucion),
            ("oficina", oficina),
            ("vinculo_comun", vinculo));

        var respuesta = await InvocarUnaryAsync(
            invocador,
            "ConfigurarInstitucion",
            solicitud,
            "ControlAcceso.ConfigurarInstitucionRespuesta",
            tokenAdmin,
            ct);
        AssertExito(respuesta);
        var oficinaResp = LeerCampoOpcional(respuesta, "oficina");
        Assert.NotNull(oficinaResp);
        var oficinaId = LeerTexto(oficinaResp, "oficina_id");
        Assert.False(string.IsNullOrWhiteSpace(oficinaId));
        return oficinaId;
    }

    private static Task<IMessage> ConfigurarCajasAsync(
        CallInvoker invocador,
        IMessage solicitud,
        string? tokenSesion,
        CancellationToken ct) =>
        InvocarUnaryAsync(
            invocador,
            "ConfigurarCajasYTiposTransaccion",
            solicitud,
            "ControlAcceso.ConfigurarCajasYTiposTransaccionRespuesta",
            tokenSesion,
            ct);

    private static Task<IMessage> ListarCajasAsync(
        CallInvoker invocador,
        IMessage solicitud,
        string? tokenSesion,
        CancellationToken ct) =>
        InvocarUnaryAsync(
            invocador,
            "ListarCajasYTiposTransaccion",
            solicitud,
            "ControlAcceso.ListarCajasYTiposTransaccionRespuesta",
            tokenSesion,
            ct);

    private static IMessage CrearSolicitudConfigurar(
        IMessage comandoId,
        IReadOnlyList<IMessage> cajas,
        IReadOnlyList<IMessage> tiposTransaccion)
    {
        var solicitud = MensajeContrato(
            "ControlAcceso.ConfigurarCajasYTiposTransaccionSolicitud",
            ("comando_id", comandoId));
        AgregarLista(solicitud, "cajas", cajas);
        AgregarLista(solicitud, "tipos_transaccion", tiposTransaccion);
        return solicitud;
    }

    private static IMessage CrearCajaEntrada(
        string cajaId,
        string oficinaId,
        int tipo,
        long limiteEfectivoCentavos) =>
        MensajeContrato(
            "ControlAcceso.CajaEntradaContrato",
            ("caja_id", cajaId),
            ("oficina_id", oficinaId),
            ("tipo", tipo),
            ("limite_efectivo", DineroContrato(limiteEfectivoCentavos)));

    private static IMessage CrearTipoTransaccionEntrada(
        string tipoId,
        string codigo,
        int modulo,
        int naturaleza,
        bool afectaEfectivo,
        bool permitidaNorma,
        bool requiereDobleFirma,
        long montoDobleFirmaCentavos) =>
        MensajeContrato(
            "ControlAcceso.TipoTransaccionEntradaContrato",
            ("tipo_id", tipoId),
            ("codigo", codigo),
            ("modulo", modulo),
            ("naturaleza", naturaleza),
            ("afecta_efectivo", afectaEfectivo),
            ("permitida_norma", permitidaNorma),
            ("requiere_doble_firma", requiereDobleFirma),
            ("monto_doble_firma", DineroContrato(montoDobleFirmaCentavos)));

    private static IMessage DineroContrato(long centavos) =>
        MensajeContrato("Comun.Dinero", ("centavos", centavos));

    private static IMessage NuevoComandoId() =>
        MensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")));

    private static IMessage MensajeContrato(string tipoRelativo, params (string Campo, object Valor)[] campos)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static object LeerCampo(IMessage mensaje, string campo) =>
        mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static IMessage? LeerCampoOpcional(IMessage mensaje, string campo) =>
        LeerCampo(mensaje, campo) as IMessage;

    private static string LeerTexto(IMessage mensaje, string campo) =>
        (string)LeerCampo(mensaje, campo);

    private static bool LeerBool(IMessage mensaje, string campo) =>
        (bool)LeerCampo(mensaje, campo);

    private static int LeerInt(IMessage mensaje, string campo) =>
        Convert.ToInt32(LeerCampo(mensaje, campo), CultureInfo.InvariantCulture);

    private static long LeerCentavos(IMessage mensaje, string campo)
    {
        var dinero = LeerCampoOpcional(mensaje, campo);
        Assert.NotNull(dinero);
        return (long)LeerCampo(dinero, "centavos");
    }

    private static IMessage[] LeerLista(IMessage mensaje, string campo) =>
        ((IList)LeerCampo(mensaje, campo)).Cast<IMessage>().ToArray();

    private static void AgregarLista(IMessage mensaje, string campo, IReadOnlyList<IMessage> elementos)
    {
        var lista = (IList)LeerCampo(mensaje, campo);
        foreach (var elemento in elementos)
        {
            lista.Add(elemento);
        }
    }

    private static async Task<IMessage> InvocarUnaryAsync(
        CallInvoker invocador,
        string metodoNombre,
        IMessage solicitud,
        string tipoRespuestaRelativo,
        string? tokenSesion,
        CancellationToken ct)
    {
        var plantillaRespuesta = MensajeContrato(tipoRespuestaRelativo);
        var marshallerReq = Marshallers.Create<IMessage>(m => m.ToByteArray(), _ => throw new NotSupportedException());
        var marshallerResp = Marshallers.Create<IMessage>(_ => throw new NotSupportedException(), bytes => plantillaRespuesta.Descriptor.Parser.ParseFrom(bytes));
        var descriptorMetodo = new Method<IMessage, IMessage>(
            MethodType.Unary,
            ServicioNombreGrpc,
            metodoNombre,
            marshallerReq,
            marshallerResp);

        var headers = new Metadata();
        if (!string.IsNullOrWhiteSpace(tokenSesion))
        {
            headers.Add(SesionActual.EncabezadoSesion, tokenSesion);
        }

        using var llamada = invocador.AsyncUnaryCall(
            descriptorMetodo,
            host: null,
            new CallOptions(headers: headers, deadline: DateTime.UtcNow.AddSeconds(15), cancellationToken: ct),
            solicitud);

        return await llamada.ResponseAsync;
    }

    private static void AssertExito(IMessage respuesta)
    {
        var exito = LeerBool(respuesta, "exito");
        var error = LeerCampoOpcional(respuesta, "error");
        var mensaje = error is null ? string.Empty : LeerTexto(error, "mensaje");
        Assert.True(exito, mensaje);
    }

    private static void AssertErrorFuncional(IMessage respuesta, string? codigoEsperado = null)
    {
        Assert.False(LeerBool(respuesta, "exito"));
        var error = LeerCampoOpcional(respuesta, "error");
        Assert.NotNull(error);
        Assert.Equal(TipoErrorFuncional, LeerInt(error, "tipo"));
        var codigo = LeerTexto(error, "codigo");
        Assert.StartsWith("E-", codigo, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(LeerTexto(error, "mensaje")));
        if (codigoEsperado is not null)
        {
            Assert.Equal(codigoEsperado, codigo);
        }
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
        var req = new CertificateRequest("CN=SICAFIN CA Cajas", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(90));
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
            DateTimeOffset.UtcNow.AddDays(60),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

    private static string CalcularHuellaSpki(X509Certificate2 cert) =>
        Convert.ToHexStringLower(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo()));

    private static bool ValidarCadenaYPinning(X509Certificate2 cert, X509Certificate2 ca, string huellaEsperada)
    {
        using var cadena = new X509Chain();
        cadena.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        cadena.ChainPolicy.CustomTrustStore.Add(ca);
        cadena.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return cadena.Build(cert) && string.Equals(CalcularHuellaSpki(cert), huellaEsperada, StringComparison.OrdinalIgnoreCase);
    }
}
