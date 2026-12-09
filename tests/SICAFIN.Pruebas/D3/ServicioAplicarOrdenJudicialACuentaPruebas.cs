using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.D3;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D3;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-144")]
public sealed class ServicioAplicarOrdenJudicialACuentaPruebas : BaseDePrueba
{
    private static readonly Guid RolRepresentanteLegalId = Guid.Parse("4c87f77b-deed-55a2-ac01-f70f80e03581");
    private static readonly Guid PoliticaRetencionPlaId = Guid.Parse("f54e6ce5-69dd-5c12-a020-0f1a75f5e91e");
    private static readonly Guid TipoCapitalizacionSeedId = Guid.Parse("3a1d7d2a-3dda-5e6b-8272-dfc0c5c10c32");
    private static readonly Guid CuentaDebeSeedId = Guid.Parse("e8cbb0d6-5969-5ede-9fee-e2cac0bee255");
    private static readonly Guid CuentaHaberSeedId = Guid.Parse("27b70578-b359-529a-ba71-b7841e92c041");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-144/CA-1")]
    [Trait("Criterio", "SCRUM-144/CA-2")]
    [Trait("Criterio", "SCRUM-144/CA-4")]
    [Trait("Criterio", "SCRUM-144/CA-5")]
    public async Task AplicarYLevantarOrdenJudicial_RetencionInmovilizacionEIdempotencia_ActualizaSaldoYEstadoYCadenaIntegra()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var esc = PrepararEscenario(derivador, saldoCuenta1Centavos: 50_000L, estadoCuenta1: "ACTIVA", saldoCuenta2Centavos: 30_000L, estadoCuenta2: "INACTIVA");

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioOrdenJudicial(reloj);
        var sesion = await IniciarSesionAsync(servicioLogin, "rep.legal", "Clave!RepLegal#2026", ct);

        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var contenidoOficio = Encoding.UTF8.GetBytes("Oficio Judicial Nro. OJ-2026-001");
            var oficio = new OficioDigitalEntrada(
                "oficio-oj-001.pdf",
                "CONFIDENCIAL",
                contenidoOficio,
                PoliticaRetencionPlaId);

            // CA-1: Retención judicial sobre cuenta ACTIVA con oficio digital SHA-256.
            var cmdRetencion = new AplicarOrdenJudicialComando(
                Guid.CreateVersion7(),
                CuentaAhorroId: esc.Cuenta1Id,
                TipoMedida: "JUDICIAL",
                MontoCentavos: 20_000L,
                OrdenNumero: "OJ-2026-001",
                OrdenAutoridad: "Juez Unidad Judicial Civil de Quito",
                OrdenRecibidaEnUtc: AhoraBaseUtc.AddHours(-1),
                OficioDigital: oficio);

            var resRet = await servicio.AplicarOrdenParaServicio(cmdRetencion, ct);
            Assert.True(resRet.Exito);
            var blqRet = resRet.Datos!;
            Assert.Equal("JUDICIAL", blqRet.Tipo);
            Assert.Equal("VIGENTE", blqRet.Estado);
            Assert.Equal(20_000L, blqRet.ValorRetenidoCentavos);
            Assert.Equal("ACTIVA", blqRet.EstadoCuenta);
            Assert.Equal(20_000L, blqRet.SaldoBloqueadoCentavos);
            Assert.Equal(30_000L, blqRet.SaldoDisponibleCentavos);
            Assert.NotNull(blqRet.ArchivoOficioId);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(contenidoOficio)), blqRet.HuellaOficioSha256);

            // CA-4: Reenvío idempotente devuelve el mismo resultado y no duplica filas.
            var reenvio = await servicio.AplicarOrdenParaServicio(cmdRetencion, ct);
            Assert.True(reenvio.Exito);
            Assert.Equal(blqRet.BloqueoId, reenvio.Datos!.BloqueoId);
            Assert.Equal(1L, ContarFilas($"aho_bloqueo_ahorro WHERE cuenta_ahorro_id = '{esc.Cuenta1Id:D}'"));

            // CA-4: Mismo ComandoId con carga distinta provoca conflicto de idempotencia.
            var conflicto = await servicio.AplicarOrdenParaServicio(cmdRetencion with { OrdenNumero = "OJ-DISTINTO" }, ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

            // CA-1: Inmovilización total sobre cuenta INACTIVA -> pasa a BLOQUEADA.
            var resInm = await servicio.AplicarOrdenParaServicio(
                new AplicarOrdenJudicialComando(
                    Guid.CreateVersion7(),
                    CuentaAhorroId: esc.Cuenta2Id,
                    TipoMedida: "INMOVILIZAR_CUENTA",
                    MontoCentavos: null,
                    OrdenNumero: "OJ-2026-002",
                    OrdenAutoridad: "Juez Penal",
                    OrdenRecibidaEnUtc: AhoraBaseUtc),
                ct);
            Assert.True(resInm.Exito);
            Assert.Equal("BLOQUEADA", resInm.Datos!.EstadoCuenta);
            Assert.Equal("INMOVILIZACION_CUENTA", resInm.Datos.Modalidad);

            // CA-2: Levantar la retención judicial y levantar la inmovilización con nueva orden.
            var levRet = await servicio.LevantarOrdenParaServicio(
                new LevantarOrdenJudicialComando(Guid.CreateVersion7(), blqRet.BloqueoId, "LEV-2026-101"),
                ct);
            Assert.True(levRet.Exito);
            Assert.Equal("LIBERADO", levRet.Datos!.Estado);
            Assert.Equal("LEV-2026-101", levRet.Datos.LevantamientoNumero);
            Assert.Equal(50_000L, levRet.Datos.SaldoDisponibleCentavos);

            var levInm = await servicio.LevantarOrdenParaServicio(
                new LevantarOrdenJudicialComando(Guid.CreateVersion7(), resInm.Datos.BloqueoId, "LEV-2026-102"),
                ct);
            Assert.True(levInm.Exito);
            Assert.Equal("LIBERADO", levInm.Datos!.Estado);
            Assert.Equal("ACTIVA", levInm.Datos.EstadoCuenta);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-144/CA-3")]
    [Trait("Criterio", "SCRUM-144/CA-5")]
    public async Task AplicarOrdenJudicial_MontoSuperaDisponible_RegistraHastaDisponibleEInforma()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var esc = PrepararEscenario(derivador, saldoCuenta1Centavos: 25_000L, estadoCuenta1: "ACTIVA");

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioOrdenJudicial(reloj);
        var sesion = await IniciarSesionAsync(servicioLogin, "rep.legal", "Clave!RepLegal#2026", ct);

        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var res = await servicio.AplicarOrdenParaServicio(
                new AplicarOrdenJudicialComando(
                    Guid.CreateVersion7(),
                    CuentaAhorroId: esc.Cuenta1Id,
                    TipoMedida: "JUDICIAL",
                    MontoCentavos: 80_000L,
                    OrdenNumero: "OJ-2026-003",
                    OrdenAutoridad: "Juez Civil",
                    OrdenRecibidaEnUtc: AhoraBaseUtc),
                ct);

            Assert.True(res.Exito);
            var dto = res.Datos!;
            Assert.True(dto.LimitadoAlDisponible);
            Assert.Equal(80_000L, dto.MontoOrdenadoCentavos);
            Assert.Equal(25_000L, dto.ValorRetenidoCentavos);
            Assert.Equal(0L, dto.SaldoDisponibleCentavos);
            Assert.False(string.IsNullOrWhiteSpace(dto.AvisoSaldoDisponible));
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-144/CA-6")]
    [Trait("Criterio", "SCRUM-144/CA-7")]
    [Trait("Criterio", "SCRUM-144/CA-8")]
    [Trait("Criterio", "SCRUM-144/CA-5")]
    public async Task OrdenUafe_Plazos72Horas8DiasVencimientoYRatificacionJudicial_CumpleLeyDeLavado()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var esc = PrepararEscenario(derivador, saldoCuenta1Centavos: 100_000L, estadoCuenta1: "ACTIVA");

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioOrdenJudicial(reloj);
        var sesion = await IniciarSesionAsync(servicioLogin, "rep.legal", "Clave!RepLegal#2026", ct);

        Guid bloqueoId;
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // CA-6: Orden UAFE crea RETENCION_PLA solo por el monto indicado con vencimiento a 72 horas.
            var resUafe = await servicio.AplicarOrdenParaServicio(
                new AplicarOrdenJudicialComando(
                    Guid.CreateVersion7(),
                    CuentaAhorroId: esc.Cuenta1Id,
                    TipoMedida: "RETENCION_PLA",
                    MontoCentavos: 40_000L,
                    OrdenNumero: "UAFE-INM-2026-01",
                    OrdenAutoridad: "UAFE",
                    OrdenRecibidaEnUtc: AhoraBaseUtc),
                ct);

            Assert.True(resUafe.Exito);
            var dto = resUafe.Datos!;
            bloqueoId = dto.BloqueoId;
            Assert.Equal("RETENCION_PLA", dto.Tipo);
            Assert.Equal("UAFE", dto.OrdenAutoridad);
            Assert.Equal(40_000L, dto.ValorRetenidoCentavos);
            Assert.Equal(AhoraBaseUtc.AddHours(72), dto.VencimientoEjecucionUafeUtc);
            Assert.Equal(AhoraBaseUtc.AddDays(8), dto.VencimientoVigenciaUafeUtc);
            Assert.False(dto.VencidaSinRatificacion);

            // CA-7: Pasado PLAZO_VIGENCIA_INMOVILIZACION_UAFE (8 días) sin ratificación, avisa vencimiento pero NO levanta automáticamente.
            reloj.Advance(TimeSpan.FromDays(8) + TimeSpan.FromMinutes(1));
            var consultaVencida = await servicio.ConsultarBloqueosCuentaParaServicio(
                new ConsultarBloqueosCuentaConsulta(CuentaAhorroId: esc.Cuenta1Id),
                ct);
            Assert.True(consultaVencida.Exito);
            var itemVencido = Assert.Single(consultaVencida.Datos!.Bloqueos);
            Assert.Equal("VIGENTE", itemVencido.Estado);
            Assert.True(itemVencido.VencidaSinRatificacion);
            Assert.False(string.IsNullOrWhiteSpace(itemVencido.AvisoVencimiento));

            // CA-8: Juez ratifica y modifica el monto -> deja de avisar vencimiento.
            var resRat = await servicio.RatificarOrdenParaServicio(
                new RatificarOrdenUafeComando(
                    Guid.CreateVersion7(),
                    bloqueoId,
                    RatificacionNumero: "RAT-JUEZ-2026-99",
                    NuevoMontoCentavos: 55_000L),
                ct);

            Assert.True(resRat.Exito);
            var rat = resRat.Datos!;
            Assert.Equal("RAT-JUEZ-2026-99", rat.RatificacionNumero);
            Assert.Equal(55_000L, rat.ValorRetenidoCentavos);
            Assert.False(rat.VencidaSinRatificacion);
            Assert.Null(rat.AvisoVencimiento);
            Assert.Equal(45_000L, rat.SaldoDisponibleCentavos);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-144/CA-9")]
    [Trait("Criterio", "SCRUM-144/CA-5")]
    public async Task TrasladarFondosBce_OrdenJudicial_ContabilizaSdC1LiberaBloqueoYCalcula5DiasTermino()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var esc = PrepararEscenario(derivador, saldoCuenta1Centavos: 80_000L, estadoCuenta1: "ACTIVA");

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioOrdenJudicial(reloj);
        var sesion = await IniciarSesionAsync(servicioLogin, "rep.legal", "Clave!RepLegal#2026", ct);

        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var resUafe = await servicio.AplicarOrdenParaServicio(
                new AplicarOrdenJudicialComando(
                    Guid.CreateVersion7(),
                    CuentaAhorroId: esc.Cuenta1Id,
                    TipoMedida: "RETENCION_PLA",
                    MontoCentavos: 35_000L,
                    OrdenNumero: "UAFE-2026-77",
                    OrdenAutoridad: "UAFE",
                    OrdenRecibidaEnUtc: AhoraBaseUtc),
                ct);
            Assert.True(resUafe.Exito);

            var resRat = await servicio.RatificarOrdenParaServicio(
                new RatificarOrdenUafeComando(Guid.CreateVersion7(), resUafe.Datos!.BloqueoId, "RAT-2026-77"),
                ct);
            Assert.True(resRat.Exito);

            // CA-9: Traslado a cuenta única del BCE ordenado por juez (5 días término desde 2026-11-26 = 2026-12-03).
            var resTraslado = await servicio.TrasladarFondosParaServicio(
                new TrasladarFondosOrdenJudicialComando(
                    Guid.CreateVersion7(),
                    resUafe.Datos.BloqueoId,
                    OrdenNumero: "BCE-ORD-2026-88"),
                ct);

            Assert.True(resTraslado.Exito);
            var t = resTraslado.Datos!;
            Assert.Equal("LIBERADO", t.EstadoBloqueo);
            Assert.Equal("BCE-ORD-2026-88", t.LevantamientoNumero);
            Assert.Equal(35_000L, t.MontoTrasladadoCentavos);
            Assert.Equal(45_000L, t.SaldoContableResultanteCentavos);
            Assert.Equal(0L, t.SaldoBloqueadoResultanteCentavos);
            Assert.Equal(45_000L, t.SaldoDisponibleResultanteCentavos);
            Assert.Equal(5, t.PlazoDiasTerminoBce);
            Assert.Equal(new DateOnly(2026, 12, 3), t.FechaLimiteTransferenciaBce);
            Assert.Contains("BCE", t.AvisoPlazoTransferencia, StringComparison.Ordinal);

            // Validación del adaptador gRPC y registro DI en ModuloSocios (sin using SICAFIN.Contratos).
            var grpc = new SociosGrpc(
                CrearServicioConsentimientos(reloj),
                CrearServicioRegistrarPersona(reloj),
                servicioOrdenJudicial: servicio);
            var reqConsulta = CrearMensajeContrato("SICAFIN.Contratos.D3.ConsultarBloqueosCuentaSolicitud");
            FijarPropiedad(reqConsulta, "CuentaAhorroId", esc.Cuenta1Id.ToString("D"));
            var respGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.ConsultarBloqueosCuenta), reqConsulta, new ContextoLlamadaGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respGrpc, "Exito")!);
        }

        Assert.Equal(0L, ContarFilas("v_tes_no_contabilizadas"));
        Assert.Equal(0L, ContarFilas("v_aho_conciliacion_saldos"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-144/CA-8")]
    [Trait("Criterio", "SCRUM-144/CA-10")]
    public void ReglasDominioYBase_RechazanOrdenIncompletaRatificacionNoPlaYDatosEnCredito()
    {
        // Pruebas de dominio puras (sin base)
        var cuentaId = Guid.CreateVersion7();
        Assert.True(BloqueoAhorro.CrearOrdenJudicial(
            Guid.CreateVersion7(), cuentaId, Dinero.DeCentavos(1000), FechaOperativaSemilla,
            "", "Juez", AhoraBaseUtc).EsFallo);

        Assert.True(BloqueoAhorro.CrearRetencionUafe(
            Guid.CreateVersion7(), cuentaId, Dinero.DeCentavos(1000), FechaOperativaSemilla,
            "UAFE-1", "OTRA_AUTORIDAD", AhoraBaseUtc).EsFallo);

        var judicial = BloqueoAhorro.CrearOrdenJudicial(
            Guid.CreateVersion7(), cuentaId, Dinero.DeCentavos(1000), FechaOperativaSemilla,
            "OJ-1", "Juez Civil", AhoraBaseUtc).Valor;
        Assert.True(judicial.RatificarOModificar("RAT-1").EsFallo);
        Assert.True(judicial.Liberar(null, FechaOperativaSemilla).EsFallo);

        Assert.True(BloqueoAhorro.CrearBloqueoCredito(
            Guid.CreateVersion7(), cuentaId, TipoBloqueoAhorro.Garante, null, Dinero.DeCentavos(1000), FechaOperativaSemilla,
            ordenNumero: "OJ-PROHIBIDO").EsFallo);

        // Pruebas de restricciones CHECK reales en SQLite (CA-8, CA-10)
        var derivador = new DerivadorClaves();
        var esc = PrepararEscenario(derivador, saldoCuenta1Centavos: 10_000L, estadoCuenta1: "ACTIVA");
        var traductor = new TraductorErrores();

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        // CA-10: JUDICIAL sin orden_numero/autoridad/recibida -> E-DAT-VALIDACION
        var ex1 = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO aho_bloqueo_ahorro (bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, estado)
            VALUES (@id, @cta, 'JUDICIAL', 1000, '2026-11-26', 'VIGENTE');
            """,
            new { id = Guid.CreateVersion7().ToString("D"), cta = esc.Cuenta1Id.ToString("D") }));
        Assert.Equal(CodigosError.PersistenciaValidacion, traductor.Traducir(ex1).Codigo);

        // CA-8: ratificacion_numero en bloqueo JUDICIAL (no RETENCION_PLA) -> E-DAT-VALIDACION
        var ex2 = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO aho_bloqueo_ahorro (
                bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, estado,
                orden_numero, orden_autoridad, orden_recibida_en, ratificacion_numero
            ) VALUES (
                @id, @cta, 'JUDICIAL', 1000, '2026-11-26', 'VIGENTE',
                'OJ-1', 'Juez', '2026-11-26T16:00:00.000Z', 'RAT-INVALIDA'
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), cta = esc.Cuenta1Id.ToString("D") }));
        Assert.Equal(CodigosError.PersistenciaValidacion, traductor.Traducir(ex2).Codigo);

        // CA-10: liberación JUDICIAL sin levantamiento_numero -> E-DAT-VALIDACION
        var ex3 = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO aho_bloqueo_ahorro (
                bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, hasta, estado,
                orden_numero, orden_autoridad, orden_recibida_en, levantamiento_numero
            ) VALUES (
                @id, @cta, 'JUDICIAL', 1000, '2026-11-26', '2026-11-26', 'LIBERADO',
                'OJ-2', 'Juez', '2026-11-26T16:00:00.000Z', NULL
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), cta = esc.Cuenta1Id.ToString("D") }));
        Assert.Equal(CodigosError.PersistenciaValidacion, traductor.Traducir(ex3).Codigo);

        // CA-10: datos de orden en bloqueo GARANTE o ENCAJE_CREDITO -> E-DAT-VALIDACION
        var ex4 = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO aho_bloqueo_ahorro (
                bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, estado, orden_numero
            ) VALUES (
                @id, @cta, 'GARANTE', 1000, '2026-11-26', 'VIGENTE', 'OJ-PROHIBIDO'
            );
            """,
            new { id = Guid.CreateVersion7().ToString("D"), cta = esc.Cuenta1Id.ToString("D") }));
        Assert.Equal(CodigosError.PersistenciaValidacion, traductor.Traducir(ex4).Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-144/CA-1")]
    public async Task ModuloSocios_RegistraDependenciasEnContenedorDI()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IHostEnvironment>(new EntornoDesarrolloPrueba());
        RegistroServicios.Registrar(servicios, configuracion);
        servicios.AddSingleton(CrearFabrica());
        await using var sp = servicios.BuildServiceProvider();
        using var scope = sp.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IBloqueoAhorroRepositorio>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ServicioAplicarOrdenJudicialACuenta>());
        VerificarCadenaBitacoraIntegra();
    }

    private EscenarioOrdenJudicial PrepararEscenario(
        DerivadorClaves derivador,
        long saldoCuenta1Centavos,
        string estadoCuenta1,
        long saldoCuenta2Centavos = 0L,
        string estadoCuenta2 = "ACTIVA")
    {
        var hashClave = derivador.Derivar("Clave!RepLegal#2026");
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaRepId = Guid.CreateVersion7();
        var usuarioRepId = Guid.CreateVersion7();
        var sesionSeedId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @perRepId, 'N', 'C', '0901020395', 'Representante', 'Legal',
                '1980-03-15', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 200000, 0, '2026-01-01T10:00:00.000Z'
            );

            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @repId, @perRepId, 'rep.legal', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@repId, @rolRepId, '2026-01-01', NULL, @sistemaId);

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolRepId, @permiso, 0);

            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionSeedId, @repId, '2026-11-26T09:59:00.000Z', NULL,
                '127.0.0.1', 'SemillaPrueba', 'EXITO', @huellaSeed
            );
            """,
            new
            {
                perRepId = personaRepId.ToString("D"),
                repId = usuarioRepId.ToString("D"),
                hashClave,
                rolRepId = RolRepresentanteLegalId.ToString("D"),
                sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                permiso = ServicioAplicarOrdenJudicialACuenta.PermisoAplicarOrdenJudicial,
                sesionSeedId = sesionSeedId.ToString("D"),
                huellaSeed = Convert.ToHexStringLower(SHA256.HashData(sesionSeedId.ToByteArray())),
            },
            tx);

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, 2026, 'ABIERTO');

            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');
            """,
            new { ejercicioId = ejercicioId.ToString("D"), periodoId = periodoId.ToString("D") },
            tx);

        var productoId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var componenteId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, evaluacion_riesgo_id, vigente_desde
            ) VALUES (
                @productoId, 'AHORRO', 'AHO-VISTA', 'Ahorro a la Vista', 'ACTIVO', 0, @evaluacionId, '2026-01-01'
            );

            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha
            ) VALUES (
                @evaluacionId, @productoId, 'Riesgo operativo básico', 'BAJO', 'Control general', '2026-01-01'
            );

            INSERT INTO aho_componente_ahorro (
                componente_id, producto_id, codigo, activo, retirable, saldo_minimo
            ) VALUES (
                @componenteId, @productoId, 'VISTA', 1, 1, 0
            );
            """,
            new
            {
                productoId = productoId.ToString("D"),
                evaluacionId = evaluacionId.ToString("D"),
                componenteId = componenteId.ToString("D"),
            },
            tx);

        var cuenta1Id = SembrarSocioYCuenta(cn, tx, periodoId, componenteId, usuarioRepId, sesionSeedId, "0901020301", "SOC-000001", "AHO-000001", saldoCuenta1Centavos, estadoCuenta1);
        var cuenta2Id = SembrarSocioYCuenta(cn, tx, periodoId, componenteId, usuarioRepId, sesionSeedId, "0901020302", "SOC-000002", "AHO-000002", saldoCuenta2Centavos, estadoCuenta2);

        cn.Execute(
            "UPDATE aud_sesion_usuario SET fin = '2026-11-26T10:01:00.000Z' WHERE sesion_usuario_id = @sesionSeedId;",
            new { sesionSeedId = sesionSeedId.ToString("D") },
            tx);

        tx.Commit();
        return new EscenarioOrdenJudicial(cuenta1Id, cuenta2Id);
    }

    private Guid SembrarSocioYCuenta(
        SqliteConnection cn,
        SqliteTransaction tx,
        Guid periodoId,
        Guid componenteId,
        Guid actorId,
        Guid sesionSeedId,
        string identificacion,
        string numeroSocio,
        string numeroCuenta,
        long saldoCentavos,
        string estadoCuenta)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Socio', 'Titular',
                '1990-05-14', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-20T10:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2026-11-20', 'ACTIVO', 0);

            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
                fecha_apertura, saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
            ) VALUES (
                @cuentaId, @socioId, @numeroCuenta, 'V', 'DA',
                '2026-11-20', @saldoCentavos, 0, 0, 0, @estadoCuenta
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                socioId = socioId.ToString("D"),
                identificacion,
                numeroSocio,
                cuentaId = cuentaId.ToString("D"),
                numeroCuenta,
                saldoCentavos,
                estadoCuenta,
            },
            tx);

        if (saldoCentavos > 0)
        {
            var asientoId = Guid.CreateVersion7();
            var txId = Guid.CreateVersion7();
            var movId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, periodo_contable_id, numero, tipo, origen, fecha, glosa, estado,
                    total_debe, total_haber, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asientoId, @periodoId, @numAsiento, 'DIARIO', 'AUTOMATICO', '2026-11-26', 'Saldo inicial prueba', 'BORRADOR',
                    @monto, @monto, @sistema, NULL, @hashAsiento
                );
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
                VALUES (@det1, @asientoId, @debe, @monto, 0),
                       (@det2, @asientoId, @haber, 0, @monto);
                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @sistema
                WHERE asiento_id = @asientoId;
                """,
                new
                {
                    asientoId = asientoId.ToString("D"),
                    periodoId = periodoId.ToString("D"),
                    numAsiento = $"ASI-{numeroCuenta}",
                    monto = saldoCentavos,
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                    hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                    det1 = Guid.CreateVersion7().ToString("D"),
                    det2 = Guid.CreateVersion7().ToString("D"),
                    debe = CuentaDebeSeedId.ToString("D"),
                    haber = CuentaHaberSeedId.ToString("D"),
                },
                tx);

            SesionDePrueba = sesionSeedId;
            cn.Execute(
                """
                INSERT INTO tes_transaccion (
                    transaccion_id, tipo_id, asiento_id, comprobante, valor, fecha_contable,
                    fecha_hora_real, estado, socio_id, registrado_por, hash_registro
                ) VALUES (
                    @txId, @tipoCap, @asientoId, @comprobante, @monto, '2026-11-26',
                    '2026-11-26T10:00:00.000Z', 'V', @socioId, @actorId, @hashTx
                );
                INSERT INTO aho_movimiento_ahorro (
                    movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id, naturaleza,
                    valor, saldo_resultante, fecha_valor, secuencia_movimiento
                ) VALUES (
                    @movId, @txId, @cuentaId, @componenteId, 'C',
                    @monto, @monto, '2026-11-26', 1
                );
                INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo)
                VALUES (@cuentaId, @componenteId, @monto);
                """,
                new
                {
                    txId = txId.ToString("D"),
                    tipoCap = TipoCapitalizacionSeedId.ToString("D"),
                    asientoId = asientoId.ToString("D"),
                    comprobante = $"CMP-{numeroCuenta}",
                    monto = saldoCentavos,
                    socioId = socioId.ToString("D"),
                    actorId = actorId.ToString("D"),
                    hashTx = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
                    movId = movId.ToString("D"),
                    cuentaId = cuentaId.ToString("D"),
                    componenteId = componenteId.ToString("D"),
                },
                tx);
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        }
        else
        {
            cn.Execute(
                "INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo) VALUES (@cuentaId, @componenteId, 0);",
                new { cuentaId = cuentaId.ToString("D"), componenteId = componenteId.ToString("D") },
                tx);
        }

        return cuentaId;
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

    private ServicioAplicarOrdenJudicialACuenta CrearServicioOrdenJudicial(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        return new ServicioAplicarOrdenJudicialACuenta(
            new EjecutorComandoIdempotente(uow, traductor),
            uow,
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultas),
            new SocioRepositorio(),
            new CuentaAhorroRepositorio(),
            new BloqueoAhorroRepositorio(),
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos")),
            new ParametrosVigentes(consultas),
            contabilizar,
            traductor,
            reloj);
    }

    private ServicioRegistrarPersona CrearServicioRegistrarPersona(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarPersona(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            new ArchivoDigitalRepositorio(),
            consentimientos,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            null);
    }

    private ServicioRegistrarConsentimientoDeDatos CrearServicioConsentimientos(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarConsentimientoDeDatos(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            consentimientos,
            new ArchivoDigitalRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            null);
    }

    private long ContarFilas(string expresion)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>($"SELECT COUNT(*) FROM {expresion};");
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
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Estacion-Gerencia"),
            ct);
        Assert.True(login.EsExito);
        return login.Valor;
    }

    private sealed record EscenarioOrdenJudicial(Guid Cuenta1Id, Guid Cuenta2Id);

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.d3.v1.ServicioSocios/ConsultarBloqueosCuenta";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:5001";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new(null, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private static readonly Assembly EnsambladoContratos = Assembly.Load("SICAFIN.Contratos");

    private static object CrearMensajeContrato(string nombreCompleto)
    {
        var tipo = EnsambladoContratos.GetType(nombreCompleto, throwOnError: true)!;
        return Activator.CreateInstance(tipo)!;
    }

    private static void FijarPropiedad(object instancia, string propiedad, object? valor) =>
        instancia.GetType().GetProperty(propiedad)!.SetValue(instancia, valor);

    private static object? ObtenerPropiedad(object instancia, string propiedad) =>
        instancia.GetType().GetProperty(propiedad)!.GetValue(instancia);

    private static async Task<object> InvocarGrpcAsync(
        SociosGrpc grpc,
        string nombreMetodo,
        object solicitud,
        ServerCallContext contexto)
    {
        var metodo = typeof(SociosGrpc).GetMethod(nombreMetodo)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return await tarea;
    }

    private sealed class EntornoDesarrolloPrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SICAFIN.Pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
