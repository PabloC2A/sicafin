using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D3;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-40")]
public sealed class ConsentimientoDatosAutorizacionPruebas : BaseDePrueba
{
    private static readonly Guid RolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid PoliticaRetencionId = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public async Task OtorgarConsentimiento_SinPermisoDeSecretaria_RechazaSinPersistirConsentimientoNiRespaldo()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Socios#2026");

        var (personaTitularId, _, _) = PrepararEscenarioBase(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConsentimientos = CrearServicioConsentimientos(reloj);

        var sesionSinPermiso = await IniciarSesionAsync(servicioLogin, "cajero.socios", "Clave!Socios#2026", ct);
        var huella = new string('1', 64);

        using (SesionActual.Establecer(sesionSinPermiso.UsuarioId, sesionSinPermiso.NombreUsuario, sesionSinPermiso.SesionUsuarioId, sesionSinPermiso.Roles))
        {
            var resultado = await servicioConsentimientos.OtorgarConsentimiento(
                new OtorgarConsentimientoComando(
                    Guid.CreateVersion7(),
                    personaTitularId,
                    "Evaluación crediticia y ahorro",
                    new DatosArchivoRespaldo(
                        "consentimiento-no-autorizado.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        huella,
                        1024,
                        PoliticaRetencionId)),
                ct);

            Assert.True(resultado.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", resultado.Error.Codigo);
        }

        Assert.Equal(0L, ContarConsentimientos(personaTitularId));
        Assert.Equal(0L, ContarArchivosPorHuella(huella));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-2")]
    public async Task RevocarConsentimiento_SinPermisoDeSecretaria_RechazaSinAlterarConsentimientoNiGuardarRespaldo()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 15, 30, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Socios#2026");

        var (personaTitularId, secretarioId, _) = PrepararEscenarioBase(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConsentimientos = CrearServicioConsentimientos(reloj);
        await ProvisionarPermisoSecretariaViaAdministracionAsync(reloj, derivador, servicioLogin, secretarioId, ct);

        var sesionSecretario = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Socios#2026", ct);
        var sesionSinPermiso = await IniciarSesionAsync(servicioLogin, "cajero.socios", "Clave!Socios#2026", ct);

        using (SesionActual.Establecer(sesionSecretario.UsuarioId, sesionSecretario.NombreUsuario, sesionSecretario.SesionUsuarioId, sesionSecretario.Roles))
        {
            var alta = await servicioConsentimientos.OtorgarConsentimiento(
                new OtorgarConsentimientoComando(
                    Guid.CreateVersion7(),
                    personaTitularId,
                    "Notificaciones operativas",
                    new DatosArchivoRespaldo(
                        "consentimiento-inicial.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        string.Empty,
                        0,
                        PoliticaRetencionId,
                        Contenido: Encoding.UTF8.GetBytes("respaldo inicial firmado"))),
                ct);
            Assert.True(alta.EsExito, alta.EsFallo ? alta.Error.Mensaje : string.Empty);
        }

        var huellaRespaldoNoAutorizado = new string('2', 64);
        using (SesionActual.Establecer(sesionSinPermiso.UsuarioId, sesionSinPermiso.NombreUsuario, sesionSinPermiso.SesionUsuarioId, sesionSinPermiso.Roles))
        {
            var revocatoria = await servicioConsentimientos.RevocarConsentimiento(
                new RevocarConsentimientoComando(
                    Guid.CreateVersion7(),
                    personaTitularId,
                    "Notificaciones operativas",
                    new DatosArchivoRespaldo(
                        "revocatoria-sin-permiso.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        huellaRespaldoNoAutorizado,
                        512,
                        PoliticaRetencionId)),
                ct);

            Assert.True(revocatoria.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", revocatoria.Error.Codigo);
        }

        Assert.Equal(1L, ContarConsentimientos(personaTitularId));
        Assert.Equal(0L, ContarArchivosPorHuella(huellaRespaldoNoAutorizado));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    [Trait("Criterio", "SCRUM-40/CA-2")]
    public async Task OtorgarYRevocarConsentimiento_ConPermisoSecretaria_CompletaFlujoSinBorradoYCadenaIntegra()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 16, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Socios#2026");

        var (personaTitularId, secretarioId, _) = PrepararEscenarioBase(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConsentimientos = CrearServicioConsentimientos(reloj);
        await ProvisionarPermisoSecretariaViaAdministracionAsync(reloj, derivador, servicioLogin, secretarioId, ct);

        var sesionSecretario = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Socios#2026", ct);

        using (SesionActual.Establecer(sesionSecretario.UsuarioId, sesionSecretario.NombreUsuario, sesionSecretario.SesionUsuarioId, sesionSecretario.Roles))
        {
            var otorgamiento = await servicioConsentimientos.OtorgarConsentimiento(
                new OtorgarConsentimientoComando(
                    Guid.CreateVersion7(),
                    personaTitularId,
                    "Evaluación crediticia y ahorro",
                    new DatosArchivoRespaldo(
                        "consentimiento-firmado.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        string.Empty,
                        0,
                        PoliticaRetencionId,
                        Contenido: Encoding.UTF8.GetBytes("consentimiento firmado"))),
                ct);

            Assert.True(otorgamiento.EsExito, otorgamiento.EsFallo ? otorgamiento.Error.Mensaje : string.Empty);
            Assert.True(otorgamiento.Valor.Otorgado);
            Assert.NotNull(otorgamiento.Valor.ArchivoId);

            reloj.Advance(TimeSpan.FromMinutes(5));

            var revocatoria = await servicioConsentimientos.RevocarConsentimiento(
                new RevocarConsentimientoComando(
                    Guid.CreateVersion7(),
                    personaTitularId,
                    "Evaluación crediticia y ahorro",
                    new DatosArchivoRespaldo(
                        "revocatoria-firmada.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        new string('c', 64),
                        1024,
                        PoliticaRetencionId)),
                ct);

            Assert.True(revocatoria.EsExito, revocatoria.EsFallo ? revocatoria.Error.Mensaje : string.Empty);
            Assert.False(revocatoria.Valor.Otorgado);
            Assert.NotNull(revocatoria.Valor.ArchivoId);
        }

        Assert.Equal(2L, ContarConsentimientos(personaTitularId));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    [Trait("Criterio", "SCRUM-40/CA-3")]
    [Trait("Criterio", "SCRUM-40/CA-4")]
    public async Task OtorgarYRevocarConsentimiento_ArchivaRespaldoYLoConservaEnHistorial()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 16, 15, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Socios#2026");

        var (personaTitularId, secretarioId, _) = PrepararEscenarioBase(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConsentimientos = CrearServicioConsentimientos(reloj);
        await ProvisionarPermisoSecretariaViaAdministracionAsync(reloj, derivador, servicioLogin, secretarioId, ct);

        var sesionSecretario = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Socios#2026", ct);
        var sesionSinPermiso = await IniciarSesionAsync(servicioLogin, "cajero.socios", "Clave!Socios#2026", ct);

        var pdfFirmado = Encoding.UTF8.GetBytes("%PDF-1.4\n% Consentimiento LOPDP firmado por titular\n%%EOF\n");
        var huellaEsperada = Convert.ToHexStringLower(SHA256.HashData(pdfFirmado));

        Guid consentimientoId;
        using (SesionActual.Establecer(sesionSecretario.UsuarioId, sesionSecretario.NombreUsuario, sesionSecretario.SesionUsuarioId, sesionSecretario.Roles))
        {
            var comandoOtorgar = new OtorgarConsentimientoComando(
                Guid.CreateVersion7(),
                personaTitularId,
                "Evaluación crediticia y ahorro",
                new DatosArchivoRespaldo(
                    "consentimiento-titular.pdf",
                    "FORMULARIO",
                    "CONFIDENCIAL",
                    string.Empty,
                    0,
                    PoliticaRetencionId,
                    Contenido: pdfFirmado));
            var otorgamiento = await servicioConsentimientos.OtorgarConsentimiento(comandoOtorgar, ct);

            Assert.True(otorgamiento.EsExito, otorgamiento.EsFallo ? otorgamiento.Error.Mensaje : string.Empty);
            Assert.NotNull(otorgamiento.Valor.ArchivoId);
            consentimientoId = otorgamiento.Valor.ConsentimientoId;
            var reenvioOtorgar = await servicioConsentimientos.OtorgarConsentimiento(comandoOtorgar, ct);
            Assert.True(reenvioOtorgar.EsExito, reenvioOtorgar.EsFallo ? reenvioOtorgar.Error.Mensaje : string.Empty);
            Assert.Equal(otorgamiento.Valor, reenvioOtorgar.Valor);
            var otraFinalidad = await servicioConsentimientos.OtorgarConsentimiento(
                comandoOtorgar with { Finalidad = "Notificación distinta" }, ct);
            Assert.True(otraFinalidad.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", otraFinalidad.Error.Codigo);

            var pdfDistinto = Encoding.UTF8.GetBytes("%PDF-1.4\n% Consentimiento LOPDP firmado por usuario\n%%EOF\n");
            var otroRespaldo = await servicioConsentimientos.OtorgarConsentimiento(
                comandoOtorgar with { Respaldo = comandoOtorgar.Respaldo! with { Contenido = pdfDistinto } }, ct);
            Assert.True(otroRespaldo.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", otroRespaldo.Error.Codigo);
            Assert.Equal(1L, ContarConsentimientos(personaTitularId));
            Assert.Equal(0L, ContarArchivosPorHuella(Convert.ToHexStringLower(SHA256.HashData(pdfDistinto))));
            Assert.Equal(1L, ContarArchivosPorHuella(huellaEsperada));

            var historial = await servicioConsentimientos.ConsultarConsentimientosPorPersona(personaTitularId, ct);
            Assert.True(historial.EsExito, historial.EsFallo ? historial.Error.Mensaje : string.Empty);
            var elemento = Assert.Single(historial.Valor);
            Assert.Equal(consentimientoId, elemento.ConsentimientoId);
            Assert.True(elemento.Otorgado);
            Assert.Equal("Evaluación crediticia y ahorro", elemento.Finalidad);
            Assert.Equal(otorgamiento.Valor.ArchivoId, elemento.ArchivoId);
            Assert.Equal("consentimiento-titular.pdf", elemento.NombreArchivo);
            Assert.Equal(huellaEsperada, elemento.Huella);
            Assert.Equal(pdfFirmado.LongLength, elemento.TamanoBytes);

            var respaldoRecuperado = await servicioConsentimientos.ObtenerRespaldoConsentimiento(consentimientoId, ct);
            Assert.True(respaldoRecuperado.EsExito, respaldoRecuperado.EsFallo ? respaldoRecuperado.Error.Mensaje : string.Empty);
            Assert.Equal(otorgamiento.Valor.ArchivoId, respaldoRecuperado.Valor.ArchivoId);
            Assert.Equal("consentimiento-titular.pdf", respaldoRecuperado.Valor.Nombre);
            Assert.Equal("FORMULARIO", respaldoRecuperado.Valor.TipoDocumental);
            Assert.Equal("CONFIDENCIAL", respaldoRecuperado.Valor.Clasificacion);
            Assert.Equal(huellaEsperada, respaldoRecuperado.Valor.Huella);
            Assert.Equal(pdfFirmado, respaldoRecuperado.Valor.Contenido);

            reloj.Advance(TimeSpan.FromMinutes(5));
            var comandoRevocar = new RevocarConsentimientoComando(
                Guid.CreateVersion7(), personaTitularId, "Evaluación crediticia y ahorro");
            var revocatoria = await servicioConsentimientos.RevocarConsentimiento(comandoRevocar, ct);
            Assert.True(revocatoria.EsExito, revocatoria.EsFallo ? revocatoria.Error.Mensaje : string.Empty);
            Assert.False(revocatoria.Valor.Otorgado);
            Assert.Null(revocatoria.Valor.ArchivoId);
            var reenvioRevocar = await servicioConsentimientos.RevocarConsentimiento(comandoRevocar, ct);
            Assert.True(reenvioRevocar.EsExito, reenvioRevocar.EsFallo ? reenvioRevocar.Error.Mensaje : string.Empty);
            Assert.Equal(revocatoria.Valor, reenvioRevocar.Valor);
            var revocarOtraFinalidad = await servicioConsentimientos.RevocarConsentimiento(
                comandoRevocar with { Finalidad = "Notificación distinta" }, ct);
            Assert.True(revocarOtraFinalidad.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", revocarOtraFinalidad.Error.Codigo);

            var historialRevocado = await servicioConsentimientos.ConsultarConsentimientosPorPersona(personaTitularId, ct);
            Assert.True(historialRevocado.EsExito, historialRevocado.EsFallo ? historialRevocado.Error.Mensaje : string.Empty);
            Assert.Equal(2, historialRevocado.Valor.Count);
            Assert.Contains(historialRevocado.Valor, x => x.ConsentimientoId == consentimientoId && x.Otorgado && x.ArchivoId == otorgamiento.Valor.ArchivoId);
            Assert.Contains(historialRevocado.Valor, x => x.ConsentimientoId == revocatoria.Valor.ConsentimientoId && !x.Otorgado);
            var respaldoOriginal = await servicioConsentimientos.ObtenerRespaldoConsentimiento(consentimientoId, ct);
            Assert.True(respaldoOriginal.EsExito, respaldoOriginal.EsFallo ? respaldoOriginal.Error.Mensaje : string.Empty);
            Assert.Equal(huellaEsperada, respaldoOriginal.Valor.Huella);
            Assert.Equal(pdfFirmado, respaldoOriginal.Valor.Contenido);
        }

        using (SesionActual.Establecer(sesionSinPermiso.UsuarioId, sesionSinPermiso.NombreUsuario, sesionSinPermiso.SesionUsuarioId, sesionSinPermiso.Roles))
        {
            var consultaDenegada = await servicioConsentimientos.ConsultarConsentimientosPorPersona(personaTitularId, ct);
            Assert.True(consultaDenegada.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", consultaDenegada.Error.Codigo);

            var descargaDenegada = await servicioConsentimientos.ObtenerRespaldoConsentimiento(consentimientoId, ct);
            Assert.True(descargaDenegada.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", descargaDenegada.Error.Codigo);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public async Task OtorgarConsentimiento_HuellaInconsistenteConContenido_RechazaSinPersistirMetadatosNiArchivo()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 16, 30, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Socios#2026");

        var (personaTitularId, secretarioId, _) = PrepararEscenarioBase(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicioConsentimientos = CrearServicioConsentimientos(reloj);
        await ProvisionarPermisoSecretariaViaAdministracionAsync(reloj, derivador, servicioLogin, secretarioId, ct);

        var sesionSecretario = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Socios#2026", ct);
        var pdfFirmado = Encoding.UTF8.GetBytes("%PDF-1.4\n% Huella alterada\n");
        var huellaFalsa = new string('f', 64);

        using (SesionActual.Establecer(sesionSecretario.UsuarioId, sesionSecretario.NombreUsuario, sesionSecretario.SesionUsuarioId, sesionSecretario.Roles))
        {
            var resultado = await servicioConsentimientos.OtorgarConsentimiento(
                new OtorgarConsentimientoComando(
                    Guid.CreateVersion7(),
                    personaTitularId,
                    "Evaluación crediticia y ahorro",
                    new DatosArchivoRespaldo(
                        "consentimiento-alterado.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        huellaFalsa,
                        pdfFirmado.LongLength,
                        PoliticaRetencionId,
                        Contenido: pdfFirmado)),
                ct);

            Assert.True(resultado.EsFallo);
            Assert.Equal("E-CMP-HUELLA-INCONSISTENTE", resultado.Error.Codigo);
        }

        Assert.Equal(0L, ContarConsentimientos(personaTitularId));
        Assert.Equal(0L, ContarArchivosPorHuella(huellaFalsa));
        Assert.False(Directory.Exists(DirectorioArchivos) && Directory.EnumerateFiles(DirectorioArchivos).Any());
        VerificarCadenaBitacoraIntegra();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public async Task OtorgarConsentimiento_SinContenido_RechazaPorAmbasEntradasSinPersistir(bool contenidoVacio)
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 17, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var (personaTitularId, secretarioId, _) = PrepararEscenarioBase(derivador.Derivar("Clave!Socios#2026"));
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioConsentimientos(reloj);
        await ProvisionarPermisoSecretariaViaAdministracionAsync(reloj, derivador, servicioLogin, secretarioId, ct);
        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Socios#2026", ct);
        var huella = new string('d', 64);
        ReadOnlyMemory<byte>? contenido = contenidoVacio ? ReadOnlyMemory<byte>.Empty : null;
        var respaldo = new DatosArchivoRespaldo("consentimiento.pdf", "FORMULARIO", "CONFIDENCIAL", huella, 1024, PoliticaRetencionId, Contenido: contenido);

        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var directo = await servicio.OtorgarConsentimiento(
                new OtorgarConsentimientoComando(Guid.CreateVersion7(), personaTitularId, "Evaluación crediticia y ahorro", respaldo), ct);
            Assert.True(directo.EsFallo);
            Assert.Equal("E-CMP-RESPALDO-REQUERIDO", directo.Error.Codigo);

            var adaptador = await servicio.OtorgarConsentimientoParaServicio(
                new OtorgarConsentimientoComando(Guid.CreateVersion7(), personaTitularId, "Evaluación crediticia y ahorro", respaldo), ct);
            Assert.False(adaptador.Exito);
            Assert.Equal("E-CMP-RESPALDO-REQUERIDO", adaptador.CodigoError);
            Assert.Null(adaptador.Registro);
        }

        Assert.Equal(0L, ContarConsentimientos(personaTitularId));
        Assert.Equal(0L, ContarArchivosPorHuella(huella));
        Assert.False(Directory.Exists(DirectorioArchivos) && Directory.EnumerateFiles(DirectorioArchivos).Any());
        VerificarCadenaBitacoraIntegra();
    }

    private string DirectorioArchivos => Path.Combine(CarpetaTemporal, "archivos_digitales");

    private (Guid PersonaTitularId, Guid SecretarioId, Guid CajeroId) PrepararEscenarioBase(string hashClave)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var titularId = SembrarPersona(cn, "0102030881", "Titular", "Datos");
        var secretarioId = SembrarUsuario(cn, "secretario.socios", hashClave, "0102030882", RolSecretarioId);
        var cajeroId = SembrarUsuario(cn, "cajero.socios", hashClave, "0102030883", RolCajeroId);
        _ = SembrarUsuario(cn, "admin.socios", hashClave, "0102030884", Rol.AdministradorSistemaId);

        return (titularId, secretarioId, cajeroId);
    }

    private async Task ProvisionarPermisoSecretariaViaAdministracionAsync(
        FakeTimeProvider reloj,
        DerivadorClaves derivador,
        ServicioIniciarSesion servicioLogin,
        Guid secretarioId,
        CancellationToken ct)
    {
        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.socios", "Clave!Socios#2026", ct);
        var servicioAdmin = CrearServicioAdministracion(reloj, derivador);

        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var rolCreado = await servicioAdmin.CrearRol(
                new CrearRolComando(
                    Guid.CreateVersion7(),
                    "SECRETARIA_DATOS",
                    [new PermisoRolSolicitado(ServicioRegistrarConsentimientoDeDatos.PermisoRegistrarConsentimiento, 0)],
                    []),
                ct);
            Assert.True(rolCreado.EsExito, rolCreado.EsFallo ? rolCreado.Error.Mensaje : string.Empty);

            var asignacion = await servicioAdmin.AsignarRol(
                new AsignarRolComando(
                    Guid.CreateVersion7(),
                    secretarioId,
                    rolCreado.Valor.RolId,
                    new DateOnly(2026, 1, 1),
                    null),
                ct);
            Assert.True(asignacion.EsExito, asignacion.EsFallo ? asignacion.Error.Mensaje : string.Empty);
        }
    }

    private static Guid SembrarPersona(
        SqliteConnection cn,
        string cedula,
        string nombres,
        string apellidos)
    {
        var personaId = Guid.CreateVersion7();
        using var tx = cn.BeginTransaction(deferred: false);
        InsertarPersonaEnTx(cn, tx, personaId, cedula, nombres, apellidos);
        tx.Commit();
        return personaId;
    }

    private static Guid SembrarUsuario(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();

        using var tx = cn.BeginTransaction(deferred: false);
        InsertarPersonaEnTx(cn, tx, personaId, cedula, "Usuario", "Prueba");
        cn.Execute(
            """
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId = rolId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);
        tx.Commit();

        return usuarioId;
    }

    private static void InsertarPersonaEnTx(
        SqliteConnection cn,
        SqliteTransaction tx,
        Guid personaId,
        string cedula,
        string nombres,
        string apellidos)
    {
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, @nombres, @apellidos, NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            """,
            new { personaId = personaId.ToString("D"), cedula, nombres, apellidos },
            tx);
    }

    private long ContarConsentimientos(Guid personaId)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM per_consentimiento_datos WHERE persona_id = @personaId;",
            new { personaId = personaId.ToString("D") });
    }

    private long ContarArchivosPorHuella(string huella)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cmp_archivo_digital WHERE huella = @huella;",
            new { huella });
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
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Estacion-Socios"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : string.Empty);
        return login.Valor;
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
            new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioRegistrarConsentimientoDeDatos CrearServicioConsentimientos(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErroresRespaldo();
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
            new AlmacenArchivoDigitalLocal(DirectorioArchivos));
    }

    private ServicioAdministrarUsuariosYRoles CrearServicioAdministracion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErroresRespaldo();
        var consultas = new ConsultaSql(fabrica);
        return new ServicioAdministrarUsuariosYRoles(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new UsuarioRepositorio(consultas),
            new RolRepositorio(),
            new SuplenciaRolRepositorio(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultas),
            derivador,
            new SesionActual(),
            reloj,
            traductor);
    }
}
