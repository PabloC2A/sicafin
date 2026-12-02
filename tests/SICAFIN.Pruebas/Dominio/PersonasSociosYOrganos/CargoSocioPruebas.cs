using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-43")]
public sealed class CargoSocioPruebas
{
    private static readonly DateOnly Fecha = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-5")]
    public void Condonar_AplicaMaquinaDeEstadosES20YRegistraResolucionCondonacionId()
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
        Assert.Null(pendiente.ResolucionCondonacionId);

        var condonado = pendiente.Condonar(resolucion);
        Assert.True(condonado.EsExito);
        Assert.Equal(EstadoCargoSocio.Condonado, condonado.Valor.Estado);
        Assert.Equal("CONDONADO", condonado.Valor.EstadoComoTexto());
        Assert.Equal(resolucion.ResolucionId, condonado.Valor.ResolucionCondonacionId);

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

        // Invariante biyectiva DEC-101: CONDONADO exige resolucion_condonacion_id y PENDIENTE la prohíbe.
        Assert.Equal("E-GOB-RESOLUCION-REQUERIDA", CargoSocio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            Fecha,
            valor: 1000,
            pagado: 0,
            EstadoCargoSocio.Condonado,
            resolucionCondonacionId: null).Error.Codigo);

        Assert.Equal("E-GOB-RESOLUCION-REQUERIDA", CargoSocio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            Fecha,
            valor: 1000,
            pagado: 0,
            EstadoCargoSocio.Pendiente,
            resolucionCondonacionId: resolucion.ResolucionId).Error.Codigo);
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
            "Condonación de cargo por fuerza mayor.",
            7,
            1,
            0,
            false,
            acta).Valor;
    }
}
