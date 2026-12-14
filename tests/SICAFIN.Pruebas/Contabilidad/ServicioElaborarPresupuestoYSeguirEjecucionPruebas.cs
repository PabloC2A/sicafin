using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.Contabilidad;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Historia", "SCRUM-126")]
public sealed class ServicioElaborarPresupuestoYSeguirEjecucionPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset InstantePrueba = new(2026, 11, 20, 14, 0, 0, TimeSpan.Zero);

    // Cuenta de movimiento real en caja-inicial.db (110105 Efectivo y 110110 Caja chica).
    private const string CuentaEfectivoIdTexto = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string CuentaCajaChicaIdTexto = "5afa852d-3a0b-5fe9-a3e6-ff2561ec7876";
    private const string CuentaPadreCajaIdTexto = "c1949f33-9d73-545b-94a4-478ac8f2b294";

    public ServicioElaborarPresupuestoYSeguirEjecucionPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-126/CA-1")]
    public void Dominio_Presupuesto_ValidaOrganoCompetenteReformasYCalculoDeEjecucion()
    {
        var ejercicio = Ejercicio.Crear(2026).Valor;
        var cuentaId = Guid.Parse(CuentaEfectivoIdTexto);
        var resIncompetente = new ResolucionAprobacionPresupuesto(
            Guid.CreateVersion7(),
            "COMITE_CREDITO",
            ConQuorum: true,
            VotosFavor: 3,
            VotosContra: 0);

        var presupuesto = Presupuesto.Cargar(ejercicio).Valor;
        var rechazoOrgano = presupuesto.RegistrarPartidas(
            [new DatosPartidaPresupuesto(cuentaId, "110105", "Efectivo", 11, Dinero.DeCentavos(100_000))],
            resIncompetente);

        Assert.True(rechazoOrgano.EsFallo);
        Assert.Equal("E-CON-PRESUPUESTO-ORGANO", rechazoOrgano.Error.Codigo);

        var resDirectivo = new ResolucionAprobacionPresupuesto(
            Guid.CreateVersion7(),
            "DIRECTIVO",
            ConQuorum: true,
            VotosFavor: 5,
            VotosContra: 1);

        var ok = presupuesto.RegistrarPartidas(
            [new DatosPartidaPresupuesto(cuentaId, "110105", "Efectivo", 11, Dinero.DeCentavos(100_000))],
            resDirectivo);

        Assert.True(ok.EsExito);
        Assert.Single(presupuesto.Partidas);
        Assert.Equal(EstadoPresupuesto.Aprobado, ok.Valor[0].Estado);

        var resReforma = new ResolucionAprobacionPresupuesto(
            Guid.CreateVersion7(),
            "GOBIERNO",
            ConQuorum: true,
            VotosFavor: 12,
            VotosContra: 2);

        var reformada = presupuesto.ReformarPartida(
            cuentaId,
            11,
            Dinero.DeCentavos(120_000),
            resReforma,
            "Ajuste presupuestario noviembre");

        Assert.True(reformada.EsExito);
        Assert.Equal(2, reformada.Valor.Version);
        Assert.Equal(120_000L, presupuesto.TotalPresupuestado().Centavos);

        var ejecucionPartida = reformada.Valor.Ejecucion(Dinero.DeCentavos(30_000));
        Assert.Equal(90_000L, ejecucionPartida.Variacion.Centavos);
        Assert.Equal(250_000L, ejecucionPartida.PorcentajeEjecucion.Millonesimas);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-126/CA-1")]
    [Trait("Criterio", "SCRUM-126/CA-2")]
    [Trait("Criterio", "SCRUM-126/CA-3")]
    public async Task FlujoPrincipal_RegistrarReformarYConsultarEjecucion_EsIdempotenteYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.presup", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var cmdId = Guid.CreateVersion7();
            var comando = new RegistrarPresupuestoComando(
                cmdId,
                ctx.EjercicioId,
                ctx.ResolucionDirectivoId,
                [
                    new PartidaPresupuestoEntrada(Guid.Parse(CuentaEfectivoIdTexto), 11, 200_000),
                    new PartidaPresupuestoEntrada(Guid.Parse(CuentaCajaChicaIdTexto), 11, 50_000),
                ]);

            var res = await servicio.RegistrarPresupuesto(comando, ct);
            Assert.True(res.Exito);
            Assert.Equal(250_000L, res.Datos!.TotalPresupuestadoCentavos);
            Assert.Equal(2, res.Datos.Partidas.Count);

            // idempotencia con el mismo ComandoId.
            var repetido = await servicio.RegistrarPresupuesto(comando, ct);
            Assert.True(repetido.Exito);
            Assert.Equal(res.Datos.TotalPresupuestadoCentavos, repetido.Datos!.TotalPresupuestadoCentavos);
            Assert.Equal(res.Datos.Partidas.Select(static p => p.PresupuestoId), repetido.Datos.Partidas.Select(static p => p.PresupuestoId));

            Assert.Equal(2L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT count(*) FROM con_presupuesto WHERE ejercicio_id = @id;",
                new { id = ctx.EjercicioId.ToString("D") },
                cancellationToken: ct)));

            // Reforma versionada sobre CuentaCajaChica (de 50_000 a 80_000).
            var resReforma = await servicio.ReformarPresupuesto(
                new ReformarPresupuestoComando(
                    Guid.CreateVersion7(),
                    ctx.EjercicioId,
                    ctx.ResolucionGobiernoId,
                    Guid.Parse(CuentaCajaChicaIdTexto),
                    11,
                    80_000,
                    "Incremento aprobado por asamblea"),
                ct);
            Assert.True(resReforma.Exito);
            Assert.Equal(280_000L, resReforma.Datos!.TotalPresupuestadoCentavos);

            // Insertar un asiento aprobado en noviembre para verificar la ejecución real.
            await InsertarAsientoAprobadoAsync(
                conexion,
                ctx.PeriodoId,
                ctx.Contador.UsuarioId,
                Guid.Parse(CuentaEfectivoIdTexto),
                Guid.Parse(CuentaCajaChicaIdTexto),
                debeCuenta1: 100_000,
                haberCuenta2: 100_000,
                ct);

            var ejecucion = await servicio.ConsultarEjecucion(
                new ConsultarEjecucionPresupuestoConsulta(ctx.EjercicioId, Mes: 11),
                ct);
            Assert.True(ejecucion.Exito);
            Assert.True(ejecucion.Datos!.EsPreliminar);
            Assert.Equal(280_000L, ejecucion.Datos.TotalPresupuestadoCentavos);
            Assert.Equal(2, ejecucion.Datos.Partidas.Count);

            var pEfectivo = ejecucion.Datos.Partidas.Single(p => p.CuentaContableId == Guid.Parse(CuentaEfectivoIdTexto));
            Assert.Equal(200_000L, pEfectivo.PresupuestadoCentavos);
            Assert.Equal(100_000L, pEfectivo.EjecutadoCentavos);
            Assert.Equal(100_000L, pEfectivo.VariacionCentavos);
            Assert.Equal(500_000L, pEfectivo.PorcentajeEjecucionMillonesimas);
        }

        // bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-126/CA-1")]
    public async Task RegistrarPresupuesto_RechazaEjercicioCerradoCuentaNoMovimientoYNoDeleteTrigger()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);
        var servicio = CrearServicio();

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.presup", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var noMovimiento = await servicio.RegistrarPresupuesto(
                new RegistrarPresupuestoComando(
                    Guid.CreateVersion7(),
                    ctx.EjercicioId,
                    ctx.ResolucionDirectivoId,
                    [new PartidaPresupuestoEntrada(Guid.Parse(CuentaPadreCajaIdTexto), 11, 10_000)]),
                ct);
            Assert.True(noMovimiento.EsFallo);
            Assert.Equal(CodigosError.Con012, noMovimiento.Error!.Codigo);

            var ok = await servicio.RegistrarPresupuesto(
                new RegistrarPresupuestoComando(
                    Guid.CreateVersion7(),
                    ctx.EjercicioId,
                    ctx.ResolucionDirectivoId,
                    [new PartidaPresupuestoEntrada(Guid.Parse(CuentaEfectivoIdTexto), 11, 50_000)]),
                ct);
            Assert.True(ok.Exito);

            // Trigger de no borrado E-DAT-001 en con_presupuesto.
            var exDelete = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(new CommandDefinition(
                "DELETE FROM con_presupuesto WHERE ejercicio_id = @id;",
                new { id = ctx.EjercicioId.ToString("D") },
                cancellationToken: ct)));
            Assert.Contains(CodigosError.Dat001, exDelete.Message, StringComparison.Ordinal);

            // Ejercicio cerrado rechaza registro.
            await conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE con_ejercicio SET estado = 'CERRADO' WHERE ejercicio_id = @id;",
                new { id = ctx.EjercicioId.ToString("D") },
                cancellationToken: ct));

            var cerrado = await servicio.RegistrarPresupuesto(
                new RegistrarPresupuestoComando(
                    Guid.CreateVersion7(),
                    ctx.EjercicioId,
                    ctx.ResolucionDirectivoId,
                    [new PartidaPresupuestoEntrada(Guid.Parse(CuentaCajaChicaIdTexto), 12, 20_000)]),
                ct);
            Assert.True(cerrado.EsFallo);
            Assert.Equal(CodigosError.Con015, cerrado.Error!.Codigo);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-126/CA-1")]
    public void ModuloContabilidadYCierre_ResuelveServicioYControladorGrpc()
    {
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();

        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, config);
        servicios.AddSingleton(_ => CrearFabricaOperativaConSesionActual());
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, config);
        new ModuloContabilidadYCierre().RegistrarServicios(servicios, config);
        servicios.AddScoped<ContabilidadYCierreGrpc>();

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IPresupuestoRepositorio>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ServicioElaborarPresupuestoYSeguirEjecucion>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ContabilidadYCierreGrpc>());
    }

    private ServicioElaborarPresupuestoYSeguirEjecucion CrearServicio()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();

        var traductor = new TraductorErrores();
        var reloj = new RelojFijo(InstantePrueba);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);

        return new ServicioElaborarPresupuestoYSeguirEjecucion(
            new EjecutorComandoIdempotente(uow, traductor),
            uow,
            traductor,
            new EjercicioRepositorio(),
            new PresupuestoRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            new SICAFIN.Aplicacion.ControlAcceso.EvaluadorCapacidadInstitucional(
                new SICAFIN.Infraestructura.Datos.Repositorios.Regulacion.CapacidadInstitucionalRepositorio(
                    new ConsultaSql(fabrica))));
    }

    private static async Task<EscenarioPrueba> PrepararEscenarioAsync(SqliteConnection conexion, CancellationToken ct)
    {
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            UPDATE cfg_capacidad_institucion
            SET estado = 'ACTIVA', modalidad = 'INTERNA'
            WHERE capacidad_id = (SELECT capacidad_id FROM cfg_capacidad WHERE codigo = 'PRESUPUESTO');
            """,
            cancellationToken: ct));

        var rolContadorId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR' LIMIT 1;",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
            new { rolId = rolContadorId, permiso = ServicioElaborarPresupuestoYSeguirEjecucion.PermisoElaborarPresupuesto },
            cancellationToken: ct));

        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco());

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1710034065', 'Ana', 'Contador', NULL,
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-01T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'contador.presup', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-11-20T08:00:00.000Z', NULL, '127.0.0.1', 'ESTACION-CON', 'EXITO', @huella
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                rolId = rolContadorId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
            },
            cancellationToken: ct));

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');
            """,
            new { ejercicioId = ejercicioId.ToString("D"), periodoId = periodoId.ToString("D") },
            cancellationToken: ct));

        var resDirectivo = await InsertarResolucionAsync(conexion, "DIRECTIVO", "RES-PRES-001", ct);
        var resGobierno = await InsertarResolucionAsync(conexion, "GOBIERNO", "RES-PRES-002", ct);

        return new EscenarioPrueba(
            new ActorPrueba(usuarioId, sesionId),
            ejercicioId,
            periodoId,
            resDirectivo,
            resGobierno);
    }

    private static async Task<Guid> InsertarResolucionAsync(
        SqliteConnection conexion,
        string tipoOrgano,
        string numero,
        CancellationToken ct)
    {
        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, @tipoOrgano, 0, 'SOCIOS');
            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin, socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionOrganoId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-11-10T10:00:00.000Z', '2026-11-10T12:00:00.000Z', 10, 8, 1, 1
            );
            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id
            ) VALUES (
                @resolucionId, @sesionOrganoId, @numero, 'OTRA', 'Aprobación presupuestaria anual 2026', 7, 1, 0, 0, NULL
            );
            """,
            new
            {
                organoId = organoId.ToString("D"),
                tipoOrgano,
                sesionOrganoId = sesionOrganoId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                numero,
            },
            cancellationToken: ct));

        return resolucionId;
    }

    private static async Task InsertarAsientoAprobadoAsync(
        SqliteConnection conexion,
        Guid periodoId,
        Guid usuarioId,
        Guid cuentaDebeId,
        Guid cuentaHaberId,
        long debeCuenta1,
        long haberCuenta2,
        CancellationToken ct)
    {
        var asientoId = Guid.CreateVersion7();
        var actorId = SesionActual.UsuarioSistemaId.ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, estado,
                total_debe, total_haber, elaborado_por, aprobado_por, hash_registro
            ) VALUES (
                @asientoId, 'AS-2026-0001', @periodoId, '2026-11-15', 'DIARIO', 'AUTOMATICO', 'Ejecución prueba', 'BORRADOR',
                @debe, @haber, @actorId, NULL, @hash
            );
            INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
            VALUES (@d1, @asientoId, @c1, NULL, @debe, 0, 'Egreso');
            INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
            VALUES (@d2, @asientoId, @c2, NULL, 0, @haber, 'Contrapartida');
            UPDATE con_asiento_contable
            SET estado = 'APROBADO', aprobado_por = @actorId
            WHERE asiento_id = @asientoId;
            """,
            new
            {
                asientoId = asientoId.ToString("D"),
                periodoId = periodoId.ToString("D"),
                actorId,
                hash = new string('a', 64),
                d1 = Guid.CreateVersion7().ToString("D"),
                c1 = cuentaDebeId.ToString("D"),
                debe = debeCuenta1,
                d2 = Guid.CreateVersion7().ToString("D"),
                c2 = cuentaHaberId.ToString("D"),
                haber = haberCuenta2,
            },
            cancellationToken: ct));
    }

    private sealed class RelojFijo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(
        ActorPrueba Contador,
        Guid EjercicioId,
        Guid PeriodoId,
        Guid ResolucionDirectivoId,
        Guid ResolucionGobiernoId);
}
