using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dapper;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Socios;
using SICAFIN.Servicio.Sesion;
using System.Collections;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-39")]
public sealed class RegistrarPersonaIntegracionPruebas : BaseDePrueba
{
    private static readonly Guid RolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid PoliticaRetencionId = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly Guid TipoRelacionConsanguinidadId = Guid.Parse("cd17c017-2625-5d75-9294-f089ebd6c72b");

    private const string ParroquiaPruebaId = "010150";
    private const string CedulaExistente = "0102030418";
    private const string CedulaNueva = "0901020305";

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    [Trait("Criterio", "SCRUM-39/CA-5")]
    [Trait("Criterio", "SCRUM-39/CA-6")]
    public async Task RegistrarPersona_FlujoCompletoEIdempotencia_PersisteTodoYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 10, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var personaRelacionadaId = PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: true);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var carpetaAlmacen = Path.Combine(Path.GetDirectoryName(RutaBase)!, "archivos_digitales_scrum39");
        var almacen = new AlmacenArchivoDigitalLocal(carpetaAlmacen);
        var servicio = CrearServicioRegistrarPersona(reloj, almacen);

        var pdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4\nConsentimiento inicial de datos personales.\n");
        var huella = Convert.ToHexStringLower(SHA256.HashData(pdfBytes));

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var comando = new RegistrarPersonaComando(
                Guid.CreateVersion7(),
                "N",
                "C",
                CedulaNueva,
                "Carlos Alberto",
                "Mendoza Ruiz",
                null,
                new DateOnly(1990, 8, 12),
                "M",
                "CASADO",
                "ECU",
                "ECU",
                "SUPERIOR",
                "COMERCIANTE",
                "COMERCIO",
                145000,
                "Actividad comercial propia",
                "0901020305001",
                EnRegistroEmprendimiento: true,
                EsPep: false,
                [
                    new DatosDireccionPersona(ParroquiaPruebaId, "DOMICILIO", "Av. Ordonez Lasso 5-20", "Junto a la farmacia", new DateOnly(2026, 11, 1)),
                ],
                [
                    new DatosContactoPersona("CELULAR", "0998765432", true),
                    new DatosContactoPersona("EMAIL", "carlos.mendoza@ejemplo.ec", false),
                ],
                [
                    new DatosRelacionPersona(personaRelacionadaId, TipoRelacionConsanguinidadId, 1, null, new DateOnly(2026, 11, 1)),
                ],
                new DatosConsentimientoInicial(
                    "Registro integral y apertura de vínculo LOPDP",
                    new DatosArchivoRespaldo(
                        "consentimiento-carlos.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        huella,
                        pdfBytes.LongLength,
                        PoliticaRetencionId,
                        new DateOnly(2036, 11, 29),
                        pdfBytes)));

            var alta = await servicio.RegistrarPersona(comando, ct);
            Assert.True(alta.EsExito, alta.EsFallo ? alta.Error.Mensaje : string.Empty);
            Assert.Equal(CedulaNueva, alta.Valor.Persona.Identificacion);
            Assert.Single(alta.Valor.Persona.Direcciones);
            Assert.Equal(2, alta.Valor.Persona.Contactos.Count);
            Assert.Single(alta.Valor.Persona.Relaciones);
            Assert.NotNull(alta.Valor.ConsentimientoInicial);
            Assert.True(alta.Valor.ConsentimientoInicial!.Otorgado);

            // Reenvío con el mismo ComandoId devuelve exactamente el mismo resultado sin duplicar filas.
            var reenvio = await servicio.RegistrarPersona(comando, ct);
            Assert.True(reenvio.EsExito, reenvio.EsFallo ? reenvio.Error.Mensaje : string.Empty);
            Assert.Equal(alta.Valor.Persona.PersonaId, reenvio.Valor.Persona.PersonaId);

            // Mismo ComandoId con carga distinta falla por conflicto de idempotencia.
            var conflicto = await servicio.RegistrarPersona(
                comando with { Nombres = "Nombre Alterado" },
                ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

            // ComandoId vacío debe rechazarse explícitamente.
            var sinComando = await servicio.RegistrarPersona(comando with { ComandoId = Guid.Empty }, ct);
            Assert.True(sinComando.EsFallo);
            Assert.Equal("E-COM-COMANDO-ID", sinComando.Error.Codigo);
        }

        Assert.Equal(1L, ContarFilas($"per_persona WHERE identificacion = '{CedulaNueva}'"));
        Assert.Equal(1L, ContarFilas($"per_persona_direccion d JOIN per_persona p ON p.persona_id = d.persona_id WHERE p.identificacion = '{CedulaNueva}'"));
        Assert.Equal(2L, ContarFilas($"per_persona_contacto c JOIN per_persona p ON p.persona_id = c.persona_id WHERE p.identificacion = '{CedulaNueva}'"));
        Assert.Equal(1L, ContarFilas($"per_persona_relacion r JOIN per_persona p ON p.persona_id = r.persona_origen_id WHERE p.identificacion = '{CedulaNueva}'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-2")]
    [Trait("Criterio", "SCRUM-39/CA-5")]
    public async Task BuscarPersonaYActualizarContactos_PersonaExistente_PermiteConsultarYAgregarSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 20, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var personaExistenteId = PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: true);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioRegistrarPersona(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var noExiste = await servicio.BuscarPersona("0999999999", null, ct);
            Assert.True(noExiste.EsExito);
            Assert.False(noExiste.Valor.Encontrada);

            var encontrada = await servicio.BuscarPersona(CedulaExistente, "C", ct);
            Assert.True(encontrada.EsExito, encontrada.EsFallo ? encontrada.Error.Mensaje : string.Empty);
            Assert.True(encontrada.Valor.Encontrada);
            Assert.Equal(personaExistenteId, encontrada.Valor.Persona!.PersonaId);

            var cmdContactos = new ActualizarContactosPersonaComando(
                Guid.CreateVersion7(),
                personaExistenteId,
                [new DatosContactoPersona("EMAIL", "actualizado@ejemplo.ec", false)]);

            var act1 = await servicio.ActualizarContactosPersona(cmdContactos, ct);
            Assert.True(act1.EsExito, act1.EsFallo ? act1.Error.Mensaje : string.Empty);
            Assert.Single(act1.Valor);
            var contactoAgregadoId = act1.Valor[0].ContactoId;

            var actReenvio = await servicio.ActualizarContactosPersona(cmdContactos, ct);
            Assert.True(actReenvio.EsExito);
            Assert.Equal(contactoAgregadoId, actReenvio.Valor[0].ContactoId);

            var actConflicto = await servicio.ActualizarContactosPersona(
                cmdContactos with { Contactos = [new DatosContactoPersona("CELULAR", "0980000001", false)] },
                ct);
            Assert.True(actConflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", actConflicto.Error.Codigo);

            // Flujo 2a completo: corregir contacto existente (por ContactoId) y asignar un nuevo contacto en el mismo comando.
            var cmdCorregirYAgregar = new ActualizarContactosPersonaComando(
                Guid.CreateVersion7(),
                personaExistenteId,
                [
                    new DatosContactoPersona("EMAIL", "corregido@ejemplo.ec", true, contactoAgregadoId),
                    new DatosContactoPersona("CELULAR", "0998887766", false),
                ]);
            var actMixta = await servicio.ActualizarContactosPersona(cmdCorregirYAgregar, ct);
            Assert.True(actMixta.EsExito, actMixta.EsFallo ? actMixta.Error.Mensaje : string.Empty);
            Assert.Equal(2, actMixta.Valor.Count);
            Assert.Equal(contactoAgregadoId, actMixta.Valor[0].ContactoId);
            Assert.Equal("corregido@ejemplo.ec", actMixta.Valor[0].Valor);
            Assert.True(actMixta.Valor[0].Principal);

            var trasCorreccion = await servicio.BuscarPersona(CedulaExistente, "C", ct);
            Assert.True(trasCorreccion.EsExito && trasCorreccion.Valor.Encontrada);
            Assert.Equal(2, trasCorreccion.Valor.Persona!.Contactos.Count);
            Assert.Contains(trasCorreccion.Valor.Persona.Contactos, c => c.ContactoId == contactoAgregadoId && c.Valor == "corregido@ejemplo.ec" && c.Principal);
            Assert.Contains(trasCorreccion.Valor.Persona.Contactos, c => c.Tipo == "CELULAR" && c.Valor == "0998887766");

            var contactoInexistente = await servicio.ActualizarContactosPersona(
                new ActualizarContactosPersonaComando(
                    Guid.CreateVersion7(),
                    personaExistenteId,
                    [new DatosContactoPersona("EMAIL", "noexiste@ejemplo.ec", false, Guid.CreateVersion7())]),
                ct);
            Assert.True(contactoInexistente.EsFallo);
            Assert.Equal("E-PER-CONTACTO-NO-ENCONTRADO", contactoInexistente.Error.Codigo);
        }

        Assert.Equal(0L, ContarFilas($"per_persona_contacto WHERE persona_id = '{personaExistenteId:D}' AND valor = 'actualizado@ejemplo.ec'"));
        Assert.Equal(1L, ContarFilas($"per_persona_contacto WHERE persona_id = '{personaExistenteId:D}' AND valor = 'corregido@ejemplo.ec'"));
        Assert.Equal(2L, ContarFilas($"per_persona_contacto WHERE persona_id = '{personaExistenteId:D}'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    [Trait("Criterio", "SCRUM-39/CA-6")]
    public async Task RegistrarPersona_SinDireccionVigente_RechazaAntesDePersistirYNoDejaFilas()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 25, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: true);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioRegistrarPersona(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var sinDirecciones = await servicio.RegistrarPersona(
                CrearComandoBase("0901020305") with { Direcciones = [] },
                ct);
            Assert.True(sinDirecciones.EsFallo);
            Assert.Equal("E-PER-DIRECCION-VIGENTE-REQUERIDA", sinDirecciones.Error.Codigo);
            Assert.Equal(0L, ContarFilas("per_persona WHERE identificacion = '0901020305'"));

            var soloFutura = await servicio.RegistrarPersona(
                CrearComandoBase("0901020313") with
                {
                    Direcciones =
                    [
                        new DatosDireccionPersona(ParroquiaPruebaId, "DOMICILIO", "Calle Futura 1", null, new DateOnly(2026, 12, 1)),
                    ],
                },
                ct);
            Assert.True(soloFutura.EsFallo);
            Assert.Equal("E-PER-DIRECCION-VIGENTE-REQUERIDA", soloFutura.Error.Codigo);
            Assert.Equal(0L, ContarFilas("per_persona WHERE identificacion = '0901020313'"));

            var soloVencida = await servicio.RegistrarPersona(
                CrearComandoBase("0901020321") with
                {
                    Direcciones =
                    [
                        new DatosDireccionPersona(ParroquiaPruebaId, "DOMICILIO", "Calle Vencida 1", null, new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 28)),
                    ],
                },
                ct);
            Assert.True(soloVencida.EsFallo);
            Assert.Equal("E-PER-DIRECCION-VIGENTE-REQUERIDA", soloVencida.Error.Codigo);
            Assert.Equal(0L, ContarFilas("per_persona WHERE identificacion = '0901020321'"));

            var conDireccionVigente = await servicio.RegistrarPersona(CrearComandoBase(CedulaNueva), ct);
            Assert.True(conDireccionVigente.EsExito, conDireccionVigente.EsFallo ? conDireccionVigente.Error.Mensaje : string.Empty);
        }

        Assert.Equal(1L, ContarFilas($"per_persona WHERE identificacion = '{CedulaNueva}'"));
        Assert.Equal(0L, ContarFilas($"per_persona_direccion WHERE direccion IN ('Calle Futura 1', 'Calle Vencida 1')"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-3")]
    [Trait("Criterio", "SCRUM-39/CA-4")]
    public async Task RegistrarPersona_CedulaInvalidaODuplicada_RechazaConMensajesNormativosExactos()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 30, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: true);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioRegistrarPersona(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var invalida = await servicio.RegistrarPersona(
                CrearComandoBase("0102030419"),
                ct);
            Assert.True(invalida.EsFallo);
            Assert.Equal("Cédula inválida — verifique el número", invalida.Error.Mensaje);

            var duplicada = await servicio.RegistrarPersona(
                CrearComandoBase(CedulaExistente),
                ct);
            Assert.True(duplicada.EsFallo);
            Assert.Equal("Cédula ya registrada — verificar con el socio existente", duplicada.Error.Mensaje);
        }

        Assert.Equal(1L, ContarFilas($"per_persona WHERE identificacion = '{CedulaExistente}'"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-6")]
    public async Task RegistrarPersona_SeguridadRbacYDisparadoresSqlite_ProtegenIntegridad()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 40, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var personaOrigenId = PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: false);
        OtorgarPermisoARol(RolCajeroId);

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioRegistrarPersona(reloj);

        // 1. Secretario sin permiso d3.registrar_persona es rechazado.
        var sesionSecSinPermiso = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionSecSinPermiso.UsuarioId, sesionSecSinPermiso.NombreUsuario, sesionSecSinPermiso.SesionUsuarioId, sesionSecSinPermiso.Roles))
        {
            var res = await servicio.RegistrarPersona(CrearComandoBase(CedulaNueva), ct);
            Assert.True(res.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", res.Error.Codigo);
        }

        // 2. Cajero aunque tenga el permiso es rechazado (RBAC estricto de rol SECRETARIO).
        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var res = await servicio.RegistrarPersona(CrearComandoBase(CedulaNueva), ct);
            Assert.True(res.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", res.Error.Codigo);
        }

        // 3. Disparadores SQLite de protección en per_persona, direccion, contacto y relacion (E-DAT-001/003/004/006).
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var direccionId = Guid.CreateVersion7().ToString("D");
        var contactoId = Guid.CreateVersion7().ToString("D");
        var relacionId = Guid.CreateVersion7().ToString("D");
        var destinoId = InsertarPersonaMinima(cn, "0901020307");

        cn.Execute(
            """
            INSERT INTO per_persona_direccion (direccion_id, persona_id, parroquia_id, tipo, direccion, referencia, vigente_desde, vigente_hasta)
            VALUES (@direccionId, @personaId, @parroquiaId, 'DOMICILIO', 'Av. 12 de Abril', NULL, '2026-01-01', NULL);
            INSERT INTO per_persona_contacto (contacto_id, persona_id, tipo, valor, principal)
            VALUES (@contactoId, @personaId, 'CELULAR', '0991112233', 1);
            INSERT INTO per_persona_relacion (relacion_id, persona_origen_id, persona_destino_id, tipo_relacion_id, grado, porcentaje, vigente_desde, vigente_hasta)
            VALUES (@relacionId, @personaId, @destinoId, @tipoRelacionId, 1, NULL, '2026-01-01', NULL);
            """,
            new
            {
                direccionId,
                personaId = personaOrigenId.ToString("D"),
                parroquiaId = ParroquiaPruebaId,
                contactoId,
                relacionId,
                destinoId = destinoId.ToString("D"),
                tipoRelacionId = TipoRelacionConsanguinidadId.ToString("D"),
            });

        var exDeleteDireccion = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM per_persona_direccion WHERE direccion_id = @id;", new { id = direccionId }));
        Assert.Contains("E-DAT-001", exDeleteDireccion.Message, StringComparison.Ordinal);

        var exDeleteRelacion = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM per_persona_relacion WHERE relacion_id = @id;", new { id = relacionId }));
        Assert.Contains("E-DAT-001", exDeleteRelacion.Message, StringComparison.Ordinal);

        var exSolapeDir = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO per_persona_direccion (direccion_id, persona_id, parroquia_id, tipo, direccion, referencia, vigente_desde)
                VALUES (@id, @personaId, @parroquiaId, 'DOMICILIO', 'Otra dirección', NULL, '2026-06-01');
                """,
                new { id = Guid.CreateVersion7().ToString("D"), personaId = personaOrigenId.ToString("D"), parroquiaId = ParroquiaPruebaId }));
        Assert.Contains("E-DAT-006", exSolapeDir.Message, StringComparison.Ordinal);

        cn.Execute("UPDATE per_persona_direccion SET vigente_hasta = '2026-06-30' WHERE direccion_id = @id;", new { id = direccionId });
        var exDobleCierreDir = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE per_persona_direccion SET vigente_hasta = '2026-07-31' WHERE direccion_id = @id;", new { id = direccionId }));
        Assert.Contains("E-DAT-004", exDobleCierreDir.Message, StringComparison.Ordinal);

        var exVersionDir = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE per_persona_direccion SET direccion = 'Alterada' WHERE direccion_id = @id;", new { id = direccionId }));
        Assert.Contains("E-DAT-003", exVersionDir.Message, StringComparison.Ordinal);

        var exSolapeRel = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO per_persona_relacion (relacion_id, persona_origen_id, persona_destino_id, tipo_relacion_id, grado, vigente_desde)
                VALUES (@id, @personaId, @destinoId, @tipoRelacionId, 1, '2026-05-01');
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    personaId = personaOrigenId.ToString("D"),
                    destinoId = destinoId.ToString("D"),
                    tipoRelacionId = TipoRelacionConsanguinidadId.ToString("D"),
                }));
        Assert.Contains("E-DAT-006", exSolapeRel.Message, StringComparison.Ordinal);

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    [Trait("Criterio", "SCRUM-39/CA-2")]
    [Trait("Criterio", "SCRUM-39/CA-6")]
    public async Task EndpointsGrpcYRbac_BuscarRegistrarYActualizarContactos_MapeanContratosYDenieganSinPermiso()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 45, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var destinoId = PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: false);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var carpetaAlmacen = Path.Combine(Path.GetDirectoryName(RutaBase)!, "archivos_digitales_grpc39");
        var almacen = new AlmacenArchivoDigitalLocal(carpetaAlmacen);
        var grpc = new SociosGrpc(CrearServicioConsentimientos(reloj, almacen), CrearServicioRegistrarPersona(reloj, almacen));
        var contexto = new ContextoLlamadaGrpcPrueba(ct);

        // 1. RBAC denegado para SECRETARIO sin permiso en BuscarPersona y ActualizarContactosPersona
        var sesionSecSinPermiso = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionSecSinPermiso.UsuarioId, sesionSecSinPermiso.NombreUsuario, sesionSecSinPermiso.SesionUsuarioId, sesionSecSinPermiso.Roles))
        {
            var reqBuscar = CrearMensajeContrato("SICAFIN.Contratos.Socios.BuscarPersonaSolicitud");
            FijarPropiedad(reqBuscar, "Identificacion", CedulaExistente);
            FijarPropiedad(reqBuscar, "TipoIdentificacion", "C");
            var buscarDenegado = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.BuscarPersona), reqBuscar, contexto);
            Assert.False((bool)ObtenerPropiedad(buscarDenegado, "Exito")!);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", ObtenerCodigoErrorContrato(buscarDenegado));

            var contactosDenegados = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.ActualizarContactosPersona),
                CrearSolicitudActualizarContactosGrpc(Guid.CreateVersion7(), destinoId, "CELULAR", "0990009999", false),
                contexto);
            Assert.False((bool)ObtenerPropiedad(contactosDenegados, "Exito")!);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", ObtenerCodigoErrorContrato(contactosDenegados));
        }

        // 2. RBAC denegado para CAJERO incluso con el permiso asignado
        OtorgarPermisoARol(RolCajeroId);
        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var reqBuscarCajero = CrearMensajeContrato("SICAFIN.Contratos.Socios.BuscarPersonaSolicitud");
            FijarPropiedad(reqBuscarCajero, "Identificacion", CedulaExistente);
            var buscarCajero = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.BuscarPersona), reqBuscarCajero, contexto);
            Assert.False((bool)ObtenerPropiedad(buscarCajero, "Exito")!);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", ObtenerCodigoErrorContrato(buscarCajero));

            var contactosCajero = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.ActualizarContactosPersona),
                CrearSolicitudActualizarContactosGrpc(Guid.CreateVersion7(), destinoId, "CELULAR", "0990009999", false),
                contexto);
            Assert.False((bool)ObtenerPropiedad(contactosCajero, "Exito")!);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", ObtenerCodigoErrorContrato(contactosCajero));
        }

        // 3. Flujo gRPC exitoso con SECRETARIO autorizado + errores sintácticos de transporte
        OtorgarPermisoARol(RolSecretarioId);
        var sesionSec = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionSec.UsuarioId, sesionSec.NombreUsuario, sesionSec.SesionUsuarioId, sesionSec.Roles))
        {
            var pdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4\nConsentimiento de datos personales vía gRPC.\n");
            var huella = Convert.ToHexStringLower(SHA256.HashData(pdfBytes));

            var reqFechaInvalida = CrearMensajeContrato("SICAFIN.Contratos.Socios.RegistrarPersonaSolicitud");
            FijarPropiedad(reqFechaInvalida, "ComandoId", CrearComandoIdContrato(Guid.CreateVersion7()));
            FijarPropiedad(reqFechaInvalida, "FechaNacimiento", "no-es-fecha");
            var fechaInvalida = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.RegistrarPersona), reqFechaInvalida, contexto);
            Assert.False((bool)ObtenerPropiedad(fechaInvalida, "Exito")!);
            Assert.Equal("E-PER-FECHA-NACIMIENTO", ObtenerCodigoErrorContrato(fechaInvalida));

            var reqRegistro = CrearMensajeContrato("SICAFIN.Contratos.Socios.RegistrarPersonaSolicitud");
            FijarPropiedad(reqRegistro, "ComandoId", CrearComandoIdContrato(Guid.CreateVersion7()));
            FijarPropiedad(reqRegistro, "TipoPersona", "N");
            FijarPropiedad(reqRegistro, "TipoIdentificacion", "C");
            FijarPropiedad(reqRegistro, "Identificacion", CedulaNueva);
            FijarPropiedad(reqRegistro, "Nombres", "Elena");
            FijarPropiedad(reqRegistro, "Apellidos", "Vargas Morocho");
            FijarPropiedad(reqRegistro, "FechaNacimiento", "1993-07-21");
            FijarPropiedad(reqRegistro, "Genero", "F");
            FijarPropiedad(reqRegistro, "EstadoCivil", "SOLTERO");
            FijarPropiedad(reqRegistro, "Nacionalidad", "ECU");
            FijarPropiedad(reqRegistro, "PaisNacimiento", "ECU");
            FijarPropiedad(reqRegistro, "NivelInstruccion", "SUPERIOR");
            FijarPropiedad(reqRegistro, "ActividadSujeto", "EMPLEADO");
            FijarPropiedad(reqRegistro, "ActividadEconomica", "SERVICIOS");
            FijarPropiedad(reqRegistro, "IngresoMensualCentavos", 110000L);

            var dirContrato = CrearMensajeContrato("SICAFIN.Contratos.Socios.DireccionPersonaEntrada");
            FijarPropiedad(dirContrato, "ParroquiaId", ParroquiaPruebaId);
            FijarPropiedad(dirContrato, "Tipo", "DOMICILIO");
            FijarPropiedad(dirContrato, "Direccion", "Av. Remigio Crespo 400");
            FijarPropiedad(dirContrato, "VigenteDesde", "2026-11-29");
            AgregarAColeccion(reqRegistro, "Direcciones", dirContrato);

            var conContrato = CrearMensajeContrato("SICAFIN.Contratos.Socios.ContactoPersonaEntrada");
            FijarPropiedad(conContrato, "Tipo", "CELULAR");
            FijarPropiedad(conContrato, "Valor", "0997776655");
            FijarPropiedad(conContrato, "Principal", true);
            AgregarAColeccion(reqRegistro, "Contactos", conContrato);

            var relContrato = CrearMensajeContrato("SICAFIN.Contratos.Socios.RelacionPersonaEntrada");
            FijarPropiedad(relContrato, "PersonaDestinoId", destinoId.ToString("D"));
            FijarPropiedad(relContrato, "TipoRelacionId", TipoRelacionConsanguinidadId.ToString("D"));
            FijarPropiedad(relContrato, "Grado", 2);
            FijarPropiedad(relContrato, "VigenteDesde", "2026-11-29");
            AgregarAColeccion(reqRegistro, "Relaciones", relContrato);

            var respaldoContrato = CrearMensajeContrato("SICAFIN.Contratos.Socios.ArchivoRespaldoSolicitud");
            FijarPropiedad(respaldoContrato, "Nombre", "consentimiento-grpc.pdf");
            FijarPropiedad(respaldoContrato, "TipoDocumental", "FORMULARIO");
            FijarPropiedad(respaldoContrato, "Clasificacion", "CONFIDENCIAL");
            FijarPropiedad(respaldoContrato, "Huella", huella);
            FijarPropiedad(respaldoContrato, "TamanoBytes", pdfBytes.LongLength);
            FijarPropiedad(respaldoContrato, "PoliticaRetencionId", PoliticaRetencionId.ToString("D"));
            FijarPropiedad(respaldoContrato, "Contenido", CrearByteStringContrato(pdfBytes));

            var consInicialContrato = CrearMensajeContrato("SICAFIN.Contratos.Socios.ConsentimientoInicialEntrada");
            FijarPropiedad(consInicialContrato, "Finalidad", "Afiliación y consulta LOPDP");
            FijarPropiedad(consInicialContrato, "Respaldo", respaldoContrato);
            FijarPropiedad(reqRegistro, "ConsentimientoInicial", consInicialContrato);

            var registroGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.RegistrarPersona), reqRegistro, contexto);
            Assert.True((bool)ObtenerPropiedad(registroGrpc, "Exito")!, ObtenerMensajeErrorContrato(registroGrpc));
            var personaRes = ObtenerPropiedad(registroGrpc, "Persona")!;
            Assert.Equal(CedulaNueva, ObtenerPropiedad(personaRes, "Identificacion"));
            Assert.NotNull(ObtenerPropiedad(registroGrpc, "ConsentimientoInicial"));

            var reqBusqueda = CrearMensajeContrato("SICAFIN.Contratos.Socios.BuscarPersonaSolicitud");
            FijarPropiedad(reqBusqueda, "Identificacion", CedulaNueva);
            FijarPropiedad(reqBusqueda, "TipoIdentificacion", "C");
            var busquedaGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.BuscarPersona), reqBusqueda, contexto);
            Assert.True((bool)ObtenerPropiedad(busquedaGrpc, "Exito")!);
            Assert.True((bool)ObtenerPropiedad(busquedaGrpc, "Encontrada")!);
            Assert.Single(((IEnumerable)ObtenerPropiedad(busquedaGrpc, "Consentimientos")!).Cast<object>());

            var personaRegistradaId = Guid.Parse((string)ObtenerPropiedad(personaRes, "PersonaId")!);
            var actualizacionGrpc = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.ActualizarContactosPersona),
                CrearSolicitudActualizarContactosGrpc(Guid.CreateVersion7(), personaRegistradaId, "EMAIL", "elena.vargas@ejemplo.ec", false),
                contexto);
            Assert.True((bool)ObtenerPropiedad(actualizacionGrpc, "Exito")!, ObtenerMensajeErrorContrato(actualizacionGrpc));
            var contactoGrpcCreado = Assert.Single(((IEnumerable)ObtenerPropiedad(actualizacionGrpc, "Contactos")!).Cast<object>());
            var contactoGrpcId = (string)ObtenerPropiedad(contactoGrpcCreado, "ContactoId")!;

            var reqCorreccionGrpc = CrearSolicitudActualizarContactosGrpc(
                Guid.CreateVersion7(),
                personaRegistradaId,
                "EMAIL",
                "elena.corregida@ejemplo.ec",
                true);
            FijarPropiedad(
                ((IEnumerable)ObtenerPropiedad(reqCorreccionGrpc, "Contactos")!).Cast<object>().Single(),
                "ContactoId",
                contactoGrpcId);
            var correccionGrpc = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.ActualizarContactosPersona),
                reqCorreccionGrpc,
                contexto);
            Assert.True((bool)ObtenerPropiedad(correccionGrpc, "Exito")!, ObtenerMensajeErrorContrato(correccionGrpc));
            var contactoGrpcActualizado = Assert.Single(((IEnumerable)ObtenerPropiedad(correccionGrpc, "Contactos")!).Cast<object>());
            Assert.Equal("elena.corregida@ejemplo.ec", ObtenerPropiedad(contactoGrpcActualizado, "Valor"));

            var reqContactoIdInvalido = CrearSolicitudActualizarContactosGrpc(Guid.CreateVersion7(), personaRegistradaId, "CELULAR", "0990001111", false);
            FijarPropiedad(
                ((IEnumerable)ObtenerPropiedad(reqContactoIdInvalido, "Contactos")!).Cast<object>().Single(),
                "ContactoId",
                "no-es-uuid");
            var rechazoContactoInvalido = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.ActualizarContactosPersona),
                reqContactoIdInvalido,
                contexto);
            Assert.False((bool)ObtenerPropiedad(rechazoContactoInvalido, "Exito")!);
            Assert.Equal("E-PER-CONTACTO-INVALIDO", ObtenerCodigoErrorContrato(rechazoContactoInvalido));
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    [Trait("Criterio", "SCRUM-39/CA-6")]
    public async Task RegistrarPersona_ReferenciasInvalidasYCompensacionDeArchivo_RechazaYNoDejaRespaldoHuerfano()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 50, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var destinoValidoId = PrepararEscenarioBase(hashClave, otorgarPermisoSecretario: true);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var carpetaCompensacion = Path.Combine(Path.GetDirectoryName(RutaBase)!, "archivos_compensacion_scrum39");
        Directory.CreateDirectory(carpetaCompensacion);
        var almacen = new AlmacenArchivoDigitalLocal(carpetaCompensacion);
        var servicio = CrearServicioRegistrarPersona(reloj, almacen);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.personas", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var parroquiaInexistente = await servicio.RegistrarPersona(
                CrearComandoBase("0102030459") with
                {
                    Direcciones = [new DatosDireccionPersona("999999", "DOMICILIO", "Calle sin parroquia", null, new DateOnly(2026, 11, 1))],
                },
                ct);
            Assert.Equal("E-PER-PARROQUIA-NO-EXISTE", parroquiaInexistente.Error.Codigo);

            var destinoInexistente = await servicio.RegistrarPersona(
                CrearComandoBase("0102030459") with
                {
                    Relaciones = [new DatosRelacionPersona(Guid.CreateVersion7(), TipoRelacionConsanguinidadId, 1, null, new DateOnly(2026, 11, 1))],
                },
                ct);
            Assert.Equal("E-PER-DESTINO-NO-EXISTE", destinoInexistente.Error.Codigo);

            var tipoRelacionInexistente = await servicio.RegistrarPersona(
                CrearComandoBase("0102030459") with
                {
                    Relaciones = [new DatosRelacionPersona(destinoValidoId, Guid.CreateVersion7(), 1, null, new DateOnly(2026, 11, 1))],
                },
                ct);
            Assert.Equal("E-PER-TIPO-RELACION", tipoRelacionInexistente.Error.Codigo);

            var gradoSuperaMaximo = await servicio.RegistrarPersona(
                CrearComandoBase("0102030459") with
                {
                    Relaciones = [new DatosRelacionPersona(destinoValidoId, TipoRelacionConsanguinidadId, 5, null, new DateOnly(2026, 11, 1))],
                },
                ct);
            Assert.Equal("E-PER-GRADO-SUPERA-MAXIMO", gradoSuperaMaximo.Error.Codigo);

            // Compensación en almacén binario ante DbException posterior a _almacen.Guardar
            var fabrica = CrearFabrica();
            var traductor = new TraductorErrores();
            var repoConsentimientosReal = new ConsentimientoDatosRepositorio();
            var servicioConFalloEnConsentimiento = new ServicioRegistrarPersona(
                new UnidadDeTrabajo(fabrica, traductor, reloj),
                new PersonaRepositorio(repoConsentimientosReal),
                new ArchivoDigitalRepositorio(),
                new ConsentimientoQueFallaAlInsertarRepositorio(repoConsentimientosReal),
                new SesionUsuarioRepositorio(),
                new SesionActual(),
                traductor,
                reloj,
                almacen);

            var pdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4\nRespaldo para probar compensación.\n");
            var huella = Convert.ToHexStringLower(SHA256.HashData(pdfBytes));
            var cmdCompensacion = CrearComandoBase(CedulaNueva) with
            {
                ConsentimientoInicial = new DatosConsentimientoInicial(
                    "Respaldo con fallo posterior",
                    new DatosArchivoRespaldo(
                        "rollback-respaldo.pdf",
                        "FORMULARIO",
                        "CONFIDENCIAL",
                        huella,
                        pdfBytes.LongLength,
                        PoliticaRetencionId,
                        null,
                        pdfBytes)),
            };

            var falloCompensado = await servicioConFalloEnConsentimiento.RegistrarPersona(cmdCompensacion, ct);
            Assert.True(falloCompensado.EsFallo);
            Assert.Equal(0L, ContarFilas($"per_persona WHERE identificacion = '{CedulaNueva}'"));
            Assert.Empty(Directory.GetFiles(carpetaCompensacion));
        }
    }

    private static RegistrarPersonaComando CrearComandoBase(string cedula) =>
        new(
            Guid.CreateVersion7(),
            "N",
            "C",
            cedula,
            "Lucía",
            "Torres Vega",
            null,
            new DateOnly(1994, 2, 10),
            "F",
            "SOLTERO",
            "ECU",
            "ECU",
            "SUPERIOR",
            "EMPLEADO",
            "SERVICIOS",
            90000,
            null,
            null,
            EnRegistroEmprendimiento: false,
            EsPep: false,
            [new DatosDireccionPersona(ParroquiaPruebaId, "DOMICILIO", "Calle Sucre 100", null, new DateOnly(2026, 11, 1))],
            [new DatosContactoPersona("CELULAR", "0990001122", true)],
            []);

    [Theory]
    [InlineData("secretario.personas", true, true)]
    [InlineData("secretario.personas", false, false)]
    [InlineData("cajero.personas", true, false)]
    public async Task ConsultarSocios_ExigeRolYPermisoYPaginaSoloLosDatosDelPadron(
        string usuario, bool tienePermiso, bool autorizado)
    {
        const string clave = "Clave!Padron-Prueba#2026";
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 20, 45, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var personaId = PrepararEscenarioBase(derivador.Derivar(clave), otorgarPermisoSecretario: true);
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socioId, @personaId, 'PADRON-0001', '2026-01-01', 'ACTIVO', 1);
                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                SELECT @otroSocioId, persona_id, 'PADRON-0002', '2026-01-01', 'ACTIVO', 1
                FROM aud_usuario WHERE nombre_usuario = 'secretario.personas';
                INSERT INTO per_persona_direccion (direccion_id, persona_id, parroquia_id, tipo, direccion, vigente_desde, vigente_hasta)
                VALUES (@direccionId, @personaId, '010150', 'DOMICILIO', 'Domicilio ficticio', '2026-11-29', '2026-11-29');
                INSERT INTO per_persona_contacto (contacto_id, persona_id, tipo, valor, principal)
                VALUES (@contactoId, @personaId, 'CELULAR', '0990000001', 0),
                       (@principalId, @personaId, 'CELULAR', '0990000002', 1);
                """,
                new
                {
                    direccionId = Guid.CreateVersion7().ToString("D"),
                    contactoId = Guid.CreateVersion7().ToString("D"),
                    principalId = Guid.CreateVersion7().ToString("D"),
                    socioId = Guid.CreateVersion7().ToString("D"),
                    otroSocioId = Guid.CreateVersion7().ToString("D"),
                    personaId = personaId.ToString("D"),
                });
            if (tienePermiso)
            {
                cn.Execute(
                    """
                    INSERT INTO aud_rol (rol_id, nombre) VALUES (@rolId, 'CONSULTA_PADRON_SOCIOS');
                    INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                    VALUES (@rolId, 'd3.consultar_socios', 0);
                    INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                    SELECT usuario_id, @rolId, '2026-01-01', @asignadoPor
                    FROM aud_usuario WHERE nombre_usuario = @usuario;
                    """,
                    new
                    {
                        rolId = Guid.CreateVersion7().ToString("D"),
                        asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                        usuario,
                    });
            }
        }

        var traductor = new TraductorErrores();
        var grpc = new SociosGrpc(
            CrearServicioConsentimientos(reloj),
            CrearServicioRegistrarPersona(reloj),
            servicioPadron: new ServicioConsultarSocios(
                new UnidadDeTrabajo(CrearFabrica(), traductor, reloj),
                new SesionUsuarioRepositorio(), new SesionActual(), new PadronSociosRepositorio(), traductor, reloj));
        var contexto = new ContextoLlamadaGrpcPrueba(ct);
        var solicitud = new SICAFIN.Contratos.Socios.ConsultarSociosSolicitud { TamanoPagina = 1 };
        var sinSesion = await grpc.ConsultarSocios(solicitud, contexto);
        Assert.Equal("E-SEG-SESION", sinSesion.Error.Codigo);
        Assert.Empty(sinSesion.Socios);
        Assert.Empty(sinSesion.SiguienteCursor);

        var sesion = await IniciarSesionAsync(CrearServicioIniciarSesion(reloj, derivador), usuario, clave, ct);
        using var ambito = SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles);
        var primera = await grpc.ConsultarSocios(solicitud, contexto);
        if (!autorizado)
        {
            Assert.False(primera.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", primera.Error.Codigo);
            Assert.Empty(primera.Socios);
            Assert.Empty(primera.SiguienteCursor);
            return;
        }

        Assert.True(primera.Exito);
        var socio = Assert.Single(primera.Socios);
        Assert.Equal("PADRON-0001", socio.NumeroSocio);
        Assert.Equal("Ana Salazar", socio.Nombre);
        Assert.Equal("2026-01-01", socio.FechaIngreso);
        Assert.Equal("Cuenca", socio.Canton);
        Assert.Equal("0990000002", socio.Celular);
        Assert.Equal("ACTIVO", socio.Estado);
        Assert.Equal(socio.NumeroSocio, primera.SiguienteCursor);

        solicitud.Cursor = primera.SiguienteCursor;
        var segunda = await grpc.ConsultarSocios(solicitud, contexto);
        Assert.True(segunda.Exito);
        Assert.Equal("PADRON-0002", Assert.Single(segunda.Socios).NumeroSocio);
        Assert.Empty(segunda.Socios[0].Canton);
        Assert.Empty(segunda.Socios[0].Celular);
        Assert.Empty(segunda.SiguienteCursor);

        solicitud.TamanoPagina = 101;
        var invalida = await grpc.ConsultarSocios(solicitud, contexto);
        Assert.Equal("E-SOC-PAGINA-INVALIDA", invalida.Error.Codigo);
        Assert.Empty(invalida.Socios);
        Assert.Empty(invalida.SiguienteCursor);

        Assert.Equal("numero_socio,nombre,estado,fecha_ingreso,canton,celular", string.Join(",",
            SICAFIN.Contratos.Socios.SocioPadronResumen.Descriptor.Fields.InFieldNumberOrder()
                .Select(campo => campo.Name)));

        solicitud.Cursor = string.Empty;
        solicitud.TamanoPagina = 0;
        Assert.Equal(2, (await grpc.ConsultarSocios(solicitud, contexto)).Socios.Count);

        solicitud.Cursor = new string('x', 201);
        var cursorInvalido = await grpc.ConsultarSocios(solicitud, contexto);
        Assert.Equal("E-SOC-PAGINA-INVALIDA", cursorInvalido.Error.Codigo);
        Assert.Empty(cursorInvalido.Socios);

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE aud_usuario_rol SET hasta = '2026-01-02'
                WHERE usuario_id = @usuarioId
                  AND rol_id = (SELECT rol_id FROM aud_rol WHERE nombre = 'CONSULTA_PADRON_SOCIOS');
                """,
                new { usuarioId = sesion.UsuarioId.ToString("D") });
        }

        solicitud.Cursor = string.Empty;
        var huella = Huella(RutaBase);
        var revocada = await grpc.ConsultarSocios(solicitud, contexto);
        Assert.False(revocada.Exito);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", revocada.Error.Codigo);
        Assert.Empty(revocada.Socios);
        Assert.Empty(revocada.SiguienteCursor);
        Assert.Equal(huella, Huella(RutaBase));
    }

    [Fact]
    public async Task PadronEscritorio_ConsultaPorTlsUnaBaseTemporalConSesionReal()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "Clave!Padron-Local#2026";
        var personaId = PrepararEscenarioBase(new DerivadorClaves().Derivar(clave), otorgarPermisoSecretario: false);
        PrepararPadronHost(personaId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = PresentarReportePruebas.CrearCaHost(rsaCa);
        using var rsaServidor = RSA.Create(2048);
        using var emitido = PresentarReportePruebas.CrearCertificadoHost("CN=localhost", rsaServidor, certCa);
        var pfx = emitido.Export(X509ContentType.Pfx);
        using var certServidor = X509CertificateLoader.LoadPkcs12(pfx, password: null);
        CryptographicOperations.ZeroMemory(pfx);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [],
            EnvironmentName = "Development",
            ContentRootPath = CarpetaTemporal,
        });
        // Únicamente para esta prueba: sin valores heredados de la máquina ni endpoints fuera de loopback.
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AlmacenArchivos:Directorio"] = Path.Combine(CarpetaTemporal, "archivos"),
        });
        builder.WebHost.ConfigureKestrel(opciones => opciones.Listen(IPAddress.Loopback, 0, punto =>
        {
            punto.Protocols = HttpProtocols.Http2;
            punto.UseHttps(https =>
            {
                https.ServerCertificate = certServidor;
                https.ServerCertificateChain = new X509Certificate2Collection(certCa);
            });
        }));
        _ = ServidorGrpc.Configurar(builder);
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        var tareasProgramadas = Assert.Single(builder.Services,
            registro => registro.ImplementationType?.Name == "ServicioSegundoPlanoProcesos");
        builder.Services.Remove(tareasProgramadas);
        builder.Services.Replace(ServiceDescriptor.Singleton(_ => CrearFabrica()));

        await using var app = builder.Build();
        app.UseRateLimiter();
        RegistroServicios.Mapear(app, modulos);
        await app.StartAsync(ct);
        try
        {
            var direccion = Assert.Single(app.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses);
            Assert.StartsWith("https://127.0.0.1:", direccion, StringComparison.Ordinal);
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .IniciarSesionAsync(new IniciarSesionSolicitud
                {
                    ComandoId = new SICAFIN.Contratos.Comun.ComandoId { Valor = Guid.CreateVersion7().ToString("D") },
                    NombreUsuario = "secretario.personas",
                    Contrasenia = clave,
                    Dispositivo = "QA-Padron-Loopback",
                }, deadline: DateTime.UtcNow.AddSeconds(30), cancellationToken: ct);
            var login = await llamada.ResponseAsync;
            Assert.True(login.Exito, login.Error?.Mensaje);
            canal.EstablecerSesion(login.TokenSesion);
            var sesion = new ContextoSesionCliente(new ResultadoInicioSesionCliente(
                Guid.Parse(login.SesionUsuarioId), Guid.Parse(login.UsuarioId), login.NombreUsuario,
                login.TokenSesion, login.Roles.ToArray(), login.Permisos.ToArray()));

            async Task VerificarVistaAsync()
            {
                using var modelo = new PantallaSociosViewModel(canal);
                modelo.CambiarUsuario(sesion.UsuarioId);
                modelo.AplicarSesion(sesion);
                Assert.True(modelo.PuedeConsultarPadron);
                Assert.False(modelo.PuedeGestionarPersona);
                var vista = new PantallaSocios { DataContext = modelo };
                var ventana = new Window
                {
                    Title = "SICAFIN QA - Padron ficticio",
                    Content = vista,
                    Width = 1200,
                    Height = 760,
                };
                try
                {
                    ventana.Show();
                    Dispatcher.UIThread.RunJobs();
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        control => control.Name == "BotonConsultarPadron" && control.IsEffectivelyVisible);
                    await Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(boton.Command)
                        .ExecuteAsync(boton.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    Assert.Equal(8, modelo.FilasPadron.Count);
                    Assert.True(modelo.PuedeAvanzarPadron);
                    Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(),
                        texto => texto.IsEffectivelyVisible && texto.Text == "Caso Ficticio 1");
                    Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(),
                        texto => texto.IsEffectivelyVisible && texto.Text == "Ingreso: 01/01/2026");

                    await modelo.ConsultarPadronCommand.ExecuteAsync("Siguiente");
                    Assert.Equal("QA-0009", Assert.Single(modelo.FilasPadron).NumeroSocio);
                    Assert.False(modelo.PuedeAvanzarPadron);
                    await modelo.ConsultarPadronCommand.ExecuteAsync("Anterior");
                    Assert.Equal("QA-0001", modelo.FilasPadron[0].NumeroSocio);
                }
                finally
                {
                    ventana.Close();
                }
            }

            await SesionAvalonia.EjecutarAsync(VerificarVistaAsync);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private void PrepararPadronHost(Guid modeloPersonaId)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, 'CONSULTA_PADRON_SOCIOS');
            INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rol, 'd3.consultar_socios', 0);
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            SELECT usuario_id, @rol, '2026-01-01', @sistema
            FROM aud_usuario WHERE nombre_usuario = 'secretario.personas';
            """,
            new { rol = Guid.CreateVersion7().ToString("D"), sistema = SesionActual.UsuarioSistemaId.ToString("D") },
            tx);

        for (var i = 1; i <= 9; i++)
        {
            cn.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento)
                SELECT @persona, 'N', 'P', @numero, 'Caso', @apellido,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, 0, 0
                FROM per_persona WHERE persona_id = @modelo;
                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socio, @persona, @numero, '2026-01-01', 'ACTIVO', 1);
                """,
                new
                {
                    persona = Guid.CreateVersion7().ToString("D"),
                    socio = Guid.CreateVersion7().ToString("D"),
                    modelo = modeloPersonaId.ToString("D"),
                    numero = FormattableString.Invariant($"QA-{i:0000}"),
                    apellido = FormattableString.Invariant($"Ficticio {i}"),
                },
                tx);
        }

        tx.Commit();
    }

    private Guid PrepararEscenarioBase(string hashClave, bool otorgarPermisoSecretario)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO reg_provincia (provincia_id, nombre) VALUES ('01', 'Azuay');
            INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('0101', '01', 'Cuenca');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (@parroquiaId, '0101', 'Bellavista', 'URBANA');
            """,
            new { parroquiaId = ParroquiaPruebaId },
            tx);

        var personaExistenteId = Guid.CreateVersion7();
        var personaSecretarioId = Guid.CreateVersion7();
        var personaCajeroId = Guid.CreateVersion7();
        var usuarioSecretarioId = Guid.CreateVersion7();
        var usuarioCajeroId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaExistenteId, 'N', 'C', @cedulaExistente, 'Ana', 'Salazar', NULL,
                '1988-05-14', 'F', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-20T10:00:00.000Z'
            );
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSecretarioId, 'N', 'C', '0102030429', 'Mateo', 'Secretario', NULL,
                '1990-01-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 110000, 0, '2026-11-20T10:00:00.000Z'
            );
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaCajeroId, 'N', 'C', '0102030437', 'Diego', 'Cajero', NULL,
                '1991-03-11', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-20T10:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioSecretarioId, @personaSecretarioId, 'secretario.personas', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioCajeroId, @personaCajeroId, 'cajero.personas', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioSecretarioId, @rolSecretarioId, '2026-01-01', NULL, @asignadoPor);
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioCajeroId, @rolCajeroId, '2026-01-01', NULL, @asignadoPor);
            """,
            new
            {
                personaExistenteId = personaExistenteId.ToString("D"),
                cedulaExistente = CedulaExistente,
                personaSecretarioId = personaSecretarioId.ToString("D"),
                personaCajeroId = personaCajeroId.ToString("D"),
                usuarioSecretarioId = usuarioSecretarioId.ToString("D"),
                usuarioCajeroId = usuarioCajeroId.ToString("D"),
                hashClave,
                rolSecretarioId = RolSecretarioId.ToString("D"),
                rolCajeroId = RolCajeroId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);

        if (otorgarPermisoSecretario)
        {
            cn.Execute(
                "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId = RolSecretarioId.ToString("D"), permiso = ServicioRegistrarPersona.PermisoRegistrarPersona },
                tx);
        }

        tx.Commit();
        return personaExistenteId;
    }

    private void OtorgarPermisoARol(Guid rolId)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
            new { rolId = rolId.ToString("D"), permiso = ServicioRegistrarPersona.PermisoRegistrarPersona },
            tx);
        tx.Commit();
    }

    private static Guid InsertarPersonaMinima(SqliteConnection cn, string cedula)
    {
        var id = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @id, 'N', 'C', @cedula, 'Persona', 'Destino', NULL,
                '1995-01-01', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-11-20T10:00:00.000Z'
            );
            """,
            new { id = id.ToString("D"), cedula });
        return id;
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
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Estacion-Secretaria"),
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
            new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioRegistrarPersona CrearServicioRegistrarPersona(TimeProvider reloj, IAlmacenArchivoDigital? almacen = null)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var archivos = new ArchivoDigitalRepositorio();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarPersona(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            archivos,
            consentimientos,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            almacen);
    }

    private ServicioRegistrarConsentimientoDeDatos CrearServicioConsentimientos(TimeProvider reloj, IAlmacenArchivoDigital? almacen = null)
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
            almacen);
    }

    private sealed class ConsentimientoQueFallaAlInsertarRepositorio(IConsentimientoDatosRepositorio interno) : IConsentimientoDatosRepositorio
    {
        public Task<IReadOnlyList<ConsentimientoDatos>> ListarPorPersona(ITransaccionUnidadDeTrabajo transaccion, Guid personaId, CancellationToken ct = default) =>
            interno.ListarPorPersona(transaccion, personaId, ct);

        public Task<ConsentimientoDatos?> ObtenerPorId(ITransaccionUnidadDeTrabajo transaccion, Guid consentimientoId, CancellationToken ct = default) =>
            interno.ObtenerPorId(transaccion, consentimientoId, ct);

        public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, ConsentimientoDatos consentimiento, CancellationToken ct = default) =>
            Task.FromException(new SqliteException("SQLite Error 19: fallo inducido para verificar compensación.", 19));
    }

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.socios.v1.ServicioSocios/Prueba";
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
    private static readonly Assembly EnsambladoProtobuf = typeof(ServerCallContext).Assembly.GetReferencedAssemblies()
        .Select(Assembly.Load)
        .FirstOrDefault(a => a.GetName().Name == "Google.Protobuf")
        ?? Assembly.Load("Google.Protobuf");

    private static object CrearMensajeContrato(string nombreCompleto)
    {
        var tipo = EnsambladoContratos.GetType(nombreCompleto, throwOnError: true)!;
        return Activator.CreateInstance(tipo)!;
    }

    private static object CrearComandoIdContrato(Guid id)
    {
        var cmd = CrearMensajeContrato("SICAFIN.Contratos.Comun.ComandoId");
        FijarPropiedad(cmd, "Valor", id.ToString("D"));
        return cmd;
    }

    private static object CrearByteStringContrato(byte[] bytes)
    {
        var tipo = EnsambladoProtobuf.GetType("Google.Protobuf.ByteString", throwOnError: true)!;
        var metodo = tipo.GetMethod("CopyFrom", [typeof(byte[])])!;
        return metodo.Invoke(null, [bytes])!;
    }

    private static object CrearSolicitudActualizarContactosGrpc(
        Guid comandoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal)
    {
        var req = CrearMensajeContrato("SICAFIN.Contratos.Socios.ActualizarContactosPersonaSolicitud");
        FijarPropiedad(req, "ComandoId", CrearComandoIdContrato(comandoId));
        FijarPropiedad(req, "PersonaId", personaId.ToString("D"));
        var c = CrearMensajeContrato("SICAFIN.Contratos.Socios.ContactoPersonaEntrada");
        FijarPropiedad(c, "Tipo", tipo);
        FijarPropiedad(c, "Valor", valor);
        FijarPropiedad(c, "Principal", principal);
        AgregarAColeccion(req, "Contactos", c);
        return req;
    }

    private static void FijarPropiedad(object instancia, string propiedad, object? valor) =>
        instancia.GetType().GetProperty(propiedad)!.SetValue(instancia, valor);

    private static object? ObtenerPropiedad(object instancia, string propiedad) =>
        instancia.GetType().GetProperty(propiedad)!.GetValue(instancia);

    private static void AgregarAColeccion(object instancia, string propiedad, object elemento)
    {
        var lista = (IList)ObtenerPropiedad(instancia, propiedad)!;
        lista.Add(elemento);
    }

    private static string? ObtenerCodigoErrorContrato(object respuesta)
    {
        var error = ObtenerPropiedad(respuesta, "Error");
        return error is null ? null : (string?)ObtenerPropiedad(error, "Codigo");
    }

    private static string ObtenerMensajeErrorContrato(object respuesta)
    {
        var error = ObtenerPropiedad(respuesta, "Error");
        return error is null ? string.Empty : (string?)ObtenerPropiedad(error, "Mensaje") ?? string.Empty;
    }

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
}
