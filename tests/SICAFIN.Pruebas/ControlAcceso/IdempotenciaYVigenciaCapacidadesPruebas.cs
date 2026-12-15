using Dapper;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

/// <summary>
/// Pruebas de Ola 1 (P0): idempotencia canónica completa (fuentes multifuente y autorización externa),
/// vigencia temporal de capacidades institucionales, bloqueo transversal por permiso y bitácora en
/// <c>doc_politica_institucional</c>.
/// </summary>
public sealed class IdempotenciaYVigenciaCapacidadesPruebas : BaseDePrueba
{
    public IdempotenciaYVigenciaCapacidadesPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public void HuellaCanonica_CobroMultifuente_DistingueDistribucionDeFuentesConMismoMontoTotal()
    {
        var creditoId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var cuentaAhorroId = Guid.CreateVersion7();
        var comandoId = Guid.CreateVersion7();

        var ordenA = new CobrarCuotaDeCreditoComando(
            ComandoId: comandoId,
            CreditoId: creditoId,
            NumeroOperacion: "CRE-001",
            MontoCentavos: 5_500,
            TurnoId: turnoId,
            CanalCodigo: "VENTANILLA",
            Fuentes:
            [
                new FuentePagoEntrada("EFECTIVO", 2_000, null),
                new FuentePagoEntrada("AHORRO", 3_500, cuentaAhorroId),
            ]);

        var ordenB = ordenA with
        {
            Fuentes =
            [
                new FuentePagoEntrada("EFECTIVO", 3_000, null),
                new FuentePagoEntrada("AHORRO", 2_500, cuentaAhorroId),
            ],
        };

        var huellaA = HuellaCanonicaComando.Calcular(ordenA);
        var huellaB = HuellaCanonicaComando.Calcular(ordenB);

        Assert.NotEqual(huellaA, huellaB);

        // Cambiar únicamente ComandoId NO debe cambiar la huella del payload económico
        var huellaOtroComandoId = HuellaCanonicaComando.Calcular(ordenA with { ComandoId = Guid.CreateVersion7() });
        Assert.Equal(huellaA, huellaOtroComandoId);
    }

    [Fact]
    public void HuellaCanonica_AdmitirSocio_DistingueAutorizacionExternaId()
    {
        var comandoId = Guid.CreateVersion7();
        var personaId = Guid.CreateVersion7();
        var vinculoId = Guid.CreateVersion7();

        var admisionA = new AdmitirSocioComando(
            ComandoId: comandoId,
            PersonaId: personaId,
            ResolucionId: Guid.Empty,
            VinculoId: vinculoId,
            CertificadoPorDignatarioId: null,
            DescripcionEvidencia: "Acta 015-2026",
            FechaSolicitud: new DateOnly(2026, 12, 14),
            EsFundador: false,
            Solicitud: null,
            Evidencia: null,
            AutorizacionExternaId: Guid.CreateVersion7());

        var admisionB = admisionA with { AutorizacionExternaId = Guid.CreateVersion7() };

        Assert.NotEqual(
            HuellaCanonicaComando.Calcular(admisionA),
            HuellaCanonicaComando.Calcular(admisionB));
    }

    [Fact]
    public void CapacidadInstitucional_VigenciaFutura_BloqueaEscrituraYConsultaAntesDeVigenteDesde()
    {
        var capFutura = CapacidadInstitucional.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            CodigosCapacidad.Aportaciones,
            "Certificados de aportación",
            CategoriaCapacidad.Configurable,
            puedeDeshabilitarse: true,
            permiteModalidadExterna: false,
            "Aportaciones patrimoniales",
            EstadoCapacidadInstitucional.Activa,
            ModalidadCapacidad.Interna,
            vigenteDesde: new DateOnly(2027, 1, 1),
            vigenteHasta: null,
            motivoCambio: null,
            actualizadoPor: null,
            actualizadoEn: DateTimeOffset.UtcNow);

        var hoyOperativo = new DateOnly(2026, 12, 14);
        var diaInicio = new DateOnly(2027, 1, 1);

        Assert.False(capFutura.PermiteOperacionEscrituraEn(hoyOperativo));
        Assert.False(capFutura.PermiteConsultaEn(hoyOperativo));
        Assert.True(capFutura.PermiteOperacionEscrituraEn(diaInicio));
        Assert.True(capFutura.PermiteConsultaEn(diaInicio));

        var filtradasHoy = EvaluadorCapacidadInstitucional.FiltrarCapacidadesSesion(
            ["d15.gestionar_aportaciones", "d1.depositar_ahorro"],
            [capFutura],
            hoyOperativo);
        Assert.DoesNotContain("d15.gestionar_aportaciones", filtradasHoy);
        Assert.Contains("d1.depositar_ahorro", filtradasHoy);

        var filtradas2027 = EvaluadorCapacidadInstitucional.FiltrarCapacidadesSesion(
            ["d15.gestionar_aportaciones", "d1.depositar_ahorro"],
            [capFutura],
            diaInicio);
        Assert.Contains("d15.gestionar_aportaciones", filtradas2027);
    }

    [Fact]
    public async Task EvaluadorCapacidad_ExigirPermisoHabilitadoPorCapacidad_BloqueaModulosExternosDeshabilitados()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var evaluador = new EvaluadorCapacidadInstitucional(new CapacidadInstitucionalRepositorio(new ConsultaSql(fabrica)));
        var fecha = new DateOnly(2026, 12, 14);

        var resGob = await evaluador.ExigirPermisoHabilitadoPorCapacidad("d4.registrar_sesion_y_resoluciones", fecha, ct: ct);
        Assert.True(resGob.EsFallo);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", resGob.Error.Codigo);

        var resAud = await evaluador.ExigirPermisoHabilitadoPorCapacidad("d14.planificar_y_ejecutar_auditoria", fecha, ct: ct);
        Assert.True(resAud.EsFallo);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", resAud.Error.Codigo);

        var resNorma = await evaluador.ExigirPermisoHabilitadoPorCapacidad("d12.registrar_norma_y_obligaciones", fecha, ct: ct);
        Assert.True(resNorma.EsFallo);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", resNorma.Error.Codigo);

        var resNucleo = await evaluador.ExigirPermisoHabilitadoPorCapacidad("d1.depositar_ahorro", fecha, ct: ct);
        Assert.True(resNucleo.EsExito);
    }

    [Fact]
    public async Task DocPoliticaInstitucional_InsertYUpdate_RegistranEntradaEnBitacoraAuditoria()
    {
        var ct = TestContext.Current.CancellationToken;
        var politicaId = Guid.CreateVersion7().ToString("D");

        using var conn = AbrirConexion();
        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO doc_politica_institucional (politica_id, codigo, ambito, nombre, estado)
            VALUES (@id, 'POL-CRE-TEST', 'CREDITO', 'Política de crédito de prueba', 'ACTIVA');
            """,
            new { id = politicaId },
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE doc_politica_institucional
            SET nombre = 'Política de crédito actualizada'
            WHERE politica_id = @id;
            """,
            new { id = politicaId },
            cancellationToken: ct));

        var eventos = await conn.QuerySingleAsync<long>(new CommandDefinition(
            """
            SELECT count(*)
            FROM aud_bitacora_auditoria
            WHERE tabla = 'doc_politica_institucional' AND registro_id = @id;
            """,
            new { id = politicaId },
            cancellationToken: ct));

        Assert.Equal(2, eventos);
    }

    [Fact]
    public async Task CapacidadActivaConVigenciaFutura_EsRechazadaInclusoCuandoEvaluadorSeInvocaSinFechaExplicita()
    {
        var ct = TestContext.Current.CancellationToken;
        var hoy = new DateOnly(2026, 12, 14);
        var proximoMes = new DateOnly(2027, 1, 15);

        using (var conn = AbrirConexion())
        {
            await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE cfg_capacidad_institucion
                SET estado = 'ACTIVA',
                    modalidad = 'INTERNA',
                    vigente_desde = @proximoMes,
                    vigente_hasta = NULL
                WHERE capacidad_id = (SELECT capacidad_id FROM cfg_capacidad WHERE codigo = 'NOMINA');
                """,
                new { proximoMes = proximoMes.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
                cancellationToken: ct));
        }

        var fabrica = CrearFabricaOperativaConSesionActual();
        var repo = new CapacidadInstitucionalRepositorio(new ConsultaSql(fabrica));
        var relojHoy = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(
            new DateTimeOffset(hoy.Year, hoy.Month, hoy.Day, 15, 0, 0, TimeSpan.Zero));
        var evaluador = new EvaluadorCapacidadInstitucional(repo, relojHoy);

        // 1. Invocación SIN fecha explícita (como ServicioLiquidarRolDePagos): debe rechazar hoy
        var rechazoSinFecha = await evaluador.ExigirOperacionPermitida(CodigosCapacidad.Nomina, ct);
        Assert.True(rechazoSinFecha.EsFallo);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", rechazoSinFecha.Error.Codigo);

        // 2. Invocación con fecha explícita del próximo mes: debe permitir
        var permitidoEnVigencia = await evaluador.ExigirOperacionPermitida(CodigosCapacidad.Nomina, proximoMes, ct);
        Assert.True(permitidoEnVigencia.EsExito, permitidoEnVigencia.EsFallo ? permitidoEnVigencia.Error.Mensaje : null);
    }
}
