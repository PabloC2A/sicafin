using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Dominio.Socios;
using Xunit;

namespace SICAFIN.Pruebas.Dominio.ControlAcceso;

public sealed class IntegridadIdentidadPruebas
{
    private static readonly DateOnly Fecha = new(2026, 1, 1);
    private static readonly DateTimeOffset Ahora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("DIAS")]
    [InlineData("DIAS_TERMINO")]
    public void PlazoFueraDelCalendario_DevuelveErrorEnAmbosProcedimientos(string unidad)
    {
        var incidente = IncidenteSeguridad.CalcularFechaLimite(DateOnly.MaxValue, 1, unidad);
        var derecho = SolicitudDerechoDatos.CalcularFechaLimite(DateOnly.MaxValue, 1, unidad);

        Assert.Equal("E-REG-PARAMETRO-PLAZO", incidente.Error.Codigo);
        Assert.Equal(incidente.Error.Codigo, derecho.Error.Codigo);
    }

    [Fact]
    public void CierreImpideReabrirIncidenteOModificarNotificaciones()
    {
        var incidente = IncidenteSeguridad.Registrar(Guid.CreateVersion7(), Ahora, Ahora,
            TipoIncidenteSeguridad.Perdida, true, 0, "Contención").Valor;
        Assert.True(incidente.MarcarRiesgoImprobable("Dispositivo cifrado").EsExito);
        Assert.True(incidente.CerrarConMedidasCorrectivas("Cierre").EsExito);

        Assert.Equal("E-AUD-INCIDENTE-CERRADO", incidente.RegistrarContencion("Otra").Error.Codigo);
        Assert.True(incidente.NotificarSeps(Ahora).EsFallo);
        Assert.True(incidente.MarcarRiesgoImprobable("Otro motivo").EsFallo);
        Assert.True(incidente.CerrarConMedidasCorrectivas("Otro cierre").EsFallo);
        Assert.Equal("Cierre", incidente.Medidas);
        Assert.Null(incidente.NotificadoSepsUtc);
    }

    [Fact]
    public void ResultadoNoDefinido_NoMarcaSolicitudRespondida()
    {
        var solicitud = SolicitudDerechoDatos.Registrar(Guid.CreateVersion7(), Guid.CreateVersion7(),
            DerechoTitular.Portabilidad, Ahora, Fecha).Valor;

        Assert.Equal("E-AUD-RESULTADO-INVALIDO",
            solicitud.Responder(Ahora, (ResultadoSolicitudDerecho)100, "Respuesta", false).Error.Codigo);
        Assert.False(solicitud.EstaRespondida);
        Assert.False(solicitud.EstaDentroDePlazo(default));
    }

    [Fact]
    public void AsignacionesSeparadas_ConservanVigenciasYNoSeExtiendenAlRetirar()
    {
        var actor = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        var usuario = new Usuario(Guid.CreateVersion7(), Guid.CreateVersion7(), "usuario",
            "$argon2id$v=19$prueba", false, EstadoUsuario.Activo, Fecha, null, true);
        var incompatibles = new HashSet<Guid>();
        var primera = usuario.AsignarRol(rol, Fecha, Fecha, actor, incompatibles).Valor;

        Assert.True(usuario.AsignarRol(rol, Fecha.AddDays(2), null, actor, incompatibles).EsExito);
        Assert.Equal(2, usuario.AsignacionesRol.Count);
        Assert.Equal(CodigosError.Dat006,
            usuario.AsignarRol(rol, Fecha.AddDays(4), null, actor, incompatibles).Error.Codigo);
        Assert.Equal(Fecha.AddDays(2), usuario.RetirarRol(rol, Fecha.AddDays(3)).Valor.Desde);
        Assert.True(usuario.RetirarRol(rol, Fecha.AddDays(4)).EsFallo);
        Assert.Equal(primera, usuario.AsignacionesRol[0]);
        Assert.Equal(Fecha.AddDays(3), usuario.AsignacionesRol[1].Hasta);
    }

    [Fact]
    public void DobleFirma_RevalidaAprobadorYCronologiaAlEjecutar()
    {
        var solicitud = new SolicitudAprobacion(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            "APROBADA", Ahora, Ahora.AddMinutes(1), Guid.CreateVersion7());

        Assert.Equal("E-AUD-FECHA", solicitud.ValidarParaEjecucion(Ahora).Error.Codigo);
        Assert.True(solicitud.ValidarParaEjecucion(Ahora.AddMinutes(2), TimeSpan.Zero).EsFallo);
        var invalida = solicitud with { AprobadorId = solicitud.SolicitanteId };
        Assert.Equal("E-AUD-AUTOAPROBACION", invalida.ValidarParaEjecucion(Ahora.AddMinutes(2)).Error.Codigo);
    }

    [Fact]
    public void SeguimientoParcial_ExigeCorrespondenciaEntreVerificadorYRoles()
    {
        var plan = PlanAccion.Crear(Guid.CreateVersion7(), "Verificar", Guid.CreateVersion7()).Valor;
        var verificador = Guid.CreateVersion7();

        Assert.Equal(Auditor.CodigoErrorIndependencia, plan.Seguir(Fecha, "PARCIAL", verificador).Error.Codigo);
        Assert.True(plan.Seguir(Fecha, "PARCIAL", null, ["AUDITOR"]).EsFallo);
        Assert.True(plan.Seguir(Fecha, "PARCIAL", verificador, [" auditor "]).EsExito);
    }

    [Theory]
    [InlineData("../respaldo.pdf", 1, "E-CMP-NOMBRE-ARCHIVO")]
    [InlineData("respaldo.pdf", -1, "E-CMP-TAMANO-INCONSISTENTE")]
    public void RespaldoFirmado_RechazaRutaOTamanoInvalido(string nombre, long tamano, string codigo)
    {
        var archivo = ArchivoDigital.CrearValidandoContenido(Guid.CreateVersion7(), nombre, "ACTA", "INTERNA",
            null, tamano, [1], Ahora, Guid.CreateVersion7(), Guid.CreateVersion7());

        Assert.Equal(codigo, archivo.Error.Codigo);
    }

    [Fact]
    public void Consentimiento_RespetaRevocacionAunqueLleguePrimeroYDescartaRetroactividad()
    {
        var personaId = Guid.CreateVersion7();
        var inicial = ConsentimientoDatos.CrearOtorgamiento(Guid.CreateVersion7(), personaId, "Avisos",
            Ahora, Guid.CreateVersion7()).Valor;
        var revocacion = ConsentimientoDatos.CrearRevocatoria(Guid.CreateVersion7(), personaId, "Avisos",
            Ahora.AddDays(2)).Valor;
        var persona = Persona.Reconstruir(personaId, "N", "P", "ABC", "Ana", "Ruiz", null, [revocacion, inicial]);

        Assert.False(persona.TieneConsentimientoVigente("avisos"));
        Assert.Equal("E-PER-FECHA-CONSENTIMIENTO",
            persona.OtorgarConsentimiento(Guid.CreateVersion7(), "Avisos", Ahora.AddDays(1), Guid.CreateVersion7()).Error.Codigo);
        Assert.Equal(2, persona.Consentimientos.Count);
        Assert.True(persona.OtorgarConsentimiento(Guid.CreateVersion7(), "Avisos", Ahora.AddDays(3), Guid.CreateVersion7()).EsExito);
    }

    [Fact]
    public void Historial_AdmiteResolucionConVersionCeroYRechazaCausaDesconocida()
    {
        var resolucion = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var alta = HistorialEstadoSocio.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), EstadoSocio.Activo,
            EstadoSocio.Activo, CausaCambioEstadoSocio.Admision, Fecha, Fecha, resolucion);
        Assert.Equal(resolucion, alta.Valor.ResolucionId);
        Assert.True(HistorialEstadoSocio.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), EstadoSocio.Activo,
            EstadoSocio.Retirado, (CausaCambioEstadoSocio)99, Fecha, Fecha, null).EsFallo);
    }

    [Fact]
    public void CargoConSobrepago_NoSeReconstituyeConSaldoCero()
    {
        var cargo = CargoSocio.Reconstruir(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            null, Fecha, 100, 101, EstadoCargoSocio.Pagado);

        Assert.Equal("E-GOB-CARGO-MONTO-INVALIDO", cargo.Error.Codigo);
    }

    [Fact]
    public void Sello_RechazaUnaHuellaAnteriorInvalidaAntesDeMarcarEventos()
    {
        var evento = new EventoBitacora(2, Guid.CreateVersion7(), Guid.CreateVersion7(), Ahora, "tabla", "1",
            "INSERT", null, null, null, "rota", new string('a', 64), null);

        Assert.Equal(CodigosError.Aud008, SelloBitacora.SellarEventos(Guid.CreateVersion7(), Fecha, [evento]).Error.Codigo);
        Assert.Null(evento.SelloId);
    }
}
