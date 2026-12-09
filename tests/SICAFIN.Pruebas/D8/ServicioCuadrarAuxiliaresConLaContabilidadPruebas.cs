using Dapper;
using Microsoft.Data.Sqlite;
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
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D8;

[Trait("Historia", "SCRUM-55")]
public sealed class ServicioCuadrarAuxiliaresConLaContabilidadPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaCorteNoviembre = new(2026, 11, 30);

    public ServicioCuadrarAuxiliaresConLaContabilidadPruebas() =>
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

    [Fact]
    [Trait("Criterio", "SCRUM-55/CA-1")]
    [Trait("Criterio", "SCRUM-55/CA-4")]
    [Trait("Criterio", "SCRUM-55/CA-5")]
    public async Task CuadrarAuxiliares_ContraVistaYCorteMaterializado_ConciliaYEsIdempotenteSinEscribirComando()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);

        // Registrar y aprobar un asiento manual (Caja 110105 = $100,00 vs Ahorros 210135 = $100,00).
        await CrearYAprobarAsientoAsync(ctx, ctx.CuentaCajaEfectivoId, ctx.CuentaAhorrosId, 10_000, ct);

        // Registrar un turno de caja con $85,00 (descuadre de -$15,00 frente al mayor de Caja).
        await InsertarTurnoCajaAsync(conexion, ctx.Contador1.UsuarioId, new DateOnly(2026, 11, 28), 8_500, ct);

        var servicio = CrearServicio();
        var consulta = new CuadrarAuxiliaresConsulta(FechaCorteNoviembre, ctx.PeriodoAbiertoId);

        CuadreAuxiliaresDto primero;
        CuadreAuxiliaresDto segundo;
        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador.cuadre", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var r1 = await servicio.CuadrarAuxiliares(consulta, ct);
            Assert.True(r1.Exito, r1.EsFallo ? r1.Error.Mensaje : string.Empty);
            primero = r1.Datos!;

            // CA-4: repetir al mismo corte devuelve el mismo resultado determinista sin alterar estado.
            var r2 = await servicio.CuadrarAuxiliares(consulta, ct);
            Assert.True(r2.Exito, r2.EsFallo ? r2.Error.Mensaje : string.Empty);
            segundo = r2.Datos!;
        }

        Assert.True(primero.IntegridadAprobada);
        Assert.Empty(primero.TransaccionesSinAsiento);
        Assert.Empty(primero.DiscrepanciasAhorro);
        Assert.Equal(7, primero.Partidas.Count);
        Assert.False(primero.AuxiliaresCuadrados);
        Assert.All(primero.Partidas, static p => Assert.Equal("v_con_saldo_cuenta_corte", p.FuenteMayor));

        var partidaCaja = Assert.Single(primero.Partidas, static p => p.Auxiliar == "CAJA");
        Assert.Equal("1101", partidaCaja.CodigoCuenta);
        Assert.Equal(8_500L, partidaCaja.SaldoAuxiliarCentavos);
        Assert.Equal(10_000L, partidaCaja.SaldoMayorCentavos);
        Assert.Equal(-1_500L, partidaCaja.DiferenciaCentavos);
        Assert.False(partidaCaja.Cuadra);

        var partidaAhorros = Assert.Single(primero.Partidas, static p => p.Auxiliar == "AHORROS");
        Assert.Equal("2101", partidaAhorros.CodigoCuenta);
        Assert.Equal(0L, partidaAhorros.SaldoAuxiliarCentavos);
        Assert.Equal(10_000L, partidaAhorros.SaldoMayorCentavos);
        Assert.Equal(-10_000L, partidaAhorros.DiferenciaCentavos);
        Assert.False(partidaAhorros.Cuadra);

        Assert.Equal(2, primero.Diferencias.Count);

        // Determinismo exacto entre invocaciones repetidas (CA-4).
        Assert.Equal(primero.IntegridadAprobada, segundo.IntegridadAprobada);
        Assert.Equal(primero.AuxiliaresCuadrados, segundo.AuxiliaresCuadrados);
        Assert.Equal(primero.Partidas, segundo.Partidas);
        Assert.Equal(primero.Diferencias, segundo.Diferencias);

        // CA-4: la consulta de solo lectura NO escribe en aud_comando_procesado.
        var comandosCuadre = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM aud_comando_procesado WHERE operacion LIKE '%Cuadr%';",
            cancellationToken: ct));
        Assert.Equal(0L, comandosCuadre);

        // Materializar con_saldo_contable con saldos cuadrados (Caja = 8_500, Ahorros = 0) y verificar cuadre exacto.
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_saldo_contable (cuenta_contable_id, periodo_contable_id, saldo_inicial, debitos, creditos, saldo_final)
            VALUES (@cajaId, @periodoId, 0, 8500, 0, 8500),
                   (@ahorroId, @periodoId, 0, 0, 0, 0);
            """,
            new
            {
                cajaId = ctx.CuentaCajaEfectivoId.ToString("D"),
                ahorroId = ctx.CuentaAhorrosId.ToString("D"),
                periodoId = ctx.PeriodoAbiertoId.ToString("D"),
            },
            cancellationToken: ct));

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador.cuadre", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var rMaterializado = await servicio.CuadrarAuxiliares(consulta, ct);
            Assert.True(rMaterializado.Exito, rMaterializado.EsFallo ? rMaterializado.Error.Mensaje : string.Empty);
            var dto = rMaterializado.Datos!;
            Assert.True(dto.IntegridadAprobada);
            Assert.True(dto.AuxiliaresCuadrados);
            Assert.Empty(dto.Diferencias);
            Assert.All(dto.Partidas, static p =>
            {
                Assert.Equal("con_saldo_contable", p.FuenteMayor);
                Assert.True(p.Cuadra);
                Assert.Equal(0L, p.DiferenciaCentavos);
            });
        }

        // CA-5: bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-55/CA-2")]
    [Trait("Criterio", "SCRUM-55/CA-5")]
    public async Task CuadrarAuxiliares_ConTransaccionesSinAsientoAprobado_ListaYTerminaSinConciliar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);

        var pendiente = new TransaccionSinAsiento(
            Guid.CreateVersion7(),
            "CMP-20261130-000099",
            FechaCorteNoviembre,
            Dinero.DeCentavos(25_000),
            Guid.CreateVersion7(),
            "BORRADOR",
            Dinero.DeCentavos(25_000));

        var repoPendientes = new RepositorioConPendientes(ctx.PeriodoAbiertoId, [pendiente]);
        var servicio = CrearServicio(repoPendientes);

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador.cuadre", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var respuesta = await servicio.CuadrarAuxiliares(new CuadrarAuxiliaresConsulta(FechaCorteNoviembre, ctx.PeriodoAbiertoId), ct);
            Assert.True(respuesta.Exito, respuesta.EsFallo ? respuesta.Error.Mensaje : string.Empty);
            var dto = respuesta.Datos!;
            Assert.False(dto.IntegridadAprobada);
            Assert.False(dto.AuxiliaresCuadrados);
            var item = Assert.Single(dto.TransaccionesSinAsiento);
            Assert.Equal("CMP-20261130-000099", item.Comprobante);
            Assert.Equal(25_000L, item.ValorCentavos);
            Assert.Equal("BORRADOR", item.EstadoAsiento);
            Assert.Empty(dto.Partidas);
            Assert.Empty(dto.Diferencias);
            Assert.False(repoPendientes.ConsultoPartidas);
        }

        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-55/CA-3")]
    public async Task CuadrarAuxiliares_RechazoDeDisparadorOBase_LlegaComoErrorFuncionalConCodigoSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct);

        var servicio = CrearServicio(new RepositorioQueLanzaDisparador("E-CON-008: Periodo cerrado en SELECT con_saldo_contable"));

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador.cuadre", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var respuesta = await servicio.CuadrarAuxiliares(new CuadrarAuxiliaresConsulta(FechaCorteNoviembre, ctx.PeriodoAbiertoId), ct);
            Assert.True(respuesta.EsFallo);
            Assert.Equal(CodigosError.Con008, respuesta.Error.Codigo);
            Assert.False(respuesta.Error.EsTecnico);
            Assert.DoesNotContain("SELECT", respuesta.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("con_saldo_contable", respuesta.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-55/CA-1")]
    public async Task CuadrarAuxiliares_SinSesionOSinPermiso_RechazaConErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, ct, otorgarPermisoCuadre: false);

        var servicio = CrearServicio();

        var sinSesion = await servicio.CuadrarAuxiliares(new CuadrarAuxiliaresConsulta(FechaCorteNoviembre), ct);
        Assert.True(sinSesion.EsFallo);
        Assert.Equal("E-SEG-SESION", sinSesion.Error.Codigo);

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador.sinpermiso", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var sinPermiso = await servicio.CuadrarAuxiliares(new CuadrarAuxiliaresConsulta(FechaCorteNoviembre, ctx.PeriodoAbiertoId), ct);
            Assert.True(sinPermiso.EsFallo);
            Assert.Equal("E-SEG-PERMISO", sinPermiso.Error.Codigo);
        }
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioCuadrarAuxiliaresConLaContabilidad CrearServicio(ICuadreAuxiliaresRepositorio? repo = null)
    {
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(CrearFabrica(), traductor, TimeProvider.System);
        return new ServicioCuadrarAuxiliaresConLaContabilidad(
            uow,
            traductor,
            repo ?? new CuadreAuxiliaresRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            new GeneradorAsientos());
    }

    private ServicioRegistrarAsientoManual CrearServicioManual()
    {
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(CrearFabrica(), traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        return new ServicioRegistrarAsientoManual(
            ejecutor,
            new AsientoContableRepositorio(),
            new ArqueoCajaRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            TimeProvider.System);
    }

    private async Task CrearYAprobarAsientoAsync(
        EscenarioPrueba ctx,
        Guid cuentaDebeId,
        Guid cuentaHaberId,
        long centavos,
        CancellationToken ct)
    {
        var manual = CrearServicioManual();
        Guid asientoId;

        using (SesionActual.Establecer(ctx.Contador1.UsuarioId, "contador.cuadre", ctx.Contador1.SesionId, ["CONTADOR"]))
        {
            var reg = await manual.RegistrarAsiento(
                new RegistrarAsientoManualComando(
                    Guid.CreateVersion7(),
                    new DateOnly(2026, 11, 26),
                    "DIARIO",
                    "Asiento base de cuadre",
                    [
                        new LineaAsientoManualEntrada(cuentaDebeId, centavos, 0, Referencia: "Debe"),
                        new LineaAsientoManualEntrada(cuentaHaberId, 0, centavos, Referencia: "Haber"),
                    ],
                    ctx.PeriodoAbiertoId),
                ct);
            Assert.True(reg.Exito, reg.EsFallo ? reg.Error.Mensaje : string.Empty);
            asientoId = reg.Datos!.AsientoId;
        }

        using (SesionActual.Establecer(ctx.Contador2.UsuarioId, "contador.dos", ctx.Contador2.SesionId, ["CONTADOR"]))
        {
            var apr = await manual.AprobarAsiento(
                new AprobarAsientoManualComando(Guid.CreateVersion7(), asientoId),
                ct);
            Assert.True(apr.Exito, apr.EsFallo ? apr.Error.Mensaje : string.Empty);
        }
    }

    private static async Task InsertarTurnoCajaAsync(
        SqliteConnection conexion,
        Guid cajeroId,
        DateOnly fecha,
        long saldoSistemaCentavos,
        CancellationToken ct)
    {
        var oficinaId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT oficina_id FROM reg_oficina LIMIT 1;",
            cancellationToken: ct));

        if (oficinaId is null)
        {
            var institucionId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
                "SELECT institucion_id FROM reg_institucion LIMIT 1;",
                cancellationToken: ct));

            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170101', '1701', 'Belisario Quevedo', 'URBANA');
                """,
                cancellationToken: ct));

            oficinaId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, referencia, exhibe_autorizacion)
                VALUES (@oficinaId, @institucionId, '170101', 'OF-001', 'Av. Central 100', 'Matriz', 1);
                """,
                new { oficinaId, institucionId },
                cancellationToken: ct));
        }

        var cajaId = Guid.CreateVersion7().ToString("D");
        var turnoId = Guid.CreateVersion7().ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@cajaId, @oficinaId, 'FONDO', 1000000);
            INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
            VALUES (@turnoId, @cajaId, @cajeroId, @fecha, 0, @saldoSistema, 'CERRADO');
            """,
            new
            {
                cajaId,
                oficinaId,
                turnoId,
                cajeroId = cajeroId.ToString("D"),
                fecha = fecha.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                saldoSistema = saldoSistemaCentavos,
            },
            cancellationToken: ct));
    }

    private static async Task<EscenarioPrueba> PrepararEscenarioAsync(
        SqliteConnection conexion,
        CancellationToken ct,
        bool otorgarPermisoCuadre = true)
    {
        var rolContadorId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR';",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permisoManual, 0);
            """,
            new
            {
                rolId = rolContadorId,
                permisoManual = ServicioRegistrarAsientoManual.PermisoRegistrarAsientoManual,
            },
            cancellationToken: ct));

        if (otorgarPermisoCuadre)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolId, @permisoCuadre, 0);
                """,
                new
                {
                    rolId = rolContadorId,
                    permisoCuadre = ServicioCuadrarAuxiliaresConLaContabilidad.PermisoCuadrarAuxiliares,
                },
                cancellationToken: ct));
        }
        else
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                "DELETE FROM aud_rol_permiso WHERE rol_id = @rolId AND permiso = @permisoCuadre;",
                new
                {
                    rolId = rolContadorId,
                    permisoCuadre = ServicioCuadrarAuxiliaresConLaContabilidad.PermisoCuadrarAuxiliares,
                },
                cancellationToken: ct));
        }

        var institucionExiste = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM reg_institucion;",
            cancellationToken: ct));
        if (institucionExiste == 0)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                    telefono, correo_electronico, regla_socio_garante, exige_aprobacion_asiento, exige_testigo_arqueo
                ) VALUES (
                    @id, '1790012345001', 'Caja de Ahorro Prueba', 'AHORRO', 'SEPS-2026-001', '2026-01-01',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', 0,
                    '022123456', 'contacto@cajaprueba.ec', 'RECHAZAR_BAJA', 1, 1
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D") },
                cancellationToken: ct));
        }

        var contador1 = await CrearContadorConSesionAsync(conexion, rolContadorId, "contador.cuadre", "1710034065", ct);
        var contador2 = await CrearContadorConSesionAsync(conexion, rolContadorId, "contador.dos", "1713175071", ct);

        var ejercicioId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026;",
            cancellationToken: ct));
        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, 2026, 'ABIERTO');",
                new { id = ejercicioId },
                cancellationToken: ct));
        }

        var periodoAbiertoId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = 11;",
            new { ejercicioId },
            cancellationToken: ct));
        if (periodoAbiertoId is null)
        {
            periodoAbiertoId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, 11, 'ABIERTO');",
                new { id = periodoAbiertoId, ejercicioId },
                cancellationToken: ct));
        }

        var cuentaCajaId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105' LIMIT 1;",
            cancellationToken: ct));
        var cuentaAhorrosId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '210135' LIMIT 1;",
            cancellationToken: ct));

        return new EscenarioPrueba(
            contador1,
            contador2,
            Guid.Parse(periodoAbiertoId),
            Guid.Parse(cuentaCajaId),
            Guid.Parse(cuentaAhorrosId));
    }

    private static async Task<ActorPrueba> CrearContadorConSesionAsync(
        SqliteConnection conexion,
        string rolId,
        string nombreUsuario,
        string cedula,
        CancellationToken ct)
    {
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
                @personaId, 'N', 'C', @cedula, 'Contador', 'Prueba', NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-11-26T08:00:00.000Z', NULL, '127.0.0.1', 'ESTACION-CON', 'EXITO', @huella
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
            },
            cancellationToken: ct));

        return new ActorPrueba(usuarioId, sesionId);
    }

    private sealed class RepositorioConPendientes(Guid periodoId, IReadOnlyList<TransaccionSinAsiento> pendientes)
        : ICuadreAuxiliaresRepositorio
    {
        public bool ConsultoPartidas { get; private set; }

        public Task<PeriodoCorteContable?> ObtenerPeriodoPorId(ITransaccionUnidadDeTrabajo transaccion, Guid periodoContableId, CancellationToken ct = default) =>
            Task.FromResult<PeriodoCorteContable?>(new PeriodoCorteContable(periodoId, 2026, 11, "ABIERTO"));

        public Task<PeriodoCorteContable?> ObtenerPeriodoPorFecha(ITransaccionUnidadDeTrabajo transaccion, DateOnly fechaCorte, CancellationToken ct = default) =>
            Task.FromResult<PeriodoCorteContable?>(new PeriodoCorteContable(periodoId, 2026, 11, "ABIERTO"));

        public Task<IReadOnlyList<TransaccionSinAsiento>> ListarTransaccionesSinAsiento(ITransaccionUnidadDeTrabajo transaccion, DateOnly fechaCorte, CancellationToken ct = default) =>
            Task.FromResult(pendientes);

        public Task<IReadOnlyList<DiscrepanciaSaldoAhorro>> ListarDiscrepanciasAhorro(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DiscrepanciaSaldoAhorro>>([]);

        public Task<IReadOnlyList<PartidaAuxiliarContable>> ConsultarPartidasAuxiliaresContraMayor(ITransaccionUnidadDeTrabajo transaccion, DateOnly fechaCorte, Guid? periodoContableId, CancellationToken ct = default)
        {
            ConsultoPartidas = true;
            return Task.FromResult<IReadOnlyList<PartidaAuxiliarContable>>([]);
        }
    }

    private sealed class RepositorioQueLanzaDisparador(string mensajeSqlite) : ICuadreAuxiliaresRepositorio
    {
        public Task<PeriodoCorteContable?> ObtenerPeriodoPorId(ITransaccionUnidadDeTrabajo transaccion, Guid periodoContableId, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);

        public Task<PeriodoCorteContable?> ObtenerPeriodoPorFecha(ITransaccionUnidadDeTrabajo transaccion, DateOnly fechaCorte, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);

        public Task<IReadOnlyList<TransaccionSinAsiento>> ListarTransaccionesSinAsiento(ITransaccionUnidadDeTrabajo transaccion, DateOnly fechaCorte, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);

        public Task<IReadOnlyList<DiscrepanciaSaldoAhorro>> ListarDiscrepanciasAhorro(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);

        public Task<IReadOnlyList<PartidaAuxiliarContable>> ConsultarPartidasAuxiliaresContraMayor(ITransaccionUnidadDeTrabajo transaccion, DateOnly fechaCorte, Guid? periodoContableId, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(
        ActorPrueba Contador1,
        ActorPrueba Contador2,
        Guid PeriodoAbiertoId,
        Guid CuentaCajaEfectivoId,
        Guid CuentaAhorrosId);
}
