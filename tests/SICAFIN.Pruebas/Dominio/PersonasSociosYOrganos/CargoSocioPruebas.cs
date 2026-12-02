using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-43")]
public sealed class CargoSocioPruebas
{
    private static readonly DateOnly Fecha = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public void Condonar_AplicaMaquinaDeEstadosES20()
    {
        var resolucion = CrearResolucionPrueba();

        var pendiente = CargoSocio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Fecha,
            valor: 1000,
            pagado: 250,
            EstadoCargoSocio.Pendiente).Valor;

        var condonado = pendiente.Condonar(resolucion);
        Assert.True(condonado.EsExito);
        Assert.Equal(EstadoCargoSocio.Condonado, condonado.Valor.Estado);
        Assert.Equal("CONDONADO", condonado.Valor.EstadoComoTexto());

        Assert.Equal("E-GOB-CARGO-YA-CONDONADO", condonado.Valor.Condonar(resolucion).Error.Codigo);

        var pagado = CargoSocio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Fecha,
            valor: 1000,
            pagado: 1000,
            EstadoCargoSocio.Pagado).Valor;

        Assert.Equal("E-GOB-CARGO-YA-PAGADO", pagado.Condonar(resolucion).Error.Codigo);
    }

    private static ResolucionOrgano CrearResolucionPrueba()
    {
        var acta = ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            "acta.pdf",
            TipoDocumental.Acta,
            ClasificacionArchivo.Interna,
            new string('b', 64),
            64,
            new DateTimeOffset(Fecha, TimeOnly.MinValue, TimeSpan.Zero),
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;

        var sesion = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            new DateTimeOffset(Fecha, TimeOnly.MinValue, TimeSpan.Zero),
            null,
            10,
            8,
            1).Valor;

        return sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-01",
            MateriaResolucion.Otra,
            "Condonación de multa por fuerza mayor.",
            7,
            1,
            0,
            false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Valor;
    }
}
