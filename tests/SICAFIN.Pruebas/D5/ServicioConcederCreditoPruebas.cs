using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D5;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D5;

[Trait("Historia", "SCRUM-72")]
public sealed class ServicioConcederCreditoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static int _secuenciaIdentificacion;

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-1")]
    [Trait("Criterio", "SCRUM-72/CA-10")]
    public async Task FlujoPrincipal_SolicitudAprobada_ConcedeCreditoConTablaPagareEnCustodiaYBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = new ConcederCreditoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            "FRANCES",
            "PAG-2026-0001",
            "Bóveda Gerencia Crédito",
            escenario.ParroquiaId,
            Garantes: [new GaranteCreditoEntrada(escenario.SocioGaranteId, 500_000L)]);

        var respuesta = await servicio.ConcederParaServicio(comando, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);

        var dto = Assert.IsType<CreditoConcedidoDto>(respuesta.Datos);
        Assert.Equal("CONCEDIDO", dto.Estado);
        Assert.Equal("POR_VENCER", dto.EstadoCartera);
        Assert.Equal(12, dto.NumeroCuotas);
        Assert.Equal(12, dto.TablaAmortizacion.Count);
        Assert.Equal("PAGARE", dto.TipoTitulo);
        Assert.Equal("PAG-2026-0001", dto.NumeroPagare);
        Assert.Equal("Bóveda Gerencia Crédito", dto.CustodioPagare);
        Assert.Single(dto.Garantes);
        Assert.Contains("TIE", dto.CondicionesSocio, StringComparison.Ordinal);

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string Estado, string? FechaDesembolso, long? TasaMaxAplicada, long SaldoCapital)>(
            """
            SELECT estado AS Estado,
                   fecha_desembolso AS FechaDesembolso,
                   tasa_maxima_aplicada AS TasaMaxAplicada,
                   saldo_capital AS SaldoCapital
            FROM cre_credito
            WHERE credito_id = @id;
            """,
            new { id = dto.CreditoId.ToString("D") });

        Assert.Equal("CONCEDIDO", fila.Estado);
        Assert.Null(fila.FechaDesembolso);
        Assert.Null(fila.TasaMaxAplicada);
        Assert.Equal(0L, fila.SaldoCapital);

        Assert.Equal(12L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_cuota_credito WHERE credito_id = @id AND estado = 'PENDIENTE';",
            new { id = dto.CreditoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_titulo_credito WHERE credito_id = @id AND tipo = 'PAGARE' AND fecha_devolucion IS NULL;",
            new { id = dto.CreditoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_garante_credito WHERE credito_id = @id AND socio_garante_id = @garante;",
            new { id = dto.CreditoId.ToString("D"), garante = escenario.SocioGaranteId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-1")]
    public async Task SolicitudNoAprobada_RechazaConcesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(estadoSolicitud: "EN_ANALISIS");
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var respuesta = await servicio.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                escenario.SolicitudId,
                "FRANCES",
                "PAG-2026-0002",
                "Custodio",
                escenario.ParroquiaId),
            ct);

        VerificarRechazo(respuesta, "E-CRE-SOLICITUD-ESTADO");
    }

    [Fact]
    [Trait("Categoria", "Dominio")]
    [Trait("Criterio", "SCRUM-72/CA-3")]
    [Trait("Criterio", "SCRUM-72/CA-6")]
    [Trait("Criterio", "SCRUM-72/CA-7")]
    public void MetodoFrances_EjemploSac2020_GeneraCuotaExactaCierraSaldoEnCeroYTieExacta()
    {
        var metodo = new MetodoAmortizacionFrances();
        var tablaRes = metodo.GenerarTabla(
            Guid.CreateVersion7(),
            Dinero.DeDolares(10_000m),
            12,
            Tasa.DePorcentaje(15m),
            360,
            FechaOperativaSemilla);

        Assert.True(tablaRes.EsExito);
        var tabla = tablaRes.Valor;

        Assert.Equal(12, tabla.Cuotas.Count);
        Assert.Equal(90_258L, tabla.Cuotas[0].TotalCuota.Centavos);
        Assert.Equal(1_000_000L, tabla.Cuotas.Sum(static c => c.Capital.Centavos));
        Assert.Equal(0L, tabla.Cuotas[^1].SaldoCapitalDespues.Centavos);

        var tiePorcentaje = Math.Round(tabla.TasaEfectivaAnual.APorcentaje(), 2, MidpointRounding.AwayFromZero);
        Assert.Equal(16.08m, tiePorcentaje);
    }

    [Fact]
    [Trait("Categoria", "Dominio")]
    [Trait("Criterio", "SCRUM-72/CA-4")]
    [Trait("Criterio", "SCRUM-72/CA-6")]
    public void MetodoAleman_EjemploSac2020_GeneraCapitalFijoYRechazaFlat()
    {
        var metodo = new MetodoAmortizacionAleman();
        var tablaRes = metodo.GenerarTabla(
            Guid.CreateVersion7(),
            Dinero.DeDolares(10_000m),
            12,
            Tasa.DePorcentaje(15m),
            360,
            FechaOperativaSemilla);

        Assert.True(tablaRes.EsExito);
        var tabla = tablaRes.Valor;

        Assert.Equal(83_333L, tabla.Cuotas[0].Capital.Centavos);
        Assert.Equal(12_500L, tabla.Cuotas[0].Interes.Centavos);
        Assert.Equal(95_833L, tabla.Cuotas[0].TotalCuota.Centavos);
        Assert.Equal(1_000_000L, tabla.Cuotas.Sum(static c => c.Capital.Centavos));
        Assert.Equal(0L, tabla.Cuotas[^1].SaldoCapitalDespues.Centavos);

        var rechazoFlat = FabricaMetodoAmortizacion.ParsearMetodo("FLAT");
        Assert.True(rechazoFlat.EsFallo);
        Assert.Equal("E-CRE-METODO-INVALIDO", rechazoFlat.Error.Codigo);
    }

    [Fact]
    [Trait("Categoria", "Dominio")]
    [Trait("Criterio", "SCRUM-72/CA-5")]
    public void PrimerPeriodoIrregular45Dias_CalculaInteresExactoPorDiasReales()
    {
        var metodo = new MetodoAmortizacionAleman();
        var tablaRes = metodo.GenerarTabla(
            Guid.CreateVersion7(),
            Dinero.DeDolares(10_000m),
            12,
            Tasa.DePorcentaje(15m),
            360,
            FechaOperativaSemilla,
            FechaOperativaSemilla.AddDays(45));

        Assert.True(tablaRes.EsExito);
        var tabla = tablaRes.Valor;

        Assert.Equal(45, tabla.Cuotas[0].DiasPeriodo);
        Assert.Equal(18_750L, tabla.Cuotas[0].Interes.Centavos);
        Assert.Equal(1_000_000L, tabla.Cuotas.Sum(static c => c.Capital.Centavos));
        Assert.Equal(0L, tabla.Cuotas[^1].SaldoCapitalDespues.Centavos);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-2")]
    [Trait("Criterio", "SCRUM-72/CA-7")]
    public async Task RetencionEncajeOCargos_IncrementaTieYRechazaSiSuperaMaximaDelSegmento()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(
            tasaNominalProducto: 150_000L,
            pctEncajeProducto: 50_000L,
            tasaMaximaSegmentoPersonalizada: 170_000L);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // Con 5 % de encaje y 15 % nominal, la TIE sube por encima de 17,00 % -> debe rechazar.
        var rechazo = await servicio.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                escenario.SolicitudId,
                "FRANCES",
                "PAG-2026-TIE-FAIL",
                "Custodio",
                escenario.ParroquiaId),
            ct);

        VerificarRechazo(rechazo, "E-CRE-TASA-SUPERA-MAXIMA");

        // Con un cargo inicial moderado dentro del techo del segmento Consumo semilla (1677 % en semilla o 25 % custom):
        var escenarioOk = PrepararEscenario(
            tasaNominalProducto: 150_000L,
            pctEncajeProducto: 0L,
            tasaMaximaSegmentoPersonalizada: 250_000L);

        using var sesionOk = Establecer(escenarioOk.OficialCredito);
        var conCargo = await servicio.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                escenarioOk.SolicitudId,
                "FRANCES",
                "PAG-2026-TIE-OK",
                "Custodio",
                escenarioOk.ParroquiaId,
                CargosInicialesCentavos: 20_000L),
            ct);

        Assert.True(conCargo.Exito, conCargo.Error?.Mensaje);
        var dto = conCargo.Datos!;
        Assert.True(dto.TasaEfectivaAnualMillonesimas > 160_754L);
        Assert.Equal(980_000L, dto.FlujoNetoEntregadoCentavos);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-8")]
    public void RechazoDisparadorBase_TraduceACodigoFuncionalSinTextoSql()
    {
        var escenario = PrepararEscenario();
        var traductor = new TraductorErrores();
        using var cn = AbrirConexion();

        var exSolicitudInmutable = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cre_solicitud_credito SET monto = monto + 100 WHERE solicitud_id = @id;",
                new { id = escenario.SolicitudId.ToString("D") }));

        var errorInmutable = traductor.Traducir(exSolicitudInmutable);
        Assert.Equal(TipoError.Funcional, errorInmutable.Tipo);
        Assert.Equal(CodigosError.Dat002, errorInmutable.Codigo);
        Assert.DoesNotContain("UPDATE", errorInmutable.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SQLite", errorInmutable.Mensaje, StringComparison.OrdinalIgnoreCase);

        var exTasaDesembolso = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO cre_credito (
                    credito_id, numero_operacion, solicitud_id, socio_id, producto_id,
                    monto, numero_cuotas, periodicidad_pago, tipo_origen, financiamiento_id,
                    origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
                    destino_financiero, actividad_destino, parroquia_destino_id,
                    causal_vinculacion, clase_garantia, fecha_concesion, fecha_vencimiento,
                    tasa_nominal_anual, tasa_efectiva_anual, fecha_desembolso, tasa_maxima_aplicada,
                    estado_cartera, estado
                ) VALUES (
                    @creditoId, 'OP-DISPARADOR-01', @solicitudId, @socioId, @productoId,
                    1000000, 12, 'MENSUAL', 'NUEVA', NULL,
                    'PROPIO', 'CREDITO', 'NA',
                    'CONSUMO', 'COMERCIO', @parroquiaId,
                    NULL, 'GQ', '2026-11-26', '2027-11-26',
                    150000, 99999999, '2026-11-26', 16770000,
                    'POR_VENCER', 'VIGENTE'
                );
                """,
                new
                {
                    creditoId = Guid.CreateVersion7().ToString("D"),
                    solicitudId = escenario.SolicitudId.ToString("D"),
                    socioId = escenario.SocioId.ToString("D"),
                    productoId = escenario.ProductoId.ToString("D"),
                    parroquiaId = escenario.ParroquiaId,
                }));

        var errorTasa = traductor.Traducir(exTasaDesembolso);
        Assert.Equal(TipoError.Funcional, errorTasa.Tipo);
        Assert.Equal(CodigosError.Cre002, errorTasa.Codigo);
        Assert.DoesNotContain("INSERT", errorTasa.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SQLite", errorTasa.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-9")]
    public async Task ComandoRepetido_MismoIdentificador_EsIdempotenteYConflictoRechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comandoId = Guid.CreateVersion7();
        var comando = new ConcederCreditoComando(
            comandoId,
            escenario.SolicitudId,
            "FRANCES",
            "PAG-2026-IDEM",
            "Custodio",
            escenario.ParroquiaId);

        var primera = await servicio.ConcederParaServicio(comando, ct);
        Assert.True(primera.Exito, primera.Error?.Mensaje);

        var segunda = await servicio.ConcederParaServicio(comando, ct);
        Assert.True(segunda.Exito, segunda.Error?.Mensaje);
        Assert.Equal(primera.Datos!.CreditoId, segunda.Datos!.CreditoId);

        var conflicto = await servicio.ConcederParaServicio(
            comando with { MetodoAmortizacion = "ALEMAN" },
            ct);
        VerificarRechazo(conflicto, "E-COM-IDEMPOTENCIA-CONFLICTO");

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_credito WHERE solicitud_id = @id;",
            new { id = escenario.SolicitudId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-11")]
    public async Task CambioBaseDiasAnioEnParametroNormativo_ModificaTablaSinTocarCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario360 = PrepararEscenario();
        var servicio = CrearServicio();
        using var sesion360 = Establecer(escenario360.OficialCredito);

        var resp360 = await servicio.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                escenario360.SolicitudId,
                "ALEMAN",
                "PAG-360",
                "Custodio",
                escenario360.ParroquiaId),
            ct);
        Assert.True(resp360.Exito, resp360.Error?.Mensaje);
        Assert.Equal(360, resp360.Datos!.BaseDiasAnio);
        Assert.Equal(12_500L, resp360.Datos.TablaAmortizacion[0].InteresCentavos);

        // Versionar BASE_DIAS_ANIO = 365 cerrando vigente_hasta e insertando nueva versión vigente.
        using (var cn = AbrirConexion())
        using (var tx = cn.BeginTransaction(deferred: false))
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo = 'BASE_DIAS_ANIO' AND vigente_hasta IS NULL;

                INSERT INTO reg_parametro_normativo (
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
                ) VALUES (
                    @parametroId,
                    (SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'BASE_DIAS_ANIO' LIMIT 1),
                    'BASE_DIAS_ANIO',
                    365,
                    'DIAS',
                    '2026-11-26',
                    NULL,
                    '2026-11-26T00:00:00.000Z'
                );
                """,
                new { parametroId = Guid.CreateVersion7().ToString("D") },
                tx);
            tx.Commit();
        }

        var escenario365 = PrepararEscenario();
        using var sesion365 = Establecer(escenario365.OficialCredito);
        var resp365 = await servicio.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                escenario365.SolicitudId,
                "ALEMAN",
                "PAG-365",
                "Custodio",
                escenario365.ParroquiaId),
            ct);

        Assert.True(resp365.Exito, resp365.Error?.Mensaje);
        Assert.Equal(365, resp365.Datos!.BaseDiasAnio);
        // 1_000_000 * 0.15 * 30 / 365 = 12_328.767... -> 12_329 centavos.
        Assert.Equal(12_329L, resp365.Datos.TablaAmortizacion[0].InteresCentavos);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-72/CA-1")]
    public async Task ModuloCredito_RegistraServicioYRechazaAuditor()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();

        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();

        servicios.AddSingleton<IConfiguration>(config);
        servicios.AddSingleton(TimeProvider.System);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        servicios.AddSingleton(fabrica);
        servicios.AddSingleton<ConsultaSql>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        servicios.AddSingleton<ITraductorErrores, TraductorErrores>();
        servicios.AddSingleton<ISesion, SesionActual>();
        new ModuloCredito().RegistrarServicios(servicios, config);

        using var provider = servicios.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioConcederCredito>();

        using var sesion = Establecer(escenario.Auditor);
        var rechazo = await servicio.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                escenario.SolicitudId,
                "FRANCES",
                "PAG-AUD",
                "Custodio",
                escenario.ParroquiaId),
            ct);

        VerificarRechazo(rechazo, "E-SEG-AUDITOR-SOLO-LECTURA");
    }

    private ServicioConcederCredito CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);

        return new ServicioConcederCredito(
            ejecutor,
            new SolicitudCreditoRepositorio(),
            new CreditoRepositorio(),
            new ProductoCreditoRepositorio(),
            new SegmentoCreditoRepositorio(consultas),
            new ManualCreditoRepositorio(),
            new ParametrosVigentes(consultas),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private EscenarioD55 PrepararEscenario(
        string estadoSolicitud = "APROBADA",
        long tasaNominalProducto = 150_000L,
        long pctEncajeProducto = 0L,
        long? tasaMaximaSegmentoPersonalizada = null)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var seq = Interlocked.Increment(ref _secuenciaIdentificacion);
        var sufijo = $"{seq:D4}{Guid.CreateVersion7().ToString("N")[^6..]}";
        var oficial = SembrarUsuario(cn, tx, $"oficial.{sufijo}", $"176{seq:D7}", IdRolOficialCredito, "OFICIAL_CREDITO");
        var auditor = SembrarUsuario(cn, tx, $"auditor.{sufijo}", $"177{seq:D7}", IdRolAuditor, "AUDITOR");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new
            {
                rol = IdRolOficialCredito.ToString("D"),
                permiso = ServicioConcederCredito.PermisoConcederCredito,
            },
            tx);

        var parroquiaId = $"PAR-{sufijo}";
        var cantonId = $"CAN-{sufijo}";
        var provinciaId = $"PRV-{sufijo}";
        var organoDirectivoId = Guid.CreateVersion7();
        var sesionDirectivoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var segmentoId = tasaMaximaSegmentoPersonalizada.HasValue ? Guid.CreateVersion7() : IdSegmentoConsumo;
        var productoId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var personaGaranteId = Guid.CreateVersion7();
        var socioGaranteId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO reg_provincia (provincia_id, nombre) VALUES (@provinciaId, 'Pichincha');
            INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES (@cantonId, @provinciaId, 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@parroquiaId, @cantonId, 'Centro', 'URBANA');

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoDirectivoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionDirectivoId, @organoDirectivoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionDirectivoId, @numeroResolucion, 'CREDITO', 'Aprobación D5.5', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            SELECT @manualId, 'CREDITO'
            WHERE NOT EXISTS (SELECT 1 FROM pla_manual_interno WHERE tipo = 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (
                @versionManualId,
                (SELECT manual_id FROM pla_manual_interno WHERE tipo = 'CREDITO' LIMIT 1),
                COALESCE((SELECT MAX(version) + 1 FROM pla_version_manual), 1),
                @resolucionId,
                '2026-01-05'
            );
            """,
            new
            {
                provinciaId,
                cantonId,
                parroquiaId,
                organoDirectivoId = organoDirectivoId.ToString("D"),
                sesionDirectivoId = sesionDirectivoId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numeroResolucion = $"RES-D55-{sufijo}",
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
            },
            tx);

        if (tasaMaximaSegmentoPersonalizada is { } tasaMax)
        {
            cn.Execute(
                """
                INSERT INTO cre_segmento_credito (segmento_id, codigo, nombre)
                VALUES (@segmentoId, @codigoSeg, 'Segmento Prueba D55');

                INSERT INTO cre_tasa_maxima (tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, registrado_en)
                VALUES (
                    @tasaMaximaId,
                    @segmentoId,
                    (SELECT norma_id FROM reg_norma LIMIT 1),
                    @tasaMax,
                    '2026-01-01',
                    '2026-01-01T00:00:00.000Z'
                );
                """,
                new
                {
                    segmentoId = segmentoId.ToString("D"),
                    codigoSeg = $"SEG-{sufijo}",
                    tasaMaximaId = Guid.CreateVersion7().ToString("D"),
                    tasaMax,
                },
                tx);
        }

        var evaluacionRiesgoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoId, 'CREDITO', @codigoProducto, 'Crédito Consumo D55', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');

            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evaluacionRiesgoId, @productoId, 'Riesgo crediticio', 'MEDIO', 'Validación capacidad de pago', @resolucionId, '2026-01-05');

            UPDATE cmp_producto_financiero
            SET estado = 'ACTIVO',
                evaluacion_riesgo_id = @evaluacionRiesgoId
            WHERE producto_id = @productoId;

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoId, @segmentoId, 'Crédito Consumo D55', 'FRANCES', @tasaNominal, 5000000, 36, @pctEncaje, 0, @resolucionId);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', @idSocio, 'Carlos', 'Mendoza',
                '1988-05-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 150000, 0, '2026-01-01T00:00:00.000Z'
            ), (
                @personaGaranteId, 'N', 'C', @idGarante, 'Ana', 'Paredes',
                '1986-08-14', 'F', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 140000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, @numSocio, '2024-01-15', 'ACTIVO', 0),
                   (@socioGaranteId, @personaGaranteId, @numGarante, '2024-01-15', 'ACTIVO', 0);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @versionManualId, 1000000, 12,
                'Capital de trabajo', 120000, 20000, 0, @resolucionId, @estadoSolicitud
            );
            """,
            new
            {
                productoId = productoId.ToString("D"),
                evaluacionRiesgoId = evaluacionRiesgoId.ToString("D"),
                codigoProducto = $"CRED-D55-{sufijo}",
                resolucionId = resolucionId.ToString("D"),
                segmentoId = segmentoId.ToString("D"),
                tasaNominal = tasaNominalProducto,
                pctEncaje = pctEncajeProducto,
                personaSocioId = personaSocioId.ToString("D"),
                personaGaranteId = personaGaranteId.ToString("D"),
                idSocio = $"178{seq:D7}",
                idGarante = $"179{seq:D7}",
                socioId = socioId.ToString("D"),
                socioGaranteId = socioGaranteId.ToString("D"),
                numSocio = $"SOC-{sufijo}",
                numGarante = $"GAR-{sufijo}",
                solicitudId = solicitudId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                estadoSolicitud,
            },
            tx);

        tx.Commit();
        return new EscenarioD55(
            oficial,
            auditor,
            solicitudId,
            socioId,
            socioGaranteId,
            productoId,
            parroquiaId);
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string identificacion,
        Guid rolId,
        string nombreRol)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre, nombreRol);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba',
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D5.5', 'EXITO', @huella);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                nombre,
                usuarioId = usuario.Id.ToString("D"),
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.False(respuesta.Exito);
        Assert.NotNull(respuesta.Error);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD55(
        UsuarioPrueba OficialCredito,
        UsuarioPrueba Auditor,
        Guid SolicitudId,
        Guid SocioId,
        Guid SocioGaranteId,
        Guid ProductoId,
        string ParroquiaId);
}
