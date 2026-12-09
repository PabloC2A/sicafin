using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Gobierno;

using SICAFIN.Dominio.Socios;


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

        var condonado = pendiente.Condonar(resolucion.ResolucionId);
        Assert.True(condonado.EsExito);
        Assert.Equal(EstadoCargoSocio.Condonado, condonado.Valor.Estado);
        Assert.Equal("CONDONADO", condonado.Valor.EstadoComoTexto());
        Assert.Equal(resolucion.ResolucionId, condonado.Valor.ResolucionCondonacionId);

        Assert.Equal("E-GOB-CARGO-YA-CONDONADO", condonado.Valor.Condonar(resolucion.ResolucionId).Error.Codigo);

        var pagado = CargoSocio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Fecha,
            valor: 1000,
            pagado: 1000,
            EstadoCargoSocio.Pagado).Valor;

        Assert.Equal("E-GOB-CARGO-YA-PAGADO", pagado.Condonar(resolucion.ResolucionId).Error.Codigo);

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

    [Fact]
    [Trait("Historia", "SCRUM-56")]
    [Trait("Criterio", "SCRUM-56/CA-1")]
    public void Cobrar_AplicaPagoParcialYTotalSegunES20YRechazaExcesosOEstadosFinales()
    {
        var cargo = CargoSocio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Fecha,
            valor: 5_000L,
            pagado: 0L,
            EstadoCargoSocio.Pendiente).Valor;

        Assert.Equal("E-GOB-CARGO-MONTO-INVALIDO", cargo.Cobrar(Dinero.Cero).Error.Codigo);
        Assert.Equal("E-GOB-CARGO-PAGO-EXCEDE-SALDO", cargo.Cobrar(Dinero.DeCentavos(5_001L)).Error.Codigo);

        var parcial = cargo.Cobrar(Dinero.DeCentavos(2_000L));
        Assert.True(parcial.EsExito);
        Assert.Equal(EstadoCargoSocio.Pendiente, parcial.Valor.Estado);
        Assert.Equal(2_000L, parcial.Valor.Pagado);
        Assert.Equal(3_000L, parcial.Valor.SaldoPendiente.Centavos);

        Assert.Equal("E-GOB-CARGO-PAGO-EXCEDE-SALDO", parcial.Valor.Cobrar(Dinero.DeCentavos(3_001L)).Error.Codigo);

        var total = parcial.Valor.Cobrar(Dinero.DeCentavos(3_000L));
        Assert.True(total.EsExito);
        Assert.Equal(EstadoCargoSocio.Pagado, total.Valor.Estado);
        Assert.Equal(5_000L, total.Valor.Pagado);
        Assert.Equal(0L, total.Valor.SaldoPendiente.Centavos);

        Assert.Equal("E-GOB-CARGO-YA-PAGADO", total.Valor.Cobrar(Dinero.DeCentavos(100L)).Error.Codigo);

        var resolucion = CrearResolucionPrueba();
        var condonado = cargo.Condonar(resolucion.ResolucionId).Valor;
        Assert.Equal("E-GOB-CARGO-YA-CONDONADO", condonado.Cobrar(Dinero.DeCentavos(100L)).Error.Codigo);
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
