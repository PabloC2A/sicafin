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
}
