using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Bitacora;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.ControlAcceso;

using SICAFIN.Dominio.Gobierno;

using SICAFIN.Dominio.Identidad;

using SICAFIN.Dominio.PrevencionLavado;

using Xunit;

namespace SICAFIN.Pruebas.Dominio.ControlAcceso;

public sealed class IntegridadControlYSeguridadPruebas
{
    [Fact]
    public void SolicitudAprobacion_BloqueaUsuarioSistemaYControlaExpiracionYConsumo()
    {
        var ahora = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
        var solicitud = new SolicitudAprobacion(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            "PENDIENTE",
            ahora,
            null,
            Guid.CreateVersion7());

        // La cuenta técnica del sistema jamás puede aprobar doble firma humana.
        var autoSistema = solicitud.Aprobar(Usuario.UsuarioSistemaId, ahora.AddMinutes(1));
        Assert.True(autoSistema.EsFallo);
        Assert.Equal("E-AUD-AUTOAPROBACION", autoSistema.Error.Codigo);

        // Aprobación válida por supervisor humano.
        var aprobadaRes = solicitud.Aprobar(Guid.CreateVersion7(), ahora.AddMinutes(2));
        Assert.True(aprobadaRes.EsExito);
        var aprobada = aprobadaRes.Valor;

        Assert.True(aprobada.ValidarParaEjecucion(ahora.AddMinutes(5), TimeSpan.FromMinutes(30), yaConsumida: false).EsExito);

        // Rechaza reuso.
        var reusada = aprobada.ValidarParaEjecucion(ahora.AddMinutes(5), TimeSpan.FromMinutes(30), yaConsumida: true);
        Assert.True(reusada.EsFallo);
        Assert.Equal("E-AUD-CONSUMIDA", reusada.Error.Codigo);

        // Rechaza expiración.
        var expirada = aprobada.ValidarParaEjecucion(ahora.AddHours(2), TimeSpan.FromMinutes(30), yaConsumida: false);
        Assert.True(expirada.EsFallo);
        Assert.Equal("E-AUD-EXPIRADA", expirada.Error.Codigo);
    }

    [Fact]
    public void SelloBitacora_RechazaHuecosDeSecuenciaYCadenaRota()
    {
        var selloId = Guid.CreateVersion7();
        var fecha = new DateOnly(2026, 6, 1);
        var hash1 = new string('1', 64);
        var hash2 = new string('2', 64);
        var hash3 = new string('3', 64);

        var usuario = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var ev1 = new EventoBitacora(1, usuario, sesion, DateTimeOffset.UtcNow, "tes_transaccion", "r1", "INSERT", null, null, null, null, hash1, null);
        var ev3ConHueco = new EventoBitacora(3, usuario, sesion, DateTimeOffset.UtcNow, "tes_transaccion", "r3", "INSERT", null, null, null, hash2, hash3, null);

        // Sellar un rango con hueco (falta el evento 2) debe fallar con E-AUD-008.
        var crearConHueco = SelloBitacora.SellarEventos(selloId, fecha, [ev1, ev3ConHueco]);
        Assert.True(crearConHueco.EsFallo);
        Assert.Equal(CodigosError.Aud008, crearConHueco.Error.Codigo);

        // Eventos contiguos pero con HashAnterior roto en VerificarIntegridad.
        var ev1Sellado = new EventoBitacora(1, usuario, sesion, DateTimeOffset.UtcNow, "tes_transaccion", "r1", "INSERT", null, null, null, null, hash1, selloId);
        var ev2CadenaRota = new EventoBitacora(2, usuario, sesion, DateTimeOffset.UtcNow, "tes_transaccion", "r2", "INSERT", null, null, null, new string('f', 64), hash2, selloId);
        var hashRaiz = SelloBitacora.CalcularHashRaiz(fecha, [ev1Sellado, ev2CadenaRota]);
        var selloReconstruido = SelloBitacora.Reconstruir(selloId, fecha, 1, 2, hashRaiz, null);

        Assert.False(selloReconstruido.VerificarIntegridad([ev1Sellado, ev2CadenaRota]));
    }

    [Fact]
    public void AuditorYPlanAccion_RechazanRolesVaciosYOmisionDeRolesAlCerrar()
    {
        // Lista de roles vacía no acredita independencia de auditor.
        var sinRoles = Auditor.ValidarIndependencia([]);
        Assert.True(sinRoles.EsFallo);
        Assert.Equal(Auditor.CodigoErrorIndependencia, sinRoles.Error.Codigo);

        Assert.True(Auditor.ValidarIndependencia(["AUDITOR"]).EsExito);
        Assert.True(Auditor.ValidarIndependencia(["AUDITOR", "CAJERO"]).EsFallo);

        var responsable = Guid.CreateVersion7();
        var verificador = Guid.CreateVersion7();
        var plan = PlanAccion.Crear(
            Guid.CreateVersion7(),
            "Corregir control de bóveda",
            responsable,
            new DateOnly(2026, 7, 1)).Valor;

        // Cerrar como CUMPLIDO sin pasar rolesVerificador debe fallar.
        var cierreSinRoles = plan.Seguir(new DateOnly(2026, 6, 15), SeguimientoPlanAccion.AvanceCumplido, verificador, rolesVerificador: null);
        Assert.True(cierreSinRoles.EsFallo);
        Assert.Equal(Auditor.CodigoErrorIndependencia, cierreSinRoles.Error.Codigo);

        // Con rol AUDITOR exclusivo sí permite cerrar.
        var cierreValido = plan.Seguir(new DateOnly(2026, 6, 15), SeguimientoPlanAccion.AvanceCumplido, verificador, rolesVerificador: ["AUDITOR"]);
        Assert.True(cierreValido.EsExito);
    }

    [Fact]
    public void SesionYRelacionPersona_ValidanVotacionMinimaYPorcentajeAcotado()
    {
        var sesion = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 1, 11, 0, 0, TimeSpan.Zero),
            sociosHabilitados: 3,
            presentes: 3,
            convocatoriaNumero: 1).Valor;

        // Resolución de crédito con 0 votos debe rechazarse.
        var sinVotos = sesion.AdoptarResolucionCredito(
            Guid.CreateVersion7(),
            "RES-CRE-001",
            "Se aprueba solicitud",
            votosFavor: 0,
            votosContra: 0,
            abstenciones: 0);
        Assert.True(sinVotos.EsFallo);
        Assert.Equal("E-GOB-SIN-VOTACION", sinVotos.Error.Codigo);

        // RelacionPersona rechaza porcentajes negativos o mayores a 100 % (1 000 000 millonésimas).
        var negRes = RelacionPersona.Crear(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            grado: null, porcentajeMillonesimas: -1, new DateOnly(2026, 1, 1), null);
        Assert.True(negRes.EsFallo);

        var excesoRes = RelacionPersona.Crear(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            grado: null, porcentajeMillonesimas: Tasa.CienPorCientoMillonesimas + 1, new DateOnly(2026, 1, 1), null);
        Assert.True(excesoRes.EsFallo);
    }

    [Fact]
    public void FactorRiesgoYContraparte_AlineanEscalaDePesosYEvitanRechazoPorRedondeo()
    {
        // FactorRiesgo rechaza peso > 1_000_000 y Guid.Empty.
        Assert.True(FactorRiesgo.Crear(Guid.Empty, DimensionFactorRiesgo.Contraparte, "Factor", Tasa.DePorcentaje(50m), 1).EsFallo);
        Assert.True(FactorRiesgo.Crear(Guid.CreateVersion7(), DimensionFactorRiesgo.Contraparte, "Factor", Tasa.DeMillonesimas(1_000_001L), 1).EsFallo);
        Assert.True(FactorRiesgo.Crear(Guid.CreateVersion7(), DimensionFactorRiesgo.Contraparte, "Factor", Tasa.CienPorCiento, 1).EsExito);

        // Contraparte.Perfilar con 3 factores al máximo (1_000_000) y pesos [333_333, 333_333, 333_334]:
        // suma exacta = 1_000_000, sin rechazo espurio por redondeo por factor.
        var contraparte = Contraparte.Reconstituir(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "SOCIO", "BAJO", 12, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), null);
        var perfilRes = contraparte.Perfilar(
            new DateOnly(2026, 6, 1),
            1,
            [
                (Guid.CreateVersion7(), 1_000_000L, 1_000_000L, 333_333L),
                (Guid.CreateVersion7(), 1_000_000L, 1_000_000L, 333_333L),
                (Guid.CreateVersion7(), 1_000_000L, 1_000_000L, 333_334L),
            ]);

        Assert.True(perfilRes.EsExito, perfilRes.EsFallo ? perfilRes.Error.Mensaje : null);
        Assert.Equal(1_000_000L, perfilRes.Valor.PuntajeTotal);
        Assert.Equal("ALTO", perfilRes.Valor.Nivel);

        // Fecha default en Perfilar debe rechazarse.
        Assert.True(contraparte.Perfilar(default, 1, [(Guid.CreateVersion7(), 0L, 0L, 1_000_000L)]).EsFallo);
    }
}
