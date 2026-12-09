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
[Trait("Historia", "SCRUM-100")]
public sealed class ServicioElaborarInformeDeCalificacionPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
    private static readonly Guid CuentaCxc160310 = Guid.Parse("13528564-10b1-5c84-93af-d5e72110f23f");
    private static readonly Guid PoliticaRetencionDigitalId = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly DateOnly FechaCorteQ4 = new(2026, 12, 31);

    public ServicioElaborarInformeDeCalificacionPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-100/CA-1")]
    [Trait("Criterio", "SCRUM-100/CA-2")]
    public void Dominio_InformeCalificacion_ExigeCobertura100PorBandaSinCompensarExcedentes()
    {
        // Banda A tiene excedente (+500), Banda C tiene déficit (-300): NO se compensan; exige ajuste >= 300.
        var renglones = new[]
        {
            new RenglonCoberturaProvision("CARTERA", "A1", InformeCalificacion.AgrupacionCategoria, Dinero.DeCentavos(1_000), Dinero.DeCentavos(1_000), Dinero.DeCentavos(1_500)),
            new RenglonCoberturaProvision("CARTERA", "C1", InformeCalificacion.AgrupacionCategoria, Dinero.DeCentavos(2_000), Dinero.DeCentavos(2_000), Dinero.DeCentavos(1_700)),
        };

        var sinAsiento = CalculadorProvision.ValidarCoberturaCienPorCiento(renglones, null);
        Assert.True(sinAsiento.EsFallo);
        Assert.Equal(CodigosError.Cre014, sinAsiento.Error.Codigo);

        var asientoInsuficiente = CalculadorProvision.ValidarCoberturaCienPorCiento(renglones, Dinero.DeCentavos(299));
        Assert.True(asientoInsuficiente.EsFallo);
        Assert.Equal(CodigosError.Cre014, asientoInsuficiente.Error.Codigo);

        var asientoExacto = CalculadorProvision.ValidarCoberturaCienPorCiento(renglones, Dinero.DeCentavos(300));
        Assert.True(asientoExacto.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-100/CA-1")]
    [Trait("Criterio", "SCRUM-100/CA-4")]
    [Trait("Criterio", "SCRUM-100/CA-5")]
    public async Task FlujoCompleto_ElaborarAprobarYPresentarInforme_Cubre100PorCientoYPresenta()
    {
        var esc = SembrarEscenarioConDeficit();
        var (servicioOtros, servicioInforme) = CrearServicios();

        var ct = TestContext.Current.CancellationToken;
        using var ambito = EstablecerSesion(esc.Contador);

        // Califica un activo con provisión constituida inferior a la requerida para forzar ajuste automático.
        var calRes = await servicioOtros.CalificarActivo(new CalificarOtroActivoComando(
            Guid.CreateVersion7(),
            FechaCorteQ4,
            MotorCalificacion.TipoActivoCuentaPorCobrar,
            CuentaCxc160310,
            SaldoCentavos: 100_000L,
            DiasMora: 90,
            FechaExigibilidad: new DateOnly(2026, 10, 2),
            Referencia: "CXC-DEFICIT",
            ProvisionConstituidaManualCentavos: 5_000L), ct);
        Assert.True(calRes.Exito, calRes.Error?.Mensaje);

        var cmdElaborar = Guid.CreateVersion7();
        var elabRes = await servicioInforme.ElaborarInforme(new ElaborarInformeCalificacionComando(
            cmdElaborar,
            FechaCorteQ4,
            GenerarAsientoAjuste: true), ct);
        Assert.True(elabRes.Exito, elabRes.Error?.Mensaje);
        Assert.Equal("BORRADOR", elabRes.Datos!.Estado);
        Assert.Equal(15_000L, elabRes.Datos.TotalAjusteRequeridoCentavos);
        Assert.NotNull(elabRes.Datos.AsientoId);

        // CA-4: Idempotencia en ElaborarInforme
        var reintento = await servicioInforme.ElaborarInforme(new ElaborarInformeCalificacionComando(
            cmdElaborar,
            FechaCorteQ4,
            GenerarAsientoAjuste: true), ct);
        Assert.True(reintento.Exito);
        Assert.Equal(elabRes.Datos.InformeCalificacionId, reintento.Datos!.InformeCalificacionId);

        // Aprobar con resoluciones DIRECTIVO + CONTROL y firma representante
        var aprobarRes = await servicioInforme.AprobarInforme(new AprobarInformeCalificacionComando(
            Guid.CreateVersion7(),
            elabRes.Datos.InformeCalificacionId,
            esc.RepresentanteDignatarioId,
            esc.ResolucionDirectivoId,
            esc.ResolucionControlId,
            esc.ArchivoId,
            "Se mantiene cobertura al 100 % en todas las categorías."), ct);
        Assert.True(aprobarRes.Exito, aprobarRes.Error?.Mensaje);
        Assert.Equal("APROBADO", aprobarRes.Datos!.Estado);

        // Presentar ante la SEPS
        var presentarRes = await servicioInforme.PresentarInforme(new PresentarInformeCalificacionComando(
            Guid.CreateVersion7(),
            elabRes.Datos.InformeCalificacionId,
            new DateOnly(2027, 1, 15)), ct);
        Assert.True(presentarRes.Exito, presentarRes.Error?.Mensaje);
        Assert.Equal("PRESENTADO", presentarRes.Datos!.Estado);
        Assert.Equal(new DateOnly(2027, 1, 15), presentarRes.Datos.FechaPresentacion);

        // CA-5: bitácora íntegra
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-100/CA-2")]
    [Trait("Criterio", "SCRUM-100/CA-3")]
    public async Task AprobarInforme_SinAsientoDeAjusteOConOrganoInvertido_RechazaConCodigoFuncional()
    {
        var esc = SembrarEscenarioConDeficit();
        var (servicioOtros, servicioInforme) = CrearServicios();

        var ct = TestContext.Current.CancellationToken;
        using var ambito = EstablecerSesion(esc.Contador);

        var calRes = await servicioOtros.CalificarActivo(new CalificarOtroActivoComando(
            Guid.CreateVersion7(),
            FechaCorteQ4,
            MotorCalificacion.TipoActivoCuentaPorCobrar,
            CuentaCxc160310,
            SaldoCentavos: 100_000L,
            DiasMora: 90,
            FechaExigibilidad: new DateOnly(2026, 10, 2),
            Referencia: "CXC-SIN-AJUSTE",
            ProvisionConstituidaManualCentavos: 5_000L), ct);
        Assert.True(calRes.Exito, calRes.Error?.Mensaje);

        var elabRes = await servicioInforme.ElaborarInforme(new ElaborarInformeCalificacionComando(
            Guid.CreateVersion7(),
            FechaCorteQ4,
            GenerarAsientoAjuste: false), ct);
        Assert.True(elabRes.Exito, elabRes.Error?.Mensaje);
        Assert.Null(elabRes.Datos!.AsientoId);

        // CA-2: Falta asiento de ajuste → E-CRE-014
        var sinAjuste = await servicioInforme.AprobarInforme(new AprobarInformeCalificacionComando(
            Guid.CreateVersion7(),
            elabRes.Datos.InformeCalificacionId,
            esc.RepresentanteDignatarioId,
            esc.ResolucionDirectivoId,
            esc.ResolucionControlId,
            esc.ArchivoId,
            "Recomendación sin asiento de ajuste."), ct);
        Assert.True(sinAjuste.EsFallo);
        Assert.Equal(CodigosError.Cre014, sinAjuste.Error!.Codigo);

        // CA-3: Resoluciones invertidas (CONTROL donde va DIRECTIVO) → E-CRE-013
        var organosInvertidos = await servicioInforme.AprobarInforme(new AprobarInformeCalificacionComando(
            Guid.CreateVersion7(),
            elabRes.Datos.InformeCalificacionId,
            esc.RepresentanteDignatarioId,
            esc.ResolucionControlId,
            esc.ResolucionDirectivoId,
            esc.ArchivoId,
            "Resoluciones invertidas."), ct);
        Assert.True(organosInvertidos.EsFallo);
        Assert.Equal(CodigosError.Cre013, organosInvertidos.Error!.Codigo);
    }

    private (ServicioCalificarOtrosActivosDeRiesgo, ServicioElaborarInformeDeCalificacion) CrearServicios()
    {
        var sesion = new SesionActual();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => sesion.SesionId ?? SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(udt, traductor);
        var repo = new RiesgoYProvisionesRepositorio();
        var asientos = new AsientoContableRepositorio();
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));
        var sesiones = new SesionUsuarioRepositorio();

        return (
            new ServicioCalificarOtrosActivosDeRiesgo(ejecutor, repo, asientos, parametros, sesiones, sesion),
            new ServicioElaborarInformeDeCalificacion(ejecutor, udt, repo, asientos, parametros, sesiones, sesion));
    }

    private EscenarioSembrado SembrarEscenarioConDeficit()
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var suf = Guid.CreateVersion7().ToString("N")[^6..];
        var personaContadorId = Guid.CreateVersion7();
        var usuarioContadorId = Guid.CreateVersion7();
        var sesionContadorId = Guid.CreateVersion7();
        var personaRepId = Guid.CreateVersion7();
        var socioRepId = Guid.CreateVersion7();
        var organoDirectivoId = Guid.CreateVersion7();
        var organoControlId = Guid.CreateVersion7();
        var sesionDirectivoId = Guid.CreateVersion7();
        var sesionControlId = Guid.CreateVersion7();
        var resolucionDirectivoId = Guid.CreateVersion7();
        var resolucionControlId = Guid.CreateVersion7();
        var dignatarioRepId = Guid.CreateVersion7();
        var archivoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pCont, 'N', 'C', @idCont, 'Contador', 'D73',
                '1989-01-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T00:00:00.000Z'
            ), (
                @pRep, 'N', 'C', @idRep, 'Representante', 'Legal',
                '1980-04-15', 'F', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 250000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@uCont, @pCont, @nomCont, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@uCont, @rolId, '2025-01-01', @uSis);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sCont, @uCont, '2026-12-31T09:00:00.000Z', '127.0.0.1', 'ESTACION-CONTABILIDAD', 'EXITO', @huellaToken);

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @p1, 0), (@rolId, @p2, 0);

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioRep, @pRep, @numSocioRep, '2023-01-10', 'ACTIVO', 1);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@orgDir, 'DIRECTIVO', 0, 'SOCIOS'),
                   (@orgCtl, 'CONTROL', 0, 'SOCIOS');

            INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
            VALUES (@digRep, @orgDir, @socioRep, 'REPRESENTANTE_LEGAL', 'PRINCIPAL', '2025-01-01');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesDir, @orgDir, 'ORDINARIA', 'PRESENCIAL', '2026-12-31T10:00:00.000Z', 5, 5, 1, 1),
                   (@sesCtl, @orgCtl, 'ORDINARIA', 'PRESENCIAL', '2026-12-31T11:00:00.000Z', 3, 3, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resDir, @sesDir, @numResDir, 'OTRA', 'Aprobación informe calificación directivo', 5, 0, 0, 0),
                   (@resCtl, @sesCtl, @numResCtl, 'OTRA', 'Aprobación informe calificación control', 3, 0, 0, 0);

            INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_por, politica_retencion_id)
            VALUES (@archId, 'informe-q4-2026.pdf', 'INFORME', 'INTERNA', @huellaArch, 4096, @uSis, @polRet);
            """,
            new
            {
                pCont = personaContadorId.ToString("D"),
                idCont = "1710000001",
                pRep = personaRepId.ToString("D"),
                idRep = "1710000002",
                uCont = usuarioContadorId.ToString("D"),
                nomCont = $"contador.d73.{suf}",
                rolId = IdRolContador.ToString("D"),
                uSis = UsuarioSistema.ToString("D"),
                sCont = sesionContadorId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                p1 = ServicioCalificarOtrosActivosDeRiesgo.PermisoCalificarOtrosActivos,
                p2 = ServicioElaborarInformeDeCalificacion.PermisoElaborarInforme,
                socioRep = socioRepId.ToString("D"),
                numSocioRep = $"SOC-REP-{suf}",
                orgDir = organoDirectivoId.ToString("D"),
                orgCtl = organoControlId.ToString("D"),
                digRep = dignatarioRepId.ToString("D"),
                sesDir = sesionDirectivoId.ToString("D"),
                sesCtl = sesionControlId.ToString("D"),
                resDir = resolucionDirectivoId.ToString("D"),
                resCtl = resolucionControlId.ToString("D"),
                numResDir = $"RES-DIR-D73-{suf}",
                numResCtl = $"RES-CTL-D73-{suf}",
                archId = archivoId.ToString("D"),
                huellaArch = new string('a', 64),
                polRet = PoliticaRetencionDigitalId.ToString("D"),
            },
            tx);

        var ejercicioId = cn.QuerySingleOrDefault<string?>(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1;",
            transaction: tx);
        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            cn.Execute("INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, 2026, 'ABIERTO');", new { id = ejercicioId }, tx);
        }

        var periodoId = cn.QuerySingleOrDefault<string?>(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = 12 LIMIT 1;",
            new { ejercicioId },
            tx);
        if (periodoId is null)
        {
            cn.Execute(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, 12, 'ABIERTO');",
                new { id = Guid.CreateVersion7().ToString("D"), ejercicioId },
                tx);
        }

        tx.Commit();
        return new EscenarioSembrado(
            new UsuarioSembrado(usuarioContadorId, sesionContadorId, $"contador.d73.{suf}"),
            dignatarioRepId,
            resolucionDirectivoId,
            resolucionControlId,
            archivoId);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [ServicioElaborarInformeDeCalificacion.RolContador]);

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);
    private sealed record EscenarioSembrado(
        UsuarioSembrado Contador,
        Guid RepresentanteDignatarioId,
        Guid ResolucionDirectivoId,
        Guid ResolucionControlId,
        Guid ArchivoId);
}
