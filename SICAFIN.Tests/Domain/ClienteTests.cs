using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Aportes;
using System.Reflection;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Clientes.Eventos;

namespace SICAFIN.Tests.Domain;

public class ClienteTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string CedulaValida = "1101010104";
    private const string OtraCedulaValida = "1701234567";
    private const string UsuarioId = "USER_PRUEBA";

    private static int _secuencialPrueba;

    private static string SiguienteNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialPrueba));

    private static Cliente CrearCliente(
        string? numeroCliente = null,
        string documento = CedulaValida,
        string nombres = "Juan",
        string apellidos = "Perez") =>
        Cliente.Crear(
            numeroCliente ?? SiguienteNumero(),
            documento,
            TipoDocumento.Cedula,
            nombres,
            apellidos,
            SucursalId,
            new DateOnly(1990, 1, 1),
            UsuarioId);

    [Fact]
    public void Crear_ClienteConCedulaValida()
    {
        var cliente = Cliente.Crear(
            SiguienteNumero(),
            CedulaValida,
            TipoDocumento.Cedula,
            "Juan Carlos",
            "Perez Lopez",
            SucursalId,
            new DateOnly(1990, 1, 1),
            UsuarioId);

        Assert.True(GeneradorNumeroCliente.EsValido(cliente.NumeroCliente));
        Assert.Equal(CedulaValida, cliente.NumeroDocumento);
        Assert.Equal("Juan Carlos", cliente.Nombres);
        Assert.Equal("Perez Lopez", cliente.Apellidos);
        Assert.Equal(EstadoCliente.Pendiente, cliente.Estado); // Estado inicial: Pendiente
        Assert.Equal("Juan Carlos Perez Lopez", cliente.NombreCompleto);
        Assert.False(cliente.EstaActivo); // No está activo, está pendiente
        Assert.True(cliente.EstaPendiente);
    }

    [Fact]
    public void Crear_LanzaExcepcionConNumeroClienteInvalido()
    {
        Assert.Contains("El número de cliente no tiene un formato válido", Assert.Throws<DomainException>(() => Cliente.Crear(
            "NUMERO-MALO",
            CedulaValida,
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            DateOnly.FromDateTime(DateTime.Now),
            UsuarioId)).Message);
    }

    [Fact]
    public void Crear_LanzaExcepcionSinUsuarioRegistro()
    {
        Assert.Contains("El usuario que registra es obligatorio", Assert.Throws<DomainException>(() => Cliente.Crear(
            SiguienteNumero(),
            CedulaValida,
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            DateOnly.FromDateTime(DateTime.Now),
            "  ")).Message);
    }

    [Fact]
    public void Crear_GeneraEventoClienteRegistrado()
    {
        var cliente = CrearCliente();

        Assert.Single(cliente.Eventos);
        var evento = Assert.IsType<ClienteRegistrado>(cliente.Eventos[0]);
        Assert.Equal(cliente.NumeroCliente, evento.NumeroCliente);
    }

    [Fact]
    public void Crear_LanzaExcepcionConCedulaInvalida()
    {
        Assert.Contains("La cédula ecuatoriana no es válida", Assert.Throws<DomainException>(() => Cliente.Crear(
            SiguienteNumero(),
            "0000000001",
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            DateOnly.FromDateTime(DateTime.Now),
            UsuarioId)).Message);
    }

    [Fact]
    public void Crear_LanzaExcepcionConNombreVacio()
    {
        Assert.Contains("Los nombres son obligatorios", Assert.Throws<DomainException>(() => Cliente.Crear(
            SiguienteNumero(),
            CedulaValida,
            TipoDocumento.Cedula,
            "",
            "Perez",
            SucursalId,
            DateOnly.FromDateTime(DateTime.Now),
            UsuarioId)).Message);
    }

    [Fact]
    public void Aprobar_ClientePendiente()
    {
        var cliente = CrearCliente();

        cliente.Aprobar(UsuarioId);

        Assert.Equal(EstadoCliente.Activo, cliente.Estado);
        Assert.True(cliente.EstaActivo);
        Assert.NotNull(cliente.AprobadoPorUsuarioId);
        Assert.Equal(UsuarioId, cliente.AprobadoPorUsuarioId);
        Assert.NotNull(cliente.FechaAprobacion);
        Assert.Equal(2, cliente.Eventos.Count);
        Assert.IsType<ClienteAprobado>(cliente.Eventos[1]);
    }

    [Fact]
    public void Rechazar_ClientePendiente()
    {
        var cliente = CrearCliente();

        const string motivo = "Documentación incompleta";
        cliente.Rechazar(UsuarioId, motivo);

        Assert.Equal(EstadoCliente.Rechazado, cliente.Estado);
        Assert.True(cliente.EstaRechazado);
        Assert.NotNull(cliente.RechazadoPorUsuarioId);
        Assert.Equal(UsuarioId, cliente.RechazadoPorUsuarioId);
        Assert.Equal(motivo, cliente.MotivoRechazo);
        Assert.NotNull(cliente.FechaRechazo);
    }

    [Fact]
    public void Cerrar_ClienteActivo()
    {
        var cliente = CrearCliente();

        cliente.Aprobar(UsuarioId);
        cliente.Cerrar(UsuarioId, "Solicitud de retiro");

        Assert.Equal(EstadoCliente.Cerrado, cliente.Estado);
        Assert.True(cliente.EstaCerrado);
        Assert.NotNull(cliente.CerradoPorUsuarioId);
        Assert.Equal(UsuarioId, cliente.CerradoPorUsuarioId);
        Assert.NotNull(cliente.FechaCierre);
    }

    [Fact]
    public void Cerrar_LanzaExcepcionSiNoEstaActivo()
    {
        var cliente = CrearCliente();

        Assert.Contains("Solo se pueden cerrar clientes activos o suspendidos", Assert.Throws<DomainException>(() => cliente.Cerrar(UsuarioId)).Message);
    }

    [Fact]
    public void Suspender_ClienteActivo()
    {
        var cliente = CrearCliente();

        cliente.Aprobar(UsuarioId);
        cliente.Suspender(UsuarioId, "Cuenta en mora");

        Assert.Equal(EstadoCliente.Suspendido, cliente.Estado);
        Assert.True(cliente.EstaSuspendido);
    }

    [Fact]
    public void Reactivar_ClienteSuspendido()
    {
        var cliente = CrearCliente();

        cliente.Aprobar(UsuarioId);
        cliente.Suspender(UsuarioId);
        cliente.Reactivar(UsuarioId);

        Assert.Equal(EstadoCliente.Activo, cliente.Estado);
        Assert.True(cliente.EstaActivo);
    }

    [Fact]
    public void Actualizar_ModificaDatos()
    {
        var cliente = CrearCliente();

        cliente.Actualizar("Carlos", "Lopez");

        Assert.Equal("Carlos", cliente.Nombres);
        Assert.Equal("Lopez", cliente.Apellidos);
        Assert.Equal("Carlos Lopez", cliente.NombreCompleto);
    }

    [Fact]
    public void HistorialEstados_RegistraCambios()
    {
        var cliente = CrearCliente();

        // Inicialmente tiene 1 entrada en el historial (creación)
        Assert.Single(cliente.HistorialEstados);

        cliente.Aprobar(UsuarioId);
        Assert.Equal(2, cliente.HistorialEstados.Count);

        cliente.Cerrar(UsuarioId);
        Assert.Equal(3, cliente.HistorialEstados.Count);
    }

    [Fact]
    public void SuspenderYRetirar_EmitenDesactivado_YCerrarDesdeSuspendido()
    {
        var cliente = CrearCliente();
        cliente.Aprobar(UsuarioId);

        cliente.Suspender(UsuarioId);
        Assert.Contains(cliente.Eventos, e => e is ClienteDesactivado);

        cliente.Cerrar(UsuarioId);
        Assert.Equal(EstadoCliente.Cerrado, cliente.Estado);
    }

    // ---- Domicilio e identificadores --------------------------------------------------------

    private static Cliente CrearConDomicilio(Direccion? domicilio = null) => Cliente.Crear("CLI-01-000001", "1101010104",
        TipoDocumento.Cedula, "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026, 10, 5), "operador", domicilio);

    [Fact]
    public void EditarDomicilio_ConservaIdYSincronizaResumen()
    {
        var cliente = CrearConDomicilio(new Direccion("Calle Uno", "12", "Loja", "Loja"));
        var id = cliente.Direcciones.Single().Id;
        cliente.ActualizarDireccion(id, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle Dos", null, "Ecuador", null, null);
        Assert.Equal(id, Assert.Single(cliente.Direcciones).Id);
        Assert.Equal("Cuenca", cliente.Direccion?.Ciudad);
        Assert.Equal("12", cliente.Direccion?.Numero);
        cliente.Actualizar("Juan", "Pérez", new Direccion("Calle Tres", "20", "Quito", "Pichincha"));
        Assert.Equal(id, Assert.Single(cliente.Direcciones).Id);
        Assert.Equal("20", cliente.Direcciones.Single().Linea1);
    }

    [Fact]
    public void CambiarTipo_DesactivaOtraDelTipoYSincronizaDomicilio()
    {
        var cliente = CrearConDomicilio(new Direccion("Calle Uno", null, "Loja", "Loja"));
        var anterior = cliente.Direcciones.Single();
        var negocio = cliente.AgregarDireccion(TipoDireccion.Negocio, "Loja", "Loja", "Local");
        cliente.ActualizarDireccion(negocio.Id, TipoDireccion.Domicilio, "Loja", "Loja", "Nuevo domicilio", null, null, null, null);
        Assert.False(anterior.EsActiva);
        Assert.Single(cliente.Direcciones, d => d.EsActiva && d.Tipo == TipoDireccion.Domicilio);
        Assert.Equal("Nuevo domicilio", cliente.Direccion?.Calle);
    }

    [Fact]
    public void DireccionInvalida_NoDesactivaDomicilioAnterior()
    {
        var cliente = CrearConDomicilio(new Direccion("Calle Uno", null, "Loja", "Loja"));
        Assert.Contains("La ciudad/cantón es obligatoria", Assert.Throws<DomainException>(() => cliente.AgregarDireccion(TipoDireccion.Domicilio, "", "Loja")).Message);
        Assert.True(cliente.Direcciones.Single().EsActiva);
    }

    [Fact]
    public void EditarDocumentoPrincipal_ActualizaResumenYConservaId()
    {
        var cliente = CrearConDomicilio(); var id = cliente.Identificadores.Single().Id;
        cliente.ActualizarIdentificador(id, TipoDocumento.Cedula, "1701234567", null, null, null);
        Assert.Equal("1701234567", cliente.NumeroDocumento);
        Assert.Equal(id, cliente.Identificadores.Single().Id);
        Assert.Contains("La cédula ecuatoriana no es válida", Assert.Throws<DomainException>(() => cliente.ActualizarIdentificador(id, TipoDocumento.Cedula, "123", null, null, null)).Message);
        Assert.Equal("1701234567", cliente.NumeroDocumento);
    }

    [Fact]
    public void Edicion_AjenaODuplicada_NoModificaIdentificadores()
    {
        var cliente = CrearConDomicilio(); var principal = cliente.Identificadores.Single();
        cliente.AgregarIdentificador(TipoDocumento.Pasaporte, "PAS12345");
        Assert.Contains("Ya existe otro identificador con ese tipo y número", Assert.Throws<DomainException>(() => cliente.ActualizarIdentificador(principal.Id, TipoDocumento.Pasaporte, "PAS12345", null, null, null)).Message);
        Assert.Contains("La dirección no pertenece a este cliente", Assert.Throws<DomainException>(() => cliente.ActualizarDireccion(Guid.NewGuid(), TipoDireccion.Domicilio, "Loja", "Loja", null, null, null, null, null)).Message);
        Assert.Equal("1101010104", cliente.NumeroDocumento);
    }

    [Fact]
    public void ClienteCerrado_NoPermiteEditarRelacionados()
    {
        var cliente = CrearConDomicilio(new Direccion("Calle Uno", null, "Loja", "Loja"));
        cliente.Aprobar("operador"); cliente.Cerrar("operador", "Prueba");
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cliente.ActualizarDireccion(cliente.Direcciones.Single().Id, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle Dos", null, null, null, null)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cliente.ActualizarIdentificador(cliente.Identificadores.Single().Id, TipoDocumento.Cedula, "1701234567", null, null, null)).Message);
    }

    [Fact]
    public void EditarRechazaFamiliarAjenoYDatosInvalidosSinMutar()
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026,10,5), "operador");
        var familiar = cliente.AgregarFamiliar("Ana", Parentesco.Madre);
        Assert.Contains("El familiar/referencia no pertenece a este cliente", Assert.Throws<DomainException>(()=>cliente.ActualizarFamiliar(Guid.NewGuid(),"Otro",Parentesco.Madre,null,null,null,null,false,null)).Message);
        Assert.Contains("Los nombres del familiar/referencia son obligatorios", Assert.Throws<DomainException>(()=>cliente.ActualizarFamiliar(familiar.Id,"",Parentesco.Madre,null,null,null,null,false,null)).Message);
        Assert.Equal("Ana", familiar.Nombres);
    }

    private static int _sec;

    private static string NuevoNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _sec) + 700000);

    private static Cliente NuevoCliente(string cedula = "1101010104") =>
        Cliente.Crear(NuevoNumero(), cedula, TipoDocumento.Cedula, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");

    [Fact]
    public void Cliente_Retirar_DesdeActivo_Ok()
    {
        var c = NuevoCliente();
        c.Aprobar("USER_PRUEBA");
        c.Retirar("USER_PRUEBA", "A solicitud");

        Assert.Equal(EstadoCliente.Retirado, c.Estado);
        Assert.True(c.EstaRetirado);
    }

    [Fact]
    public void Cliente_Retirar_DesdePendiente_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("Solo se pueden retirar clientes activos o suspendidos", Assert.Throws<DomainException>(() => c.Retirar("USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Retirar_SinUsuario_Lanza()
    {
        var c = NuevoCliente();
        c.Aprobar("USER_PRUEBA");
        Assert.Contains("El ID del usuario es obligatorio", Assert.Throws<DomainException>(() => c.Retirar("  ")).Message);
    }

    [Fact]
    public void Cliente_ActualizarFamiliar_YEliminar_Ok()
    {
        var c = NuevoCliente();
        var f = c.AgregarFamiliar("Maria", Parentesco.ReferenciaPersonal, apellidos: "Lopez");

        c.ActualizarFamiliar(f.Id, "Maria Elena", Parentesco.Hermano, "Lopez", "0999999999",
            null, null, false, "Comerciante");

        Assert.Equal("Maria Elena", f.Nombres);
        Assert.Equal(Parentesco.Hermano, f.Parentesco);

        c.EliminarFamiliar(f.Id);
        Assert.Empty(c.Familiares);
    }

    [Fact]
    public void Cliente_EliminarFamiliar_Inexistente_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("El familiar/referencia no pertenece a este cliente", Assert.Throws<DomainException>(() => c.EliminarFamiliar(Guid.CreateVersion7())).Message);
    }

    [Fact]
    public void Cliente_DesactivarYReactivar_Identificador_Ok()
    {
        var c = NuevoCliente();
        var extra = c.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456");

        c.DesactivarIdentificador(extra.Id);
        Assert.False(extra.EstaActivo);

        c.ReactivarIdentificador(extra.Id);
        Assert.True(extra.EstaActivo);
    }

    [Fact]
    public void Cliente_ActualizarIdentificador_Ok()
    {
        var c = NuevoCliente();
        var extra = c.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456");

        c.ActualizarIdentificador(extra.Id, TipoDocumento.Pasaporte, "XYZ987654", "Actualizado", null, null);

        Assert.Equal("XYZ987654", extra.Numero);
    }

    [Fact]
    public void Cliente_ActualizarDireccion_YDesactivar_Ok()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");

        c.ActualizarDireccion(d.Id, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle 2", null, null, null, null);
        Assert.Equal("Cuenca", d.Ciudad);

        c.DesactivarDireccion(d.Id);
        Assert.False(d.EsActiva);
    }

    [Fact]
    public void Cliente_ObtenerUltimoCambio_YTiempoEnEstado_Ok()
    {
        var c = NuevoCliente();
        Assert.NotNull(c.ObtenerUltimoCambioEstado());

        c.Aprobar("USER_PRUEBA");
        var ultimo = c.ObtenerUltimoCambioEstado();
        Assert.NotNull(ultimo);
        Assert.Equal(EstadoCliente.Activo, ultimo!.EstadoNuevo);
        Assert.True(c.ObtenerTiempoEnEstadoActual() >= TimeSpan.Zero);
    }

    [Fact]
    public void Familiar_Edad_SinNacimiento_Null_YConNacimiento_RangoValido()
    {
        var c = NuevoCliente();
        var sinFecha = c.AgregarFamiliar("Ana", Parentesco.Hijo);
        Assert.Null(sinFecha.Edad);

        var hace20 = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20));
        var conFecha = c.AgregarFamiliar("Luis", Parentesco.Hijo, fechaNacimiento: hace20);
        Assert.NotNull(conFecha.Edad);
        Assert.InRange(conFecha.Edad!.Value, 19, 21);
    }

    private static Cliente ClienteActivo()
    {
        var c = NuevoCliente();
        c.Aprobar("USER_PRUEBA");
        return c;
    }

    [Fact]
    public void Cliente_Actualizar_EnCerrado_Lanza()
    {
        var c = ClienteActivo();
        c.Cerrar("USER_PRUEBA");
        Assert.Contains("No se puede actualizar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => c.Actualizar("Ana", "Torres")).Message);
    }

    [Fact]
    public void Cliente_Actualizar_ConDireccion_CreaYDomicilia()
    {
        var c = NuevoCliente();
        c.Actualizar("Ana", "Torres", direccion: new Direccion("Av. 1", "123", "Quito", "Pichincha"));
        Assert.Equal("Ana", c.Nombres);
        Assert.NotNull(c.Direccion);
        c.Actualizar("Ana", "Torres", direccion: new Direccion("Av. 2", "456", "Cuenca", "Azuay"));
        Assert.Equal("Cuenca", c.Direccion!.Ciudad);
        c.Actualizar("Ana", "Torres");
        Assert.Null(c.Direccion);
    }

    [Fact]
    public void Cliente_Aprobar_DosVecesYSinUsuario_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("El ID del usuario aprobador es obligatorio", Assert.Throws<DomainException>(() => c.Aprobar("  ")).Message);
        c.Aprobar("USER_PRUEBA");
        Assert.Contains("Solo se pueden aprobar clientes en estado Pendiente", Assert.Throws<DomainException>(() => c.Aprobar("USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Rechazar_SinUsuarioYSinMotivo_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("El ID del usuario que rechaza es obligatorio", Assert.Throws<DomainException>(() => c.Rechazar("  ", "Motivo")).Message);
        Assert.Contains("El motivo del rechazo es obligatorio", Assert.Throws<DomainException>(() => c.Rechazar("USER_PRUEBA", "  ")).Message);
        var a = ClienteActivo();
        Assert.Contains("Solo se pueden rechazar clientes en estado Pendiente", Assert.Throws<DomainException>(() => a.Rechazar("USER_PRUEBA", "Tarde")).Message);
    }

    [Fact]
    public void Cliente_Cerrar_Suspender_Reactivar_Errores_Lanza()
    {
        var p = NuevoCliente();
        Assert.Contains("Solo se pueden cerrar clientes activos o suspendidos", Assert.Throws<DomainException>(() => p.Cerrar("  ")).Message);
        Assert.Contains("Solo se pueden suspender clientes activos", Assert.Throws<DomainException>(() => p.Suspender("USER_PRUEBA")).Message);
        Assert.Contains("El ID del usuario es obligatorio", Assert.Throws<DomainException>(() => ClienteActivo().Suspender("  ")).Message);
        var a = ClienteActivo();
        Assert.Contains("Solo se pueden reactivar clientes suspendidos", Assert.Throws<DomainException>(() => a.Reactivar("USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Crear_DocumentosInvalidos_Lanza()
    {
        Assert.Contains("El número de documento es obligatorio", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "  ",
            TipoDocumento.Cedula, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
        Assert.Contains("El RUC no es válido", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "1234567890123",
            TipoDocumento.Ruc, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
        Assert.Contains("El pasaporte debe tener entre", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "AB",
            TipoDocumento.Pasaporte, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
        Assert.Contains("Los apellidos son obligatorios", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "1101010104",
            TipoDocumento.Cedula, "Juan", "  ", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Crear_PasaporteValido_Ok()
    {
        var c = Cliente.Crear(NuevoNumero(), "ABC123456", TipoDocumento.Pasaporte, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");
        Assert.Equal("ABC123456", c.NumeroDocumento);
    }

    private static readonly DateOnly F0 = new(2026, 1, 1);

    [Fact]
    public void Cliente_Cerrado_NoPermiteModificarIdentificadoresNiFamiliares()
    {
        var cli = Cliente.Crear("CLI-01-000001", "1710034065", TipoDocumento.Cedula, "Ana", "Paz",
            Guid.CreateVersion7(), F0, "u");
        cli.Aprobar("u");
        var pas = cli.AgregarIdentificador(TipoDocumento.Pasaporte, "AB123456");
        var fam = cli.AgregarFamiliar("Luis", Parentesco.Hermano);
        var dir = cli.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", "Calle 1");

        cli.Cerrar("u", "Retiro voluntario");

        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.DesactivarIdentificador(pas.Id)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.ReactivarIdentificador(pas.Id)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.EliminarFamiliar(fam.Id)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.DesactivarDireccion(dir.Id)).Message);
    }

    private const string Usuario = "USER_PRUEBA";

    private static int _secuencialEco;

    private static string SiguienteNumeroOtraSerie() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialEco) + 500000);

    private static Cliente CrearClienteConDocumento(string documento = "1101010104") =>
        Cliente.Crear(
            SiguienteNumero(),
            documento,
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            new DateOnly(1990, 1, 1),
            Usuario);

    [Fact]
    public void Crear_AgregaIdentificadorPrincipal()
    {
        var cliente = CrearClienteConDocumento();

        Assert.Single(cliente.Identificadores);
        var principal = cliente.Identificadores[0];
        Assert.Equal(TipoDocumento.Cedula, principal.TipoDocumento);
        Assert.Equal("1101010104", principal.Numero);
        Assert.True(principal.EstaActivo);
    }

    [Fact]
    public void AgregarIdentificador_DuplicadoMismoCliente_Lanza()
    {
        var cliente = CrearClienteConDocumento();
        cliente.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456");

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cliente.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456"));
    }

    [Fact]
    public void DesactivarIdentificador_UltimoActivo_Lanza()
    {
        var cliente = CrearClienteConDocumento();
        var unico = cliente.Identificadores[0];

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cliente.DesactivarIdentificador(unico.Id));
    }

    [Fact]
    public void AgregarDireccion_DesactivaAnteriorDelMismoTipo()
    {
        var cliente = CrearClienteConDocumento();
        var primera = cliente.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        var segunda = cliente.AgregarDireccion(TipoDireccion.Domicilio, "Guayaquil", "Guayas", calle: "Av. 2");

        Assert.False(primera.EsActiva);
        Assert.True(segunda.EsActiva);
        Assert.Equal(2, cliente.Direcciones.Count);
    }

    [Fact]
    public void AgregarFamiliar_ComoReferencia_Ok()
    {
        var cliente = CrearClienteConDocumento();
        var familiar = cliente.AgregarFamiliar("Maria", Parentesco.ReferenciaPersonal, apellidos: "Lopez", telefono: "0999999999");

        Assert.Single(cliente.Familiares);
        Assert.Equal("Maria Lopez", familiar.NombreCompleto);
    }
}
