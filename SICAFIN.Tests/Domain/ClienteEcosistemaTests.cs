using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Ecosistema Client Fineract: identificadores, direcciones y familiares.
/// </summary>
public sealed class ClienteEcosistemaTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string Usuario = "USER_PRUEBA";

    private static int _secuencialEco;
    private static string SiguienteNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _secuencialEco) + 500000);

    private static Cliente CrearCliente(string documento = "1101010104") =>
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
        var cliente = CrearCliente();

        Assert.Single(cliente.Identificadores);
        var principal = cliente.Identificadores[0];
        Assert.Equal(TipoDocumento.Cedula, principal.TipoDocumento);
        Assert.Equal("1101010104", principal.Numero);
        Assert.True(principal.EstaActivo);
    }

    [Fact]
    public void AgregarIdentificador_DuplicadoMismoCliente_Lanza()
    {
        var cliente = CrearCliente();
        cliente.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456");

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cliente.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456"));
    }

    [Fact]
    public void DesactivarIdentificador_UltimoActivo_Lanza()
    {
        var cliente = CrearCliente();
        var unico = cliente.Identificadores[0];

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cliente.DesactivarIdentificador(unico.Id));
    }

    [Fact]
    public void AgregarDireccion_DesactivaAnteriorDelMismoTipo()
    {
        var cliente = CrearCliente();
        var primera = cliente.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        var segunda = cliente.AgregarDireccion(TipoDireccion.Domicilio, "Guayaquil", "Guayas", calle: "Av. 2");

        Assert.False(primera.EsActiva);
        Assert.True(segunda.EsActiva);
        Assert.Equal(2, cliente.Direcciones.Count);
    }

    [Fact]
    public void AgregarFamiliar_ComoReferencia_Ok()
    {
        var cliente = CrearCliente();
        var familiar = cliente.AgregarFamiliar("Maria", Parentesco.ReferenciaPersonal, apellidos: "Lopez", telefono: "0999999999");

        Assert.Single(cliente.Familiares);
        Assert.Equal("Maria Lopez", familiar.NombreCompleto);
    }
}
