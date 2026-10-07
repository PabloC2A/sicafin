using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Personal / oficial de crédito (m_staff) y encargado del cliente.
/// </summary>
public sealed class PersonalTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private static int _secuencialPersonal;
    private static string SiguienteNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialPersonal) + 600000);

    private static Personal CrearOficial() =>
        Personal.Crear("Ana", "Torres", "1101010104", "0999999999", SucursalId,
            esOficialCredito: true, puesto: "Oficial de crédito");

    [Fact]
    public void Crear_CedulaInvalida_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Personal.Crear("Ana", "Torres", "999", "0999999999", SucursalId, esOficialCredito: true));
    }

    [Fact]
    public void Crear_OkYDesactivar()
    {
        var oficial = CrearOficial();

        Assert.Equal("Ana Torres", oficial.NombreCompleto);
        Assert.True(oficial.EsOficialCredito);
        oficial.Desactivar();
        Assert.False(oficial.Activo);
    }

    [Fact]
    public void Crear_EmiteEventoRegistrado()
    {
        var oficial = CrearOficial();

        var evento = Assert.Single(oficial.Eventos);
        var registrado = Assert.IsType<SICAFIN.Domain.Personal.Eventos.PersonalRegistrado>(evento);
        Assert.Equal(oficial.Id, registrado.PersonalId);
        Assert.True(registrado.EsOficialCredito);
    }

    [Fact]
    public void Desactivar_EmiteEvento()
    {
        var oficial = CrearOficial();
        oficial.LimpiarEventos();

        oficial.Desactivar("Salida");

        var evento = Assert.Single(oficial.Eventos);
        var desactivado = Assert.IsType<SICAFIN.Domain.Personal.Eventos.PersonalDesactivado>(evento);
        Assert.Equal("Salida", desactivado.Motivo);
    }

    [Fact]
    public void EnlazarUsuario_Inactivo_Lanza()
    {
        var oficial = CrearOficial();
        oficial.Desactivar();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            oficial.EnlazarUsuario(Guid.CreateVersion7()));
    }

    [Fact]
    public void AsignarOficial_ClienteCerrado_Lanza()
    {
        var cliente = Cliente.Crear(
            SiguienteNumero(),
            "1701234567",
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            new DateOnly(1990, 1, 1),
            "USER_PRUEBA");
        cliente.Aprobar("USER_PRUEBA");
        cliente.Cerrar("USER_PRUEBA", "Prueba");

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cliente.AsignarOficial(Guid.CreateVersion7()));
    }

    [Fact]
    public void AsignarOficial_OkYNulo()
    {
        var cliente = Cliente.Crear(
            SiguienteNumero(),
            "1101010104",
            TipoDocumento.Cedula,
            "Juan",
            "Perez",
            SucursalId,
            new DateOnly(1990, 1, 1),
            "USER_PRUEBA");
        var oficialId = Guid.CreateVersion7();

        cliente.AsignarOficial(oficialId);
        Assert.Equal(oficialId, cliente.OficialId);

        cliente.AsignarOficial(null);
        Assert.Null(cliente.OficialId);
    }
}
