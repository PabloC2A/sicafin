using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.RiesgoYProvisiones;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D7;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-99")]
public sealed class ServicioCalificarOtrosActivosDeRiesgoPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
    private static readonly Guid CuentaCxc160310 = Guid.Parse("13528564-10b1-5c84-93af-d5e72110f23f");
    private static readonly DateOnly FechaCorteQ4 = new(2026, 12, 31);

    public ServicioCalificarOtrosActivosDeRiesgoPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-99/CA-2")]
    public void Dominio_MotorCalificacion_CuentaPorCobrarMayorA1080DiasOSinVencimiento_UbicaEnECon100PorCiento()
    {
        var motor = new MotorCalificacion();
        var bandaE = new BandaProvisionVigente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            MotorCalificacion.TipoActivoCuentaPorCobrar,
            null,
            "E",
            MotorCalificacion.MetodoDiasMora,
            181,
            null,
            100_000_000L,
            100_000_000L,
            100_000_000L,
            null,
            new DateOnly(2023, 1, 1),
            null);

        var mayor1080 = motor.CalificarActivo(
            new EntradaCalificacionActivo(
                FechaCorteQ4,
                MotorCalificacion.TipoActivoCuentaPorCobrar,
                CuentaCxc160310,
                null,
                null,
                "CXC-ANTIGUA",
                new DateOnly(2023, 1, 1),
                DiasMora: 1081,
                CategoriaCualitativa: null,
                Exento: false,
                Fundamento: null,
                Saldo: Dinero.DeDolares(500m)),
            [bandaE],
            diasAlertaCastigo: 1080);

        Assert.True(mayor1080.EsExito);
        Assert.Equal("E", mayor1080.Valor.Categoria);
        Assert.Equal(50_000L, mayor1080.Valor.ProvisionRequerida.Centavos);
        Assert.Equal(50_000L, mayor1080.Valor.ProvisionConstituida.Centavos);
        Assert.True(mayor1080.Valor.CandidataACastigo);

        var sinVencimiento = motor.CalificarActivo(
            new EntradaCalificacionActivo(
                FechaCorteQ4,
                MotorCalificacion.TipoActivoCuentaPorCobrar,
                CuentaCxc160310,
                null,
                null,
                "CXC-SIN-VENC",
                FechaExigibilidad: null,
                DiasMora: 0,
                CategoriaCualitativa: null,
                Exento: false,
                Fundamento: null,
                Saldo: Dinero.DeDolares(250m)),
            [bandaE],
            diasAlertaCastigo: 1080);

        Assert.True(sinVencimiento.EsExito);
        Assert.Equal("E", sinVencimiento.Valor.Categoria);
        Assert.Equal(25_000L, sinVencimiento.Valor.ProvisionConstituida.Centavos);
        Assert.True(sinVencimiento.Valor.CandidataACastigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-99/CA-1")]
    [Trait("Criterio", "SCRUM-99/CA-4")]
    [Trait("Criterio", "SCRUM-99/CA-5")]
    public async Task CalificarActivo_CuentaPorCobrarVigente_PersisteCalificacionYEsIdempotente()
    {
        var contador = SembrarContadorYPeriodo(FechaCorteQ4);
        var servicio = CrearServicio();
        var comandoId = Guid.CreateVersion7();

        var ct = TestContext.Current.CancellationToken;
        using var ambito = EstablecerSesion(contador);
        var comando = new CalificarOtroActivoComando(
            comandoId,
            FechaCorteQ4,
            MotorCalificacion.TipoActivoCuentaPorCobrar,
            CuentaCxc160310,
            SaldoCentavos: 100_000L,
            DiasMora: 90,
            FechaExigibilidad: new DateOnly(2026, 10, 2),
            Referencia: "CXC-2026-001");

        var res = await servicio.CalificarActivo(comando, ct);
        Assert.True(res.Exito, res.Error?.Mensaje);
        Assert.Equal("C", res.Datos!.Categoria);
        Assert.Equal(20_000L, res.Datos.ProvisionRequeridaCentavos);
        Assert.False(res.Datos.CandidataACastigo);

        // CA-4: Idempotencia
        var reintento = await servicio.CalificarActivo(comando, ct);
        Assert.True(reintento.Exito);
        Assert.Equal(res.Datos.CalificacionActivoId, reintento.Datos!.CalificacionActivoId);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_calificacion_activo;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-99/CA-2")]
    [Trait("Criterio", "SCRUM-99/CA-3")]
    public async Task CalificarActivo_Mayor1080DiasYFechaNoTrimestral_CumpleReglasNormativas()
    {
        var contador = SembrarContadorYPeriodo(FechaCorteQ4);
        var servicio = CrearServicio();

        var ct = TestContext.Current.CancellationToken;
        using var ambito = EstablecerSesion(contador);

        // CA-2: >1080 días → E con 100 % y candidata a castigo
        var resAntiguo = await servicio.CalificarActivo(new CalificarOtroActivoComando(
            Guid.CreateVersion7(),
            FechaCorteQ4,
            MotorCalificacion.TipoActivoCuentaPorCobrar,
            CuentaCxc160310,
            SaldoCentavos: 80_000L,
            DiasMora: 1095,
            FechaExigibilidad: new DateOnly(2023, 12, 31),
            Referencia: "CXC-ANTIGUA-1095"), ct);

        Assert.True(resAntiguo.Exito, resAntiguo.Error?.Mensaje);
        Assert.Equal("E", resAntiguo.Datos!.Categoria);
        Assert.Equal(80_000L, resAntiguo.Datos.ProvisionConstituidaCentavos);
        Assert.True(resAntiguo.Datos.CandidataACastigo);

        // CA-3: Fecha que no es cierre trimestral rechazada como error funcional
        var resFechaInvalida = await servicio.CalificarActivo(new CalificarOtroActivoComando(
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 15),
            MotorCalificacion.TipoActivoCuentaPorCobrar,
            CuentaCxc160310,
            SaldoCentavos: 10_000L,
            DiasMora: 10,
            FechaExigibilidad: new DateOnly(2026, 12, 5)), ct);

        Assert.True(resFechaInvalida.EsFallo);
        Assert.Equal(CodigosError.PersistenciaValidacion, resFechaInvalida.Error!.Codigo);
    }

    private ServicioCalificarOtrosActivosDeRiesgo CrearServicio()
    {
        var sesion = new SesionActual();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId ?? SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(udt, traductor);

        return new ServicioCalificarOtrosActivosDeRiesgo(
            ejecutor,
            new RiesgoYProvisionesRepositorio(),
            new AsientoContableRepositorio(),
            new ParametrosVigentes(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            sesion);
    }

    private UsuarioSembrado SembrarContadorYPeriodo(DateOnly fechaCorte)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var suf = Guid.CreateVersion7().ToString("N")[^6..];
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Contador', 'D72',
                '1989-01-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-31T09:00:00.000Z', '127.0.0.1', 'ESTACION-CONTABILIDAD', 'EXITO', @huellaToken);

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion = "1799000001",
                usuarioId = usuarioId.ToString("D"),
                nombre = $"contador.d72.{suf}",
                rolId = IdRolContador.ToString("D"),
                usuarioSistema = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                permiso = ServicioCalificarOtrosActivosDeRiesgo.PermisoCalificarOtrosActivos,
            },
            tx);

        var ejercicioId = cn.QuerySingleOrDefault<string?>(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = @anio LIMIT 1;",
            new { anio = fechaCorte.Year },
            tx);

        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, @anio, 'ABIERTO');",
                new { id = ejercicioId, anio = fechaCorte.Year },
                tx);
        }

        var periodoId = cn.QuerySingleOrDefault<string?>(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes LIMIT 1;",
            new { ejercicioId, mes = fechaCorte.Month },
            tx);

        if (periodoId is null)
        {
            cn.Execute(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, @mes, 'ABIERTO');",
                new { id = Guid.CreateVersion7().ToString("D"), ejercicioId, mes = fechaCorte.Month },
                tx);
        }

        tx.Commit();
        return new UsuarioSembrado(usuarioId, sesionId, $"contador.d72.{suf}");
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [ServicioCalificarOtrosActivosDeRiesgo.RolContador]);

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);
}
